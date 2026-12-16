using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Commands;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Persistence.Common;
using LS.Persistence.Features.IAM;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>
/// What happens once a save conflict is detected: sign-in and sign-out recover by themselves, and people get a message they
/// can act on. Each test commits a competing save just before the one under test.
/// </summary>
public sealed class SaveConflictHandlingTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Editor = "01a26f65-0000-7000-8000-00000000c001";
    private const string Device = "Test device";

    private readonly Tenant _tenant = new();
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"save_conflict_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task A_request_that_loses_the_race_to_extend_its_session_can_still_save_its_own_work()
    {
        var (user, session) = await SeedSessionAsync();
        var race = new CompetingSave(() => ExtendAsync(session.Id));
        await using var services = IamServices(race);
        var db = services.GetRequiredService<IamDBContext>();

        var valid = await services.GetRequiredService<ISessionService>()
            .IsSessionValidAsync(session.Id.ToString(), user.Id, CancellationToken.None);

        Assert.True(race.Ran);
        Assert.True(valid.IsSuccess, valid.Message);

        var account = await db.Users.SingleAsync(row => row.Id == user.Id);
        account.FirstName = "Changed";
        await db.SaveChangesAsync();

        await using var verify = OpenIam();
        Assert.Equal("Changed", (await verify.Users.SingleAsync(row => row.Id == user.Id)).FirstName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_session_being_extended_is_still_ended(bool endAll)
    {
        var (user, session) = await SeedSessionAsync();
        var race = new CompetingSave(() => ExtendAsync(session.Id));
        await using var services = IamServices(race);
        var sessions = services.GetRequiredService<ISessionService>();

        var ended = endAll
            ? await sessions.RevokeAllUserSessionsAsync(user.Id, null, CancellationToken.None)
            : await sessions.RevokeSessionAsync(session.Id.ToString(), CancellationToken.None);

        Assert.True(race.Ran);
        Assert.True(ended.IsSuccess, ended.Message);
        await using var verify = OpenIam();
        Assert.True((await verify.AppUserSessions.SingleAsync(row => row.Id == session.Id)).IsRevoked);
    }

    [Fact]
    public async Task Sign_in_retries_when_another_request_extends_a_session_it_is_replacing()
    {
        var (user, session) = await SeedSessionAsync();
        var race = new CompetingSave(() => ExtendAsync(session.Id));
        await using var services = IamServices(race);
        var db = services.GetRequiredService<IamDBContext>();
        var unitOfWork = services.GetRequiredService<IIamUnitOfWork>();
        var newSession = Guid.CreateVersion7();

        // The order every sign-in handler uses: stage the session, then record the sign-in through Identity.
        var signedIn = await unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var account = await db.Users.SingleAsync(row => row.Id == user.Id);
                await services.GetRequiredService<ISessionService>()
                    .StageSessionAsync(user.Id, newSession, "127.0.0.1", "Tests", "Other device", CancellationToken.None);
                account.RecordSuccessfulLogin();
                using var store = new UserStore<AppUser, AppRole, IamDBContext>(db);
                return (await store.UpdateAsync(account)).Succeeded;
            },
            shouldCommit: succeeded => succeeded);

        Assert.True(race.Ran);
        Assert.True(signedIn);
        await using var verify = OpenIam();
        Assert.True((await verify.AppUserSessions.SingleAsync(row => row.Id == session.Id)).IsRevoked);
        Assert.True((await verify.AppUserSessions.SingleAsync(row => row.Id == newSession)).IsActive);
    }

    [Theory]
    [InlineData(false, "The branch was changed by someone else. Reload and try again.")]
    [InlineData(true, "A branch with code 'T-NEW' already exists.")]
    public async Task Renaming_a_branch_says_why_it_was_refused(bool codeTaken, string message)
    {
        var branch = Branch.Create(_tenant.TenantId, "T-NRB", "Nairobi", isHeadOffice: false, Editor);

        await using (var setup = OpenShared())
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Branches.Add(branch);
            await setup.SaveChangesAsync();
        }

        var race = new CompetingSave(async () =>
        {
            await using var other = OpenShared();

            if (codeTaken)
            {
                other.Branches.Add(Branch.Create(_tenant.TenantId, "T-NEW", "Nakuru", isHeadOffice: false, Editor));
            }
            else
            {
                (await other.Branches.SingleAsync(row => row.Id == branch.Id)).Rename("T-NRB", "Nairobi West", Editor);
            }

            await other.SaveChangesAsync();
        });

        await using var services = SharedServices(race);
        var handler = new UpdateBranchCommandHandler(
            services.GetRequiredService<ISharedUnitOfWork>(), new Actor(), new PostgresWriteConflicts());

        var refused = await handler.Handle(
            new UpdateBranchCommand(branch.Id, new SaveBranchRequest { Code = "T-NEW", Name = "Nairobi East" }), CancellationToken.None);

        Assert.Equal(ErrorType.Conflict, refused.Error?.Type);
        Assert.Equal(message, refused.Error?.Message);
    }

    private async Task<(AppUser User, AppUserSession Session)> SeedSessionAsync()
    {
        await using var db = OpenIam();
        await db.Database.EnsureCreatedAsync();
        var user = new AppUser
        {
            TenantId = _tenant.TenantId,
            UserName = "save.conflict",
            NormalizedUserName = "SAVE.CONFLICT",
            FirstName = "Original",
            LastName = "User",
            CreatedBy = Editor
        };
        var session = AppUserSession.Create(
            Guid.CreateVersion7(), user.Id, "127.0.0.1", "Tests", DateTimeOffset.UtcNow.AddMinutes(15), Editor, Device);
        db.AddRange(user, session);
        await db.SaveChangesAsync();

        // Old enough for the next request to extend it.
        var lastAccessed = DateTimeOffset.UtcNow.AddMinutes(-5);
        await db.AppUserSessions.ExecuteUpdateAsync(set => set.SetProperty(row => row.LastAccessedAt, lastAccessed));
        return (user, session);
    }

    private async Task ExtendAsync(Guid sessionId)
    {
        await using var other = OpenIam();
        (await other.AppUserSessions.SingleAsync(row => row.Id == sessionId)).Touch(DateTimeOffset.UtcNow.AddMinutes(20));
        await other.SaveChangesAsync();
    }

    private IamDBContext OpenIam(params IInterceptor[] interceptors)
    {
        return new IamDBContext(Options<IamDBContext>(interceptors), _tenant, new Actor());
    }

    private SharedDBContext OpenShared(params IInterceptor[] interceptors)
    {
        return new SharedDBContext(Options<SharedDBContext>(interceptors), _tenant, new Actor());
    }

    private ServiceProvider IamServices(CompetingSave race)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(NSubstitute.Substitute.For<IPublisher>());
        services.AddSingleton(_ => OpenIam(race));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new SessionSettings()));
        RegisterRepositories<IIamUnitOfWork>(services);
        services.AddSingleton<IIamUnitOfWork, IamUnitOfWork>();
        services.AddSingleton<ISessionService, SessionService>();
        return services.BuildServiceProvider();
    }

    private ServiceProvider SharedServices(CompetingSave race)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(NSubstitute.Substitute.For<IPublisher>());
        services.AddSingleton(_ => OpenShared(race));
        RegisterRepositories<ISharedUnitOfWork>(services);
        services.AddSingleton<ISharedUnitOfWork, SharedUnitOfWork>();
        return services.BuildServiceProvider();
    }

    private static void RegisterRepositories<TUnitOfWork>(IServiceCollection services)
    {
        var implementations = typeof(SharedDBContext).Assembly.GetTypes();

        foreach (var contract in typeof(TUnitOfWork).GetProperties().Select(property => property.PropertyType)
            .Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)))
        {
            services.AddSingleton(contract, implementations.Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type)));
        }
    }

    private DbContextOptions<TContext> Options<TContext>(IInterceptor[] interceptors)
        where TContext : DbContext
    {
        return new DbContextOptionsBuilder<TContext>().UseNpgsql(_connection).AddInterceptors(interceptors).Options;
    }

    /// <summary>Commits someone else's save once, between this context's read and its first write of a changed row.</summary>
    private sealed class CompetingSave(Func<Task> save) : SaveChangesInterceptor
    {
        public bool Ran { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Ran && eventData.Context!.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Modified))
            {
                Ran = true;
                await save();
            }

            return result;
        }
    }

    private sealed class Tenant : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = Guid.CreateVersion7();
    }

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => Editor;
    }
}
