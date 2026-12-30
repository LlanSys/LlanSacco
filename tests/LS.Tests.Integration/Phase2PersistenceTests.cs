using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Jobs;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Accounting;
using LS.Application.Features.Accounting.Services;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Persistence.Features.Loans;
using LS.Persistence.Features.Loans.DataContext;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Application.Features.Loans.LoanRepayments.Commands;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.Extensions.Hosting;
using LS.Application.Features.Banking.Savings.Jobs;
using LS.Application.Features.Banking.Deposits.Jobs;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Deposits.Commands;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Persistence.Features.Banking.DataContext;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using LS.SharedKernel.Features.Banking.Savings.Events;
using LS.SharedKernel.Features.Banking.Deposits.Dtos;
using System.Data.Common;
using LS.Application.Features.CheckOff.Commands.Batches;
using LS.Application.Features.HR.Payroll.Commands;
using LS.SharedKernel.Features.HR.Payroll.Dtos;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Departments.Entities;
using LS.Domain.Features.HR.Employees.Entities;
using LS.Domain.Features.HR.Payroll.Entities;
using LS.Domain.Features.HR.Payroll.Enums;
using LS.Domain.Features.HR.Payroll.Services;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Features.Membership.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.CheckOff;
using LS.Persistence.Features.CheckOff.DataContext;
using LS.Persistence.Features.HR;
using LS.Persistence.Features.HR.DataContext;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration;

public abstract class Phase2PersistenceTests<TFixture>(TFixture fixture) : IClassFixture<TFixture> where TFixture : DbFixture
{
    private readonly string _databaseName = "phase2_" + Guid.CreateVersion7().ToString("N");

    private sealed class Tenant : ICurrentTenantProvider
    {
        public Guid TenantId { get; set; } = Guid.CreateVersion7();
    }

    /// <summary>A second staff member, for work that one person prepares and another approves.</summary>
    private const string PreparerId = "00000000-0000-0000-0000-000000000002";

    private sealed class Actor(string actorId = "00000000-0000-0000-0000-000000000001") : ICurrentActorProvider
    {
        public string ActorId => actorId;
    }

    [Fact]
    public async Task Payroll_configuration_keeps_removed_tax_bands_for_audit()
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        var actor = new Actor();
        Guid removedId;

        await using (var db = new HrDBContext(options, tenant, actor))
        {
            await db.Database.EnsureCreatedAsync();
            var configuration = PayrollStatutoryConfiguration.Create(
                DateTimeOffset.UtcNow.AddDays(-1), 8000, 60000, 6, 2.75m, 1.5m, 2400, actor.ActorId);

            configuration.AddOrUpdatePayeTaxBand(0, 24000, 10);
            configuration.AddOrUpdatePayeTaxBand(24001, null, 25);
            removedId = configuration.PayeTaxBands.Single(band => band.LowerLimit == 24001).Id;
            db.Add(configuration);
            await db.SaveChangesAsync();
        }

        await using (var db = new HrDBContext(options, tenant, actor))
        await using (var services = Services(db, tenant))
        {
            var sender = services.GetRequiredService<ISender>();
            var result = await sender.Send(new UpdatePayrollConfigurationCommand(
                8000,
                60000,
                6,
                2.75m,
                1.5m,
                2400,
                [new PayeTaxBandResponse(Guid.Empty, 0, 30000, 10), new PayeTaxBandResponse(Guid.Empty, 30001, null, 25)],
                actor.ActorId));

            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        await using var fresh = new HrDBContext(options, tenant, actor);
        var current = await fresh.Set<PayrollStatutoryConfiguration>().SingleAsync();
        Assert.Equal([0m, 30001m], current.PayeTaxBands.Select(band => band.LowerLimit).Order());
        var removed = await fresh.Set<PayeTaxBand>().IgnoreQueryFilters()
            .SingleAsync(band => band.TenantId == tenant.TenantId && band.Id == removedId);

        Assert.True(removed.IsDeleted);
        Assert.Equal(actor.ActorId, removed.DeletedBy);
        Assert.NotNull(removed.DeletedAt);
    }

    private sealed class Reads : DbCommandInterceptor
    {
        public int Count { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            {
                Count++;
            }

            return ValueTask.FromResult(result);
        }
    }

    private DbContextOptions<TContext> Options<TContext>(Reads? reads = null, string suffix = "") where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<TContext>();
        options.UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName + suffix }.ConnectionString);

        if (reads is not null)
        {
            options.AddInterceptors(reads);
        }

        return options.Options;
    }

    private static ServiceProvider Services<TContext>(TContext context, Tenant tenant, bool failSavingsPublication = false, TimeProvider? clock = null, bool failInterestPublication = false) where TContext : DbContext
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(context);
        services.AddScoped<LS.Application.Contracts.Interfaces.Common.IContextEventPublisher<IBankingUnitOfWork>, PersistenceTestPublisher>();
        services.AddSingleton<TimeProvider>(clock ?? TimeProvider.System);
        services.AddSingleton<ICurrentTenantProvider>(tenant);
        services.AddSingleton<ICurrentActorProvider>(new Actor());
        var members = Substitute.For<LS.Application.Features.Membership.Contracts.Interfaces.IMemberDirectory>();
        members.CanPayInAsync(default, default, default).ReturnsForAnyArgs(true);
        members.GetMembersWhoCanPayInAsync(default!, default, default)
            .ReturnsForAnyArgs(call => call.Arg<IReadOnlyCollection<Guid>>().ToHashSet());

        services.AddSingleton(members);
        AnyBranchIsActive.Register(services);
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<RunPayrollCommand>());
        services.AddSingleton<IKenyaTaxCalculatorService, KenyaTaxCalculatorService>();

        if (context is HrDBContext)
        {
            RegisterRepositories<IHrUnitOfWork>(services);
            services.AddScoped<IHrUnitOfWork, HrUnitOfWork>();
        }
        else if (context is BankingDBContext)
        {
            RegisterRepositories<IBankingUnitOfWork>(services);
            var implementation = typeof(BankingDBContext).Assembly.GetTypes()
                .Single(t => t.IsClass && !t.IsAbstract && typeof(IBankingUnitOfWork).IsAssignableFrom(t));

            services.AddScoped(typeof(IBankingUnitOfWork), sp => ActivatorUtilities.CreateInstance(sp, implementation));

            if (failSavingsPublication)
            {
                services.AddTransient<INotificationHandler<SavingsDepositedIntegrationEvent>, RejectSavingsPublication>();
            }
        }
        else if (context is AccountingDBContext)
        {
            RegisterRepositories<IAccountingUnitOfWork>(services);
            services.AddScoped<IAccountingUnitOfWork, AccountingUnitOfWork>();
        }
        else if (context is LoansDBContext)
        {
            RegisterRepositories<ILoansUnitOfWork>(services);
            services.AddScoped<ILoansUnitOfWork, LoansUnitOfWork>();
            services.AddScoped<LS.Application.Contracts.Interfaces.Common.IContextEventPublisher<ILoansUnitOfWork>, LoanTestPublisher>();
            services.AddLoanAccounts();
            services.AddSingleton(Substitute.For<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerLocks>());
        }
        else
        {
            RegisterRepositories<ICheckOffUnitOfWork>(services);
            services.AddScoped<ICheckOffUnitOfWork, CheckOffUnitOfWork>();
            var targets = Substitute.For<LS.Application.Features.Banking.Contracts.Interfaces.ICheckoffDepositTargets>();
            targets.CheckAsync(default, default).ReturnsForAnyArgs(new LS.Application.Features.Banking.Contracts.CheckoffDepositCheck(null, null, 1));
            services.AddSingleton(targets);
            services.AddSingleton(Substitute.For<LS.Application.Features.Loans.Contracts.Interfaces.ILoanOwnershipQueries>());
            services.AddScoped<LS.Application.Features.CheckOff.Services.CheckoffLineChecks>();
        }

        if (failInterestPublication)
        {
            services.AddSingleton<INotificationHandler<SavingsInterestAppliedIntegrationEvent>>(new RejectInterestPublication());
        }

        return services.BuildServiceProvider();
    }

    private static void RegisterRepositories<TUnitOfWork>(IServiceCollection services)
    {
        var implementations = typeof(BankingDBContext).Assembly.GetTypes();

        foreach (var property in typeof(TUnitOfWork).GetProperties())
        {
            var contract = property.PropertyType;
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
    }

    // Persistence fault injection only; durable delivery is tested separately with the real bus outbox.
    private sealed class PersistenceTestPublisher(IPublisher publisher)
        : LS.Application.Contracts.Interfaces.Common.IContextEventPublisher<IBankingUnitOfWork>
    {
        public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class
            => publisher.Publish(message, cancellationToken);
    }

    private sealed class RejectSavingsPublication : INotificationHandler<SavingsDepositedIntegrationEvent>
    {
        public Task Handle(SavingsDepositedIntegrationEvent notification, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Injected publication failure.");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RejectInterestPublication : INotificationHandler<SavingsInterestAppliedIntegrationEvent>
    {
        private int _calls;

        public Task Handle(SavingsInterestAppliedIntegrationEvent notification, CancellationToken cancellationToken)
        {
            if (++_calls == 2)
            {
                throw new InvalidOperationException("Injected second-account failure.");
            }

            return Task.CompletedTask;
        }
    }

    private sealed class LoanTestPublisher(IPublisher publisher) : LS.Application.Contracts.Interfaces.Common.IContextEventPublisher<ILoansUnitOfWork>
    {
        public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class
            => publisher.Publish(message, cancellationToken);
    }

    private sealed class LogoutCommitFault(string mode, CancellationTokenSource cancellation) : SaveChangesInterceptor
    {
        public int Attempts { get; private set; }

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<LS.Domain.Features.IAM.Users.Entities.RefreshToken>()
                .Any(e => e.Entity.RevokedAt != null))
            {
                Attempts++;
                // Fault after SQL has executed, before the owning transaction commits.
                if (mode == "failure")
                {
                    throw new InvalidOperationException("Injected logout commit failure.");
                }

                if (mode == "retry" && Attempts == 1)
                {
                    throw new DbUpdateConcurrencyException("Injected logout conflict.");
                }

                if (mode == "cancel")
                {
                    cancellation.Cancel();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            return ValueTask.FromResult(result);
        }
    }

    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("retry")]
    [InlineData("cancel")]
    [InlineData("foreign-session")]
    [InlineData("repeat")]
    public async Task Logout_revokes_owned_session_and_tokens_under_one_commit(string mode)
    {
        var tenant = new Tenant();
        using var cancellation = new CancellationTokenSource();
        var fault = new LogoutCommitFault(mode, cancellation);
        var options = new DbContextOptionsBuilder<LS.Persistence.Features.IAM.DataContext.IamDBContext>(
            Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>()).AddInterceptors(fault).Options;

        await using var db = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        await db.Database.EnsureCreatedAsync();
        var user = LS.Domain.Features.IAM.Users.Entities.AppUser.Create(tenant.TenantId, null, "logout-test", "Test", "User", "logout@example.test", "+254700000000", new Actor().ActorId);
        var otherUser = LS.Domain.Features.IAM.Users.Entities.AppUser.Create(tenant.TenantId, null, "logout-other", "Other", "User", "other@example.test", "+254700000001", new Actor().ActorId);
        var session = LS.Domain.Features.IAM.Users.Entities.AppUserSession.Create(Guid.CreateVersion7(), user.Id, "127.0.0.1", "test", DateTimeOffset.UtcNow.AddHours(1), user.Id);
        var otherSession = LS.Domain.Features.IAM.Users.Entities.AppUserSession.Create(Guid.CreateVersion7(), otherUser.Id, "127.0.0.1", "test", DateTimeOffset.UtcNow.AddHours(1), otherUser.Id);
        var token = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(user.Id, "logout-token", DateTimeOffset.UtcNow.AddHours(1), user.Id);
        var otherToken = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(otherUser.Id, "other-token", DateTimeOffset.UtcNow.AddHours(1), otherUser.Id);
        db.AddRange(user, otherUser, session, otherSession, token, otherToken);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(db);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAuthentication();
        services.AddHttpContextAccessor();
        services.AddIdentityCore<LS.Domain.Features.IAM.Users.Entities.AppUser>()
            .AddRoles<LS.Domain.Features.IAM.Users.Entities.AppRole>()
            .AddEntityFrameworkStores<LS.Persistence.Features.IAM.DataContext.IamDBContext>()
            .AddSignInManager();

        foreach (var contract in typeof(LS.Domain.Features.IAM.Contracts.IIamUnitOfWork).GetProperties().Select(p => p.PropertyType).Where(t => !t.IsGenericType))
        {
            var implementation = typeof(LS.Persistence.Features.IAM.IamUnitOfWork).Assembly.GetTypes().Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
        services.AddScoped<LS.Domain.Features.IAM.Contracts.IIamUnitOfWork, LS.Persistence.Features.IAM.IamUnitOfWork>();
        var publisher = Substitute.For<IPublisher>();
        services.AddSingleton(publisher);
        var auth = Substitute.For<Microsoft.AspNetCore.Authentication.IAuthenticationService>();
        var cookieSignOuts = 0;
        auth.When(a => a.SignOutAsync(
            Arg.Any<Microsoft.AspNetCore.Http.HttpContext>(),
            Arg.Any<string>(),
            Arg.Any<Microsoft.AspNetCore.Authentication.AuthenticationProperties>()))
            .Do(_ =>
            {
                Assert.Null(db.Database.CurrentTransaction);
                cookieSignOuts++;
            });

        services.AddSingleton(auth);
        await using var provider = services.BuildServiceProvider();
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = provider };
        http.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id)], "test"));

        http.Request.Headers["X-Session-Id"] = (mode == "foreign-session" ? otherSession.Id : session.Id).ToString();
        provider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext = http;
        var handlerType = typeof(LS.Infrastructure.Features.IAM.Extensions.IamModuleDI).Assembly.GetType("LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers.Logout")!;
        var handler = (IRequestHandler<LS.Application.Features.IAM.Users.Commands.LogoutCommand, AppResponse<bool>>)ActivatorUtilities.CreateInstance(provider, handlerType);
        var command = new LS.Application.Features.IAM.Users.Commands.LogoutCommand();

        if (mode == "failure")
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(command, cancellation.Token));
        }
        else
        {
            Assert.True((await handler.Handle(command, cancellation.Token)).IsSuccess);
        }

        if (mode == "repeat")
        {
            Assert.True((await handler.Handle(command, cancellation.Token)).IsSuccess);
        }

        // "cancel": the client disconnects while the commit runs. Revocation ignores that cancellation and still commits.
        var committed = mode != "failure";
        Assert.Equal(committed ? mode == "repeat" ? 2 : 1 : 0, cookieSignOuts);

        if (committed)
        {
            await publisher.Received(mode == "repeat" ? 2 : 1).Publish(
                Arg.Is<LS.Domain.Features.IAM.Users.Events.UserLogoutEvent>(e => e.AppUserId == user.Id
                    && e.SessionId == (mode == "foreign-session" ? null : session.Id.ToString())),
                Arg.Any<CancellationToken>());
        }

        if (!committed)
        {
            Assert.Empty(db.ChangeTracker.Entries());
            await provider.GetRequiredService<LS.Domain.Features.IAM.Contracts.IIamUnitOfWork>().CompleteAsync();
            await publisher.DidNotReceive().Publish(Arg.Any<LS.Domain.Features.IAM.Users.Events.UserLogoutEvent>(), Arg.Any<CancellationToken>());
        }
        await using var verify = new LS.Persistence.Features.IAM.DataContext.IamDBContext(Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>(), tenant, new Actor());
        Assert.Equal(committed && mode != "foreign-session", (await verify.AppUserSessions.SingleAsync(s => s.Id == session.Id)).IsRevoked);
        Assert.Equal(committed, (await verify.RefreshTokens.SingleAsync(t => t.Id == token.Id)).RevokedAt.HasValue);
        Assert.False((await verify.AppUserSessions.SingleAsync(s => s.Id == otherSession.Id)).IsRevoked);
        Assert.Null((await verify.RefreshTokens.SingleAsync(t => t.Id == otherToken.Id)).RevokedAt);
        Assert.Equal(mode == "retry" ? 2 : mode == "repeat" ? 2 : 1, fault.Attempts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Standalone_session_replacement_preserves_old_session_on_failure(bool rejectReplacement)
    {
        var tenant = new Tenant();
        var options = Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>();
        await using var db = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        await db.Database.EnsureCreatedAsync();
        var user = LS.Domain.Features.IAM.Users.Entities.AppUser.Create(tenant.TenantId, null, "session-test", "Test", "User", "session@example.test", "+254700000000", new Actor().ActorId);
        var oldSession = LS.Domain.Features.IAM.Users.Entities.AppUserSession.Create(Guid.CreateVersion7(), user.Id, "127.0.0.1", "test", DateTimeOffset.UtcNow.AddHours(1), user.Id);
        db.AddRange(user, oldSession);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(db);
        services.AddSingleton(Substitute.For<IPublisher>());
        services.Configure<LS.Infrastructure.Configuration.SessionSettings>(s => s.MaxConcurrentSessions = 1);

        foreach (var contract in typeof(LS.Domain.Features.IAM.Contracts.IIamUnitOfWork).GetProperties().Select(p => p.PropertyType).Where(t => !t.IsGenericType))
        {
            var implementation = typeof(LS.Persistence.Features.IAM.IamUnitOfWork).Assembly.GetTypes().Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
        services.AddScoped<LS.Domain.Features.IAM.Contracts.IIamUnitOfWork, LS.Persistence.Features.IAM.IamUnitOfWork>();
        await using var provider = services.BuildServiceProvider();
        var implementationType = typeof(LS.Infrastructure.Features.IAM.Extensions.IamModuleDI).Assembly.GetType(
            "LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services.SessionService")!;

        var service = (LS.Application.Features.IAM.Users.Contracts.Interfaces.ISessionService)ActivatorUtilities.CreateInstance(provider, implementationType);
        var replacementId = rejectReplacement ? oldSession.Id : Guid.CreateVersion7();

        if (rejectReplacement)
        {
            await Assert.ThrowsAnyAsync<Exception>(() => service.CreateSessionAsync(user.Id, replacementId, "127.0.0.1", "replacement"));
        }
        else
        {
            Assert.True((await service.CreateSessionAsync(user.Id, replacementId, "127.0.0.1", "replacement")).IsSuccess);
        }

        await using var verify = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        Assert.Equal(rejectReplacement, (await verify.AppUserSessions.SingleAsync(s => s.Id == oldSession.Id)).IsActive);
        Assert.Equal(rejectReplacement ? 1 : 2, await verify.AppUserSessions.CountAsync(s => s.AppUserId == user.Id));
        Assert.Equal(1, await verify.AppUserSessions.CountAsync(s => s.AppUserId == user.Id && s.IsActive));
    }

    private sealed record PersistenceLoginRequest(string PasswordValue)
        : LS.SharedKernel.Features.IAM.Users.Dtos.LoginRequest("login-test", PasswordValue, false, null, "new-device");

    private sealed class LoginTokenFault(string mode, CancellationTokenSource cancellation) : SaveChangesInterceptor
    {
        public int Attempts { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<LS.Domain.Features.IAM.Users.Entities.RefreshToken>().Any(e => e.State == EntityState.Added))
            {
                Attempts++;

                if (mode == "failure")
                {
                    throw new InvalidOperationException("Injected login-token save failure.");
                }

                if (mode == "retry" && Attempts == 1)
                {
                    throw new DbUpdateConcurrencyException("Injected login conflict.");
                }

                if (mode == "cancel")
                {
                    cancellation.Cancel();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            return ValueTask.FromResult(result);
        }
    }

    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("retry")]
    [InlineData("cancel")]
    [InlineData("jwt-rejection")]
    [InlineData("mfa")]
    [InlineData("wrong-password")]
    [InlineData("email:success")]
    [InlineData("email:failure")]
    [InlineData("totp:success")]
    [InlineData("totp:failure")]
    [InlineData("totp-login:success")]
    [InlineData("totp-login:failure")]
    [InlineData("sso:success")]
    [InlineData("sso:failure")]
    [InlineData("passkey:success")]
    [InlineData("passkey:failure")]
    public async Task Login_completion_commits_session_and_token_before_issuing_credentials(string scenario)
    {
        var parts = scenario.Split(':', 2);
        var method = parts.Length == 1 ? "password" : parts[0];
        var mode = parts[^1];
        var tenant = new Tenant();
        using var cancellation = new CancellationTokenSource();
        var fault = new LoginTokenFault(mode, cancellation);
        var options = new DbContextOptionsBuilder<LS.Persistence.Features.IAM.DataContext.IamDBContext>(
            Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>()).AddInterceptors(fault).Options;

        await using var db = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        await db.Database.EnsureCreatedAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(db);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAuthentication();
        services.AddHttpContextAccessor();
        services.AddDistributedMemoryCache();
        services.AddSingleton<ICurrentTenantProvider>(tenant);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services.SsoCodeStore>();
        services.AddScoped<LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services.SignInChallengeFactory>();
        services.Configure<LS.Infrastructure.Configuration.EntraIdSettings>(_ => { });
        var encryption = Substitute.For<LS.Application.Contracts.Interfaces.Common.IEncryptionService>();
        var totpSecret = OtpNet.Base32Encoding.ToString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
        encryption.Decrypt("test-encrypted-secret").Returns(totpSecret);
        services.AddSingleton(encryption);
        var passkeyVerifier = Substitute.For<LS.Application.Features.IAM.Users.Contracts.Interfaces.IPasskeyService>();
        passkeyVerifier.MakeAssertionAsync(
            Arg.Any<LS.Domain.Features.IAM.Users.Entities.AppUser>(),
            Arg.Any<System.Text.Json.JsonElement>(),
            Arg.Any<System.Text.Json.JsonElement>(),
            Arg.Any<byte[]>(),
            Arg.Any<uint>(),
            Arg.Any<CancellationToken>())
            .Returns((uint?)2);

        services.AddSingleton(passkeyVerifier);
        services.AddIdentityCore<LS.Domain.Features.IAM.Users.Entities.AppUser>()
            .AddRoles<LS.Domain.Features.IAM.Users.Entities.AppRole>()
            .AddEntityFrameworkStores<LS.Persistence.Features.IAM.DataContext.IamDBContext>()
            .AddSignInManager();

        foreach (var contract in typeof(LS.Domain.Features.IAM.Contracts.IIamUnitOfWork).GetProperties()
            .Select(p => p.PropertyType)
            .Where(t => !t.IsGenericType))
        {
            var implementation = typeof(LS.Persistence.Features.IAM.IamUnitOfWork).Assembly.GetTypes().Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
        services.AddScoped<LS.Domain.Features.IAM.Contracts.IIamUnitOfWork, LS.Persistence.Features.IAM.IamUnitOfWork>();
        services.AddSingleton(Substitute.For<IPublisher>());
        services.Configure<LS.Infrastructure.Configuration.SessionSettings>(_ => { });
        services.Configure<LS.Infrastructure.Configuration.JwtSettings>(_ => { });
        services.Configure<LS.Infrastructure.Configuration.MfaSettings>(_ => { });
        var sessionType = typeof(LS.Infrastructure.Features.IAM.Extensions.IamModuleDI).Assembly.GetType(
            "LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services.SessionService")!;

        services.AddScoped<LS.Application.Features.IAM.Users.Contracts.Interfaces.ISessionService>(sp =>
            (LS.Application.Features.IAM.Users.Contracts.Interfaces.ISessionService)ActivatorUtilities.CreateInstance(sp, sessionType));

        var auth = Substitute.For<Microsoft.AspNetCore.Authentication.IAuthenticationService>();
        auth.AuthenticateAsync(Arg.Any<Microsoft.AspNetCore.Http.HttpContext>(), Arg.Any<string>())
            .Returns(Microsoft.AspNetCore.Authentication.AuthenticateResult.NoResult());

        var cookies = 0;
        auth.When(a => a.SignInAsync(
            Arg.Any<Microsoft.AspNetCore.Http.HttpContext>(),
            Arg.Any<string>(),
            Arg.Any<System.Security.Claims.ClaimsPrincipal>(),
            Arg.Any<Microsoft.AspNetCore.Authentication.AuthenticationProperties>()))
            .Do(call =>
            {
                Assert.Null(db.Database.CurrentTransaction);

                if (method == "password")
                {
                    Assert.True(call.Arg<System.Security.Claims.ClaimsPrincipal>().HasClaim("amr", "pwd"));
                }

                cookies++;
            });

        services.AddSingleton(auth);
        var claims = Substitute.For<LS.Application.Features.IAM.Users.Contracts.Interfaces.IClaimsService>();
        claims.GetUserClaimsAsync(Arg.Any<LS.Domain.Features.IAM.Users.Entities.AppUser>(), Arg.Any<Guid?>())
            .Returns([new System.Security.Claims.Claim("test", "claim")]);

        services.AddSingleton(claims);
        var jwt = Substitute.For<LS.Application.Features.IAM.Users.Contracts.Interfaces.IJwtService>();
        var accessToken = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(
            new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(expires: DateTime.UtcNow.AddHours(1)));

        jwt.CreateTokenAsync(Arg.Any<List<System.Security.Claims.Claim>>()).Returns(mode == "jwt-rejection" ? string.Empty : accessToken);
        // The challenge token round-trips through the substitute: it reads back the claims it was last issued with.
        List<System.Security.Claims.Claim>? challengeClaims = null;
        jwt.CreateTempTokenAsync(Arg.Do<List<System.Security.Claims.Claim>>(issued => challengeClaims = issued), Arg.Any<TimeSpan>()).Returns("temporary-mfa-token");
        jwt.GetPrincipalFromTempToken("temporary-mfa-token").Returns(_ => challengeClaims is null
            ? null
            : new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(challengeClaims, "test")));

        jwt.IsTokenValid(Arg.Any<string>()).Returns(true);
        jwt.CreateRefreshToken().Returns("test-refresh-token");
        services.AddSingleton(jwt);
        var managerFacade = Substitute.For<IServiceManager>();
        services.AddSingleton(managerFacade);
        await using var provider = services.BuildServiceProvider();
        managerFacade.SessionService.Returns(provider.GetRequiredService<LS.Application.Features.IAM.Users.Contracts.Interfaces.ISessionService>());
        provider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext =
            new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = provider };

        var manager = provider.GetRequiredService<UserManager<LS.Domain.Features.IAM.Users.Entities.AppUser>>();
        var user = LS.Domain.Features.IAM.Users.Entities.AppUser.Create(tenant.TenantId, null, "login-test", "Test", "User", "login@example.test", "+254700000000", new Actor().ActorId);
        user.EmailConfirmed = true;
        user.IsActive = true;
        user.TwoFactorEnabled = mode == "mfa" || method == "totp-login";
        Assert.True((await manager.CreateAsync(user, "Login-Test-Password1!")).Succeeded);
        var oldSession = LS.Domain.Features.IAM.Users.Entities.AppUserSession.Create(Guid.CreateVersion7(), user.Id, "127.0.0.1", "test", DateTimeOffset.UtcNow.AddHours(1), user.Id, "old-device");
        db.Add(oldSession);
        byte[] credentialId = [1, 2, 3, 4];

        if (method == "passkey")
        {
            db.Add(new LS.Domain.Features.IAM.Users.Entities.Fido2Credential
            {
                UserId = user.Id,
                CredentialId = credentialId,
                PublicKey = [1],
                SignatureCounter = 1,
                CredType = "public-key",
                RegDate = DateTimeOffset.UtcNow,
                CreatedBy = user.Id
            });
        }

        if (method == "totp")
        {
            db.Add(LS.Domain.Features.IAM.Users.Entities.TempTotpSecret.Create(user.Id, "test-encrypted-secret", DateTimeOffset.UtcNow.AddHours(1), user.Id));

            // Authenticator setup is finished from the user's own signed-in session.
            provider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext!.User =
                new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                    [
                            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id),
                            new System.Security.Claims.Claim("tenant_id", tenant.TenantId.ToString()),
                            new System.Security.Claims.Claim("session_id", oldSession.Id.ToString())
                        ],
                    "test"));
        }

        if (method == "totp-login")
        {
            db.Add(LS.Domain.Features.IAM.Users.Entities.AppUserTotpSecret.Create(user.Id, "test-encrypted-secret", user.Id));
        }

        // External sign-in: the provider callback has already issued a single-use exchange code; redeeming it creates
        // the session and tokens.
        var ssoCode = LS.Infrastructure.Features.IAM.Users.Security.SingleUseCredential.Create();

        if (method == "sso")
        {
            db.Add(new LS.Domain.Features.IAM.Users.Entities.SsoAuthorizationCode
            {
                Hash = LS.Infrastructure.Features.IAM.Users.Security.SingleUseCredential.Hash(ssoCode),
                TenantId = tenant.TenantId,
                UserId = user.Id,
                SecurityStampHash = LS.Infrastructure.Features.IAM.Users.Security.SingleUseCredential.Hash(user.SecurityStamp ?? string.Empty),
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(2),
                CreatedBy = user.Id
            });
        }

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        object CreateHandler(string name) => ActivatorUtilities.CreateInstance(
            provider,
            typeof(LS.Infrastructure.Features.IAM.Extensions.IamModuleDI).Assembly.GetType(
                $"LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers.{name}")!);

        // The password (or external) step's challenge, which a second-factor sign-in must present.
        async Task<string> ChallengeAsync()
        {
            var challenge = await provider.GetRequiredService<LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services.SignInChallengeFactory>()
                .CreateAsync(
                    user,
                    new LS.SharedKernel.Features.IAM.Users.Dtos.AppUserResponse(
                        user.Id,
                        user.UserName!,
                        user.FirstName,
                        user.LastName,
                        "Test User",
                        user.PhoneNumber,
                        user.NationalId,
                        user.Email!,
                        "Unspecified",
                        null,
                        true,
                        true,
                        false,
                        user.CreatedAt,
                        null,
                        [],
                        user.TenantId,
                        null,
                        null));

            return challenge.Data!.Token;
        }

        async Task<bool> Authenticate()
        {
            switch (method)
            {
                case "email":
                    const string code = "135791";
                    var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{user.Id}:Login:{code}"));
                    var cache = provider.GetRequiredService<Microsoft.Extensions.Caching.Distributed.IDistributedCache>();
                    await Microsoft.Extensions.Caching.Distributed.DistributedCacheExtensions.SetStringAsync(
                        cache,
                        LS.Application.Utilities.CacheKeys.EmailOtp(user.Id),
                        Convert.ToBase64String(hash),
                        cancellation.Token);
                    var email = (IRequestHandler<
                        LS.Application.Features.IAM.Users.Commands.VerifyEmailOtpCommand,
                        AppResponse<LS.SharedKernel.Features.IAM.Users.Dtos.VerifyEmailOtpResponse>>)CreateHandler("VerifyEmailOtp");
                    return (await email.Handle(new(new() { UserId = user.Id, Code = code, ChallengeToken = await ChallengeAsync(), DeviceFingerprint = "new-device" }), cancellation.Token)).IsSuccess;
                case "totp" or "totp-login":
                    var totp = (IRequestHandler<
                        LS.Application.Features.IAM.Users.Commands.VerifyOtpCommand,
                        AppResponse<LS.SharedKernel.Features.IAM.Users.Dtos.VerifyOtpResponse>>)CreateHandler("VerifyTotpCode");
                    var totpCode = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(totpSecret)).ComputeTotp();
                    return (await totp.Handle(
                        new(new()
                        {
                            UserId = user.Id,
                            Code = totpCode,
                            ChallengeToken = method == "totp-login" ? await ChallengeAsync() : null,
                            DeviceFingerprint = "new-device"
                        }),
                        cancellation.Token)).IsSuccess;
                case "sso":
                    var sso = (IRequestHandler<
                        LS.Application.Features.IAM.Users.Commands.ExchangeSsoCodeCommand,
                        AppResponse<LS.SharedKernel.Features.IAM.Users.Dtos.LoginResponse>>)CreateHandler("ExchangeSsoCode");
                    return (await sso.Handle(new(ssoCode), cancellation.Token)).IsSuccess;
                case "passkey":
                    var correlationId = Guid.CreateVersion7();
                    db.Add(new LS.Domain.Features.IAM.Users.Entities.PasskeyChallenge
                    {
                        Key = $"PasskeyAssertion:{correlationId:D}",
                        TenantId = tenant.TenantId,
                        OptionsJson = "{}",
                        ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5),
                        CreatedBy = user.Id
                    });

                    await db.SaveChangesAsync(cancellation.Token);
                    db.ChangeTracker.Clear();
                    var assertion = System.Text.Json.JsonSerializer.SerializeToElement(new
                    {
                        id = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(credentialId)
                    });
                    var passkey = (IRequestHandler<
                        LS.Application.Features.IAM.Users.Commands.LoginWithPasskeyCommand,
                        AppResponse<LS.SharedKernel.Features.IAM.Users.Dtos.LoginResponse>>)CreateHandler("LoginWithPasskey");
                    return (await passkey.Handle(new(user.UserName, correlationId, assertion), cancellation.Token)).IsSuccess;
                default:
                    var password = (IRequestHandler<
                        LS.Application.Features.IAM.Users.Commands.LoginCommand,
                        AppResponse<LS.SharedKernel.Features.IAM.Users.Dtos.LoginResponse>>)CreateHandler("Login");
                    return (await password.Handle(new(new PersistenceLoginRequest(mode == "wrong-password" ? "Wrong-Password!" : "Login-Test-Password1!")), cancellation.Token)).IsSuccess;
            }
        }

        if (mode == "failure")
        {
            await Assert.ThrowsAsync<InvalidOperationException>(Authenticate);
        }
        else if (mode == "cancel")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(Authenticate);
        }
        else
        {
            Assert.Equal(mode is "success" or "retry" or "mfa", await Authenticate());
        }

        var committed = mode is "success" or "retry";
        Assert.Equal(committed && method is not ("sso" or "passkey") ? 1 : 0, cookies);
        Assert.Equal(mode == "retry" ? 2 : mode is "success" or "failure" or "cancel" ? 1 : 0, fault.Attempts);
        await using var verify = new LS.Persistence.Features.IAM.DataContext.IamDBContext(Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>(), tenant, new Actor());
        Assert.Equal(!committed, (await verify.AppUserSessions.SingleAsync(s => s.Id == oldSession.Id)).IsActive);
        Assert.Equal(committed ? 2 : 1, await verify.AppUserSessions.CountAsync(s => s.AppUserId == user.Id));
        Assert.Equal(committed ? 1 : 0, await verify.RefreshTokens.CountAsync(t => t.AppUserId == user.Id));
        var savedUser = await verify.Users.SingleAsync(u => u.Id == user.Id);
        Assert.Equal(committed, savedUser.LastLoginAt.HasValue);

        if (method == "totp")
        {
            Assert.Equal(committed, savedUser.TwoFactorEnabled);
            Assert.Equal(!committed, await verify.Set<LS.Domain.Features.IAM.Users.Entities.TempTotpSecret>().AnyAsync());
        }

        if (method == "sso")
        {
            // The code is spent whether or not the session committed: a failed sign-in starts again at the provider.
            Assert.True((await verify.SsoAuthorizationCodes.IgnoreQueryFilters().SingleAsync()).IsDeleted);
        }

        if (method == "passkey")
        {
            Assert.Equal(committed ? 2u : 1u, (await verify.Set<LS.Domain.Features.IAM.Users.Entities.Fido2Credential>().SingleAsync()).SignatureCounter);
        }
    }

    private sealed class RejectRoleAssignment : IUserValidator<LS.Domain.Features.IAM.Users.Entities.AppUser>
    {
        private int _calls;

        public Task<IdentityResult> ValidateAsync(
            UserManager<LS.Domain.Features.IAM.Users.Entities.AppUser> manager,
            LS.Domain.Features.IAM.Users.Entities.AppUser user)
            => Task.FromResult(++_calls == 1 ? IdentityResult.Success
                : IdentityResult.Failed(new IdentityError { Code = "InjectedRoleRejection", Description = "Injected role rejection." }));
    }

    private sealed class CreationProfileFault(string mode, CancellationTokenSource cancellation) : SaveChangesInterceptor
    {
        public int Attempts { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<LS.Domain.Features.IAM.Users.Entities.AppUserProfile>()
                .Any(e => e.State == EntityState.Added))
            {
                Attempts++;

                if (mode == "failure")
                {
                    throw new InvalidOperationException("Injected profile save failure.");
                }

                if (mode == "retry" && Attempts == 1)
                {
                    throw new DbUpdateConcurrencyException("Injected profile conflict.");
                }

                if (mode == "cancel")
                {
                    cancellation.Cancel();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            return ValueTask.FromResult(result);
        }
    }

    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("retry")]
    [InlineData("cancel")]
    [InlineData("role-rejection")]
    [InlineData("missing-member")]
    public async Task User_creation_roles_and_profile_are_atomic(string mode)
    {
        var tenant = new Tenant();
        using var cancellation = new CancellationTokenSource();
        var fault = new CreationProfileFault(mode, cancellation);
        var options = new DbContextOptionsBuilder<LS.Persistence.Features.IAM.DataContext.IamDBContext>(
            Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>()).AddInterceptors(fault).Options;

        await using var db = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        await db.Database.EnsureCreatedAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(db);
        services.AddSingleton<ICurrentTenantProvider>(tenant);
        services.AddSingleton<ICurrentActorProvider>(new Actor());
        services.AddSingleton(Substitute.For<LS.Application.Features.HR.Employees.Contracts.Interfaces.IEmployeeAccountDirectory>());
        services.AddSingleton(Substitute.For<LS.Application.Features.Membership.Contracts.Interfaces.IMemberDirectory>());
        services.AddIdentityCore<LS.Domain.Features.IAM.Users.Entities.AppUser>()
            .AddRoles<LS.Domain.Features.IAM.Users.Entities.AppRole>()
            .AddEntityFrameworkStores<LS.Persistence.Features.IAM.DataContext.IamDBContext>();

        foreach (var contract in typeof(LS.Domain.Features.IAM.Contracts.IIamUnitOfWork).GetProperties()
            .Select(p => p.PropertyType)
            .Where(t => !t.IsGenericType))
        {
            var implementation = typeof(LS.Persistence.Features.IAM.IamUnitOfWork).Assembly.GetTypes()
                .Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));

            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
        services.AddScoped<LS.Domain.Features.IAM.Contracts.IIamUnitOfWork, LS.Persistence.Features.IAM.IamUnitOfWork>();
        services.AddSingleton(Substitute.For<IPublisher>());
        // The creating administrator may assign roles (CreationTest carries no permissions to delegate).
        services.AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                    [new System.Security.Claims.Claim("permission", "users.manage_roles")], "test"))
            }
        });

        services.AddSingleton<LS.Application.Features.ControlPlane.Modules.IEffectiveModulePolicy>(new TestFixtures.FixedModulePolicy(["core", "iam", "membership"]));
        services.AddScoped<LS.Infrastructure.Features.IAM.Authorization.IamDelegation>();

        if (mode == "role-rejection")
        {
            services.AddSingleton<IUserValidator<LS.Domain.Features.IAM.Users.Entities.AppUser>, RejectRoleAssignment>();
        }

        await using var provider = services.BuildServiceProvider();
        var role = new LS.Domain.Features.IAM.Users.Entities.AppRole { Id = Guid.CreateVersion7().ToString(), Name = "CreationTest" };
        Assert.True((await provider.GetRequiredService<RoleManager<LS.Domain.Features.IAM.Users.Entities.AppRole>>().CreateAsync(role)).Succeeded);
        var handlerType = typeof(LS.Infrastructure.Features.IAM.Extensions.IamModuleDI).Assembly.GetType(
            "LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers.CreateAppUser")!;

        var handler = (IRequestHandler<
            LS.Application.Features.IAM.Users.Commands.CreateAppUserCommand,
            AppResponse<LS.SharedKernel.Features.IAM.Users.Dtos.AppUserResponse>>)ActivatorUtilities.CreateInstance(provider, handlerType);

        var command = new LS.Application.Features.IAM.Users.Commands.CreateAppUserCommand(
            new LS.SharedKernel.Features.IAM.Users.Dtos.CreateAppUserRequest(
                "creation-test",
                "creation@example.test",
                "Creation-Test-Password1!",
                "Test",
                "User",
                "+254700000000",
                null,
                "Other",
                null,
                mode == "missing-member" ? Guid.CreateVersion7() : null,
                ["CreationTest"]),
            new Actor().ActorId);

        if (mode == "failure")
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(command, cancellation.Token));
        }
        else if (mode == "cancel")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Handle(command, cancellation.Token));
        }
        else
        {
            Assert.Equal(mode is not ("role-rejection" or "missing-member"), (await handler.Handle(command, cancellation.Token)).IsSuccess);
        }

        Assert.Equal(mode == "retry" ? 2 : mode is "role-rejection" or "missing-member" ? 0 : 1, fault.Attempts);
        // A later save on the same scope must not leak rolled-back entities.
        if (mode is "failure" or "cancel" or "role-rejection" or "missing-member")
        {
            Assert.Empty(db.ChangeTracker.Entries());
        }

        await db.SaveChangesAsync();
        await using var verify = new LS.Persistence.Features.IAM.DataContext.IamDBContext(
            Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>(), tenant, new Actor());

        var saved = await verify.Users.SingleOrDefaultAsync(u => u.UserName == "creation-test");

        if (mode is "failure" or "cancel" or "role-rejection" or "missing-member")
        {
            Assert.Null(saved);
            Assert.Empty(await verify.AppUserProfiles.ToListAsync());
            Assert.Equal(0, await verify.UserRoles.CountAsync(r => r.RoleId == role.Id));
        }
        else
        {
            Assert.NotNull(saved);
            Assert.Equal(tenant.TenantId, saved.TenantId);
            Assert.Equal(new Actor().ActorId, saved.CreatedBy);
            Assert.Equal(saved.Id, (await verify.AppUserProfiles.SingleAsync()).AppUserId);
            Assert.Equal(1, await verify.UserRoles.CountAsync(r => r.UserId == saved.Id && r.RoleId == role.Id));
        }
    }

    private sealed class RejectResetMetadata : IUserValidator<LS.Domain.Features.IAM.Users.Entities.AppUser>
    {
        public Task<IdentityResult> ValidateAsync(
            UserManager<LS.Domain.Features.IAM.Users.Entities.AppUser> manager,
            LS.Domain.Features.IAM.Users.Entities.AppUser user)
            => Task.FromResult(user.PasswordLastChanged is null ? IdentityResult.Success
                : IdentityResult.Failed(new IdentityError { Code = "InjectedMetadataRejection", Description = "Injected metadata rejection." }));
    }

    private sealed class ResetRevocationFault(string mode, CancellationTokenSource cancellation) : SaveChangesInterceptor
    {
        public int Attempts { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<LS.Domain.Features.IAM.Users.Entities.RefreshToken>()
                .Any(e => e.State == EntityState.Modified && e.Entity.RevokedAt != null))
            {
                Attempts++;

                if (mode == "failure")
                {
                    throw new InvalidOperationException("Injected token revocation failure.");
                }

                if (mode == "retry" && Attempts == 1)
                {
                    throw new DbUpdateConcurrencyException("Injected revocation conflict.");
                }

                if (mode == "cancel")
                {
                    cancellation.Cancel();
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            return ValueTask.FromResult(result);
        }
    }

    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("retry")]
    [InlineData("cancel")]
    [InlineData("identity-rejection")]
    public async Task Password_reset_and_token_revocation_share_one_transaction(string mode)
    {
        var tenant = new Tenant();
        using var cancellation = new CancellationTokenSource();
        var fault = new ResetRevocationFault(mode, cancellation);
        var options = new DbContextOptionsBuilder<LS.Persistence.Features.IAM.DataContext.IamDBContext>(
            Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>()).AddInterceptors(fault).Options;

        await using var db = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        await db.Database.EnsureCreatedAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(db);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<LS.Domain.Features.IAM.Users.Entities.AppUser>()
            .AddRoles<LS.Domain.Features.IAM.Users.Entities.AppRole>()
            .AddEntityFrameworkStores<LS.Persistence.Features.IAM.DataContext.IamDBContext>()
            .AddDefaultTokenProviders();

        foreach (var contract in typeof(LS.Domain.Features.IAM.Contracts.IIamUnitOfWork).GetProperties()
            .Select(p => p.PropertyType)
            .Where(t => !t.IsGenericType))
        {
            var implementation = typeof(LS.Persistence.Features.IAM.IamUnitOfWork).Assembly.GetTypes()
                .Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));

            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
        services.AddScoped<LS.Domain.Features.IAM.Contracts.IIamUnitOfWork, LS.Persistence.Features.IAM.IamUnitOfWork>();

        if (mode == "identity-rejection")
        {
            services.AddSingleton<IUserValidator<LS.Domain.Features.IAM.Users.Entities.AppUser>, RejectResetMetadata>();
        }

        services.AddSingleton(Substitute.For<IPublisher>());
        services.AddSingleton(Substitute.For<ICacheService>());
        services.AddHttpContextAccessor();
        await using var provider = services.BuildServiceProvider();
        var manager = provider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<LS.Domain.Features.IAM.Users.Entities.AppUser>>();
        var user = LS.Domain.Features.IAM.Users.Entities.AppUser.Create(
            tenant.TenantId,
            null,
            "reset-test",
            "Test",
            "User",
            "reset@example.test",
            "+254700000000",
            new Actor().ActorId);

        // Only active accounts may reset a password; revoked (inactive) accounts are refused before the transaction.
        user.IsActive = true;
        Assert.True((await manager.CreateAsync(user, "Original-Test-Password1!")).Succeeded);
        var originalHash = user.PasswordHash;
        var originalStamp = user.SecurityStamp;
        var originalChanged = user.PasswordLastChanged;
        var resetToken = await manager.GeneratePasswordResetTokenAsync(user);
        var refresh = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(
            user.Id,
            "reset-test-refresh",
            DateTimeOffset.UtcNow.AddHours(1),
            user.Id);

        db.Add(refresh);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var handlerType = typeof(LS.Infrastructure.Features.IAM.Extensions.IamModuleDI).Assembly.GetType(
            "LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers.ResetPassword")!;

        var handler = (IRequestHandler<LS.Application.Features.IAM.Users.Commands.ResetPasswordCommand, AppResponse<bool>>)
            ActivatorUtilities.CreateInstance(provider, handlerType);

        var command = new LS.Application.Features.IAM.Users.Commands.ResetPasswordCommand(
            new LS.SharedKernel.Features.IAM.Users.Dtos.ResetPasswordRequest(
                user.Email!,
                null,
                "Replacement-Test-Password2!",
                "Replacement-Test-Password2!",
                resetToken));

        if (mode == "cancel")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Handle(command, cancellation.Token));
        }
        else
        {
            Assert.Equal(mode is not ("failure" or "identity-rejection"), (await handler.Handle(command, cancellation.Token)).IsSuccess);
        }

        Assert.Equal(mode == "retry" ? 2 : mode == "identity-rejection" ? 0 : 1, fault.Attempts);
        await using var verify = new LS.Persistence.Features.IAM.DataContext.IamDBContext(
            Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>(), tenant, new Actor());

        var savedUser = await verify.Users.SingleAsync(u => u.Id == user.Id);
        var savedToken = await verify.RefreshTokens.SingleAsync(t => t.Id == refresh.Id);

        if (mode is "failure" or "cancel" or "identity-rejection")
        {
            Assert.Equal(originalHash, savedUser.PasswordHash);
            Assert.Equal(originalStamp, savedUser.SecurityStamp);
            Assert.Equal(originalChanged, savedUser.PasswordLastChanged);
            Assert.Null(savedToken.RevokedAt);
        }
        else
        {
            Assert.NotEqual(originalHash, savedUser.PasswordHash);
            Assert.NotEqual(originalStamp, savedUser.SecurityStamp);
            Assert.NotNull(savedToken.RevokedAt);
        }
    }

    private sealed class CheckoffPaymentSender : IBackgroundRequestSender
    {
        public bool Reject { get; set; } = true;
        public List<string?> References { get; } = [];

        public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken)
        {
            var command = Assert.IsType<DepositSavingsCommand>(request);
            References.Add(command.Request.ExternalReferenceId);
            var result = Reject ? AppResponses.Failure<SavingsAccountResponse>("Injected payment rejection")
                : AppResponses.Success<SavingsAccountResponse>(default!);

            return Task.FromResult((TResponse)(object)result);
        }
    }

    [Fact]
    public async Task Refresh_token_claim_is_atomic_tenant_scoped_and_rolled_back_with_its_transaction()
    {
        var tenant = new Tenant();
        var options = Options<LS.Persistence.Features.IAM.DataContext.IamDBContext>();
        var user = LS.Domain.Features.IAM.Users.Entities.AppUser.Create(tenant.TenantId, null, "rotation-test", "Test", "User", "rotation@example.test", "+254700000000", new Actor().ActorId);
        var token = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(user.Id, "phase2-test-refresh", DateTimeOffset.UtcNow.AddHours(1), user.Id);
        LS.Domain.Features.IAM.Users.Contracts.Repositories.ITokenRepository Repository(LS.Persistence.Features.IAM.DataContext.IamDBContext db)
            => (LS.Domain.Features.IAM.Users.Contracts.Repositories.ITokenRepository)Activator.CreateInstance(
                typeof(LS.Persistence.Features.IAM.DataContext.IamDBContext).Assembly.GetType("LS.Persistence.Features.IAM.Users.Repositories.IamTokenRepository")!, db)!;

        await using (var setup = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(user, token);
            await setup.SaveChangesAsync();
        }

        await using (var otherTenant = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, new Tenant(), new Actor()))
        {
            Assert.False(await Repository(otherTenant).TryUseRefreshTokenAsync(token.Token, user.Id));
        }

        await using (var rolledBack = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor()))
        {
            await using var transaction = await rolledBack.Database.BeginTransactionAsync();
            Assert.True(await Repository(rolledBack).TryUseRefreshTokenAsync(token.Token, user.Id));
            await transaction.RollbackAsync();
        }
        await using var first = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        await using var second = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        var results = await Task.WhenAll(
            Repository(first).TryUseRefreshTokenAsync(token.Token, user.Id),
            Repository(second).TryUseRefreshTokenAsync(token.Token, user.Id));

        Assert.Single(results, success => success);
        Assert.Single(results, success => !success);
        await using var verify = new LS.Persistence.Features.IAM.DataContext.IamDBContext(options, tenant, new Actor());
        var persisted = await verify.RefreshTokens.SingleAsync(t => t.Id == token.Id);
        Assert.NotNull(persisted.UsedAt);
        Assert.Equal(user.Id, persisted.UpdatedBy);
    }

    [Fact]
    public async Task Share_transfer_creates_destination_and_rejects_self_transfer_without_changing_balance()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var product = LS.Domain.Features.Banking.Shares.Entities.ShareProduct.Create("Shares", "SHR", 10, 1, new Actor().ActorId);
        var source = LS.Domain.Features.Banking.Shares.Entities.ShareAccount.Create(Guid.CreateVersion7(), product.Id, new Actor().ActorId);
        source.AddShares(100, 10, new Actor().ActorId);
        var destination = Guid.CreateVersion7();

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(product, source);
            await setup.SaveChangesAsync();
        }

        await using (var db = new BankingDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(db, tenant);
            var sender = services.GetRequiredService<ISender>();
            Assert.False((await sender.Send(new LS.Application.Features.Banking.Shares.Commands.TransferSharesCommand(source.MemberId, source.MemberId, product.Id, 10, null))).IsSuccess);
            await services.GetRequiredService<IBankingUnitOfWork>().CompleteAsync();
            Assert.True((await sender.Send(new LS.Application.Features.Banking.Shares.Commands.TransferSharesCommand(source.MemberId, destination, product.Id, 10, null))).IsSuccess);
        }
        await using var verify = new BankingDBContext(options, tenant, new Actor());
        var accounts = await verify.ShareAccounts.ToListAsync();
        Assert.Equal(2, accounts.Count);
        Assert.Equal(90, accounts.Single(a => a.MemberId == source.MemberId).TotalShares);
        Assert.Equal(10, accounts.Single(a => a.MemberId == destination).TotalShares);
        Assert.Equal(1000m, accounts.Sum(a => a.TotalValue));
        Assert.Equal(2, await verify.ShareTransactions.CountAsync());
    }

    [Theory]
    [InlineData("ordinary")]
    [InlineData("transaction")]
    [InlineData("retry")]
    [InlineData("rollback")]
    [InlineData("shared")]
    public async Task Shared_notifications_observe_only_committed_state(string path)
    {
        var tenant = new Tenant();
        var options = Options<LS.Persistence.Features.Shared.DataContext.SharedDBContext>();
        await using var db = new LS.Persistence.Features.Shared.DataContext.SharedDBContext(options, tenant, new Actor());
        await db.Database.EnsureCreatedAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(db);
        var publisher = Substitute.For<IPublisher>();
        services.AddSingleton(publisher);

        foreach (var property in typeof(LS.Domain.Features.Shared.Contracts.ISharedUnitOfWork).GetProperties())
        {
            var repository = typeof(LS.Persistence.Features.Shared.SharedUnitOfWork).Assembly.GetTypes()
                .Single(type => type.IsClass && !type.IsAbstract && property.PropertyType.IsAssignableFrom(type));

            services.AddScoped(property.PropertyType, sp => ActivatorUtilities.CreateInstance(sp, repository));
        }
        services.AddScoped<LS.Domain.Features.Shared.Contracts.ISharedUnitOfWork, LS.Persistence.Features.Shared.SharedUnitOfWork>();
        await using var provider = services.BuildServiceProvider();
        var uow = provider.GetRequiredService<LS.Domain.Features.Shared.Contracts.ISharedUnitOfWork>();
        var observed = new List<Guid>();
        publisher.Publish(Arg.Any<IDomainEvent>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var evt = Assert.IsType<LS.Domain.Features.Shared.Payments.Events.PaymentCompletedEvent>(call.Arg<IDomainEvent>());
            Assert.Null(db.Database.CurrentTransaction);
            await using var read = new LS.Persistence.Features.Shared.DataContext.SharedDBContext(options, tenant, new Actor());
            var payment = await read.PaymentRecords.SingleAsync(p => p.CustomerReference == evt.CustomerReference);
            observed.Add(payment.Id);
        });

        async Task<int> Stage(int attempt)
        {
            var payment = new LS.Domain.Features.Shared.Payments.Entities.PaymentRecord(
                Guid.CreateVersion7(),
                new LS.Domain.Shared.ValueObjects.Money(10m, "KES"),
                "Test payment",
                $"reference-{attempt}",
                "test")
            { CreatedBy = new Actor().ActorId };

            payment.UpdateStatus(LS.Domain.Features.Shared.Payments.Enums.PaymentStatus.Success);
            await uow.PaymentRecordRepository.CreateAsync(payment);
            return attempt;
        }

        if (path == "ordinary")
        {
            await Stage(1);
            await uow.CompleteAsync();
        }
        else if (path == "shared")
        {
            await Stage(1);
            await uow.CompleteWithEventsAsync();
        }
        else if (path == "transaction")
        {
            await uow.ExecuteInTransactionAsync(() => Stage(1), CancellationToken.None);
        }
        else
        {
            var attempts = 0;
            await uow.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    var result = await Stage(++attempts);
                    await db.SaveChangesAsync();
                    Assert.Empty(observed);

                    if (path == "retry" && attempts == 1)
                    {
                        throw new DbUpdateConcurrencyException("Retry after embedded save.");
                    }

                    return result;
                },
                shouldCommit: _ => path != "rollback");
        }

        await uow.CompleteAsync();
        Assert.Equal(path == "rollback" ? 0 : 1, observed.Count);
        await using var verify = new LS.Persistence.Features.Shared.DataContext.SharedDBContext(options, tenant, new Actor());
        var persisted = await verify.PaymentRecords.Select(p => p.CustomerReference).ToListAsync();
        Assert.Equal(path == "rollback" ? [] : new[] { path == "retry" ? "reference-2" : "reference-1" }, persisted);
    }

    private sealed class RealCheckoffPaymentSender(
        DbContextOptions<BankingDBContext> options, Tenant tenant, bool interruptAfterPayment) : IBackgroundRequestSender
    {
        public async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken)
        {
            await using var banking = new BankingDBContext(options, tenant, new Actor());
            await using var services = Services(banking, tenant);
            var result = await services.GetRequiredService<ISender>().Send(request, cancellationToken);

            if (interruptAfterPayment)
            {
                throw new InvalidOperationException("Simulated interruption after the Banking commit.");
            }

            return result;
        }
    }

    [Fact]
    public async Task Checkoff_replays_an_already_committed_payment_across_competing_deliveries()
    {
        var tenant = new Tenant();
        var checkoffOptions = Options<CheckOffDBContext>();
        var bankingOptions = Options<BankingDBContext>(suffix: "_banking");
        var employer = Employer.Create(tenant.TenantId, "Employer", "Contact", "employer@example.test", "+254700000000", new Actor().ActorId);
        var member = Member.Create(tenant.TenantId, "M1", "One", "Member", "m1@example.test", "+254700000001", "ID1", new DateOnly(1990, 1, 1), default, new Actor().ActorId);
        var batch = CheckoffBatch.Create(tenant.TenantId, employer.Id, "POST", DateTime.UtcNow, 100, new Actor().ActorId);
        batch.Status = CheckoffBatchStatus.Validated;
        var row = CheckoffStagingRow.Create(tenant.TenantId, batch.Id, "E1", "One", 100, 0, 0, new Actor().ActorId);
        row.ResolvedMemberId = member.Id;
        row.Status = CheckoffRowStatus.Validated;

        // The batch is prepared by another officer: whoever uploads or validates a batch may not post it.
        await using (var setup = new CheckOffDBContext(checkoffOptions, tenant, new Actor(PreparerId)))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(employer, batch, row); // Members live in Membership; CheckOff references them by MemberId only.
            await setup.SaveChangesAsync();
        }

        await using (var setup = new BankingDBContext(bankingOptions, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(SavingsProduct.Create("Savings", "SAV", 0, 0, true, 0, null, null, true, new Actor().ActorId));
            await setup.SaveChangesAsync();
        }

        var dispatched = new TaskCompletionSource<LS.Application.Features.CheckOff.IntegrationEvents.CheckoffPostingRequested>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        IHost BuildDispatchHost()
        {
            LogContext.ConfigureCurrentLogContext(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
            var builder = Host.CreateApplicationBuilder();
            builder.Services.AddSingleton<ICurrentTenantProvider>(tenant);
            builder.Services.AddSingleton<ICurrentActorProvider>(new Actor());
            builder.Services.AddScoped(_ => new CheckOffDBContext(checkoffOptions, tenant, new Actor()));
            RegisterRepositories<ICheckOffUnitOfWork>(builder.Services);
            builder.Services.AddScoped<ICheckOffUnitOfWork, CheckOffUnitOfWork>();
            builder.Services.AddScoped<
                IContextEventPublisher<ICheckOffUnitOfWork>,
                LS.Infrastructure.Contracts.Implementations.Common.ContextEventPublisher<ICheckOffUnitOfWork, CheckOffDBContext>>();

            builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<PostCheckoffBatchCommand>());
            builder.Services.AddMassTransit(bus =>
            {
                bus.AddEntityFrameworkOutbox<CheckOffDBContext>(outbox =>
                {
                    outbox.UsePostgres(false);
                    outbox.UseBusOutbox();
                    outbox.QueryDelay = TimeSpan.FromMilliseconds(100);
                });

                bus.UsingInMemory((_, cfg) => cfg.ReceiveEndpoint(
                    "checkoff-phase2",
                    endpoint =>
                        endpoint.Handler<LS.Application.Features.CheckOff.IntegrationEvents.CheckoffPostingRequested>(context =>
                        {
                            dispatched.TrySetResult(context.Message);
                            return Task.CompletedTask;
                        })));
            });

            return builder.Build();
        }

        using (var writer = BuildDispatchHost())
        {
            await using var scope = writer.Services.CreateAsyncScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new PostCheckoffBatchCommand(batch.Id));
            Assert.True(outcome.IsSuccess, outcome.Error?.Message);
        }

        await using (var saved = new CheckOffDBContext(checkoffOptions, tenant, new Actor()))
        {
            Assert.Equal(CheckoffBatchStatus.Posting, (await saved.CheckoffBatches.SingleAsync()).Status);
            Assert.Single(await saved.Set<OutboxMessage>().ToListAsync());
        }

        using var recovery = BuildDispatchHost();
        await recovery.StartAsync();
        LS.Application.Features.CheckOff.IntegrationEvents.CheckoffPostingRequested dispatch;

        try
        {
            dispatch = await dispatched.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally
        {
            await recovery.StopAsync();
        }
        Assert.Equal(tenant.TenantId, dispatch.TenantId);
        Assert.Equal(batch.Id, dispatch.BatchId);

        async Task Deliver(bool interrupt)
        {
            await using var checkoff = new CheckOffDBContext(checkoffOptions, tenant, new Actor());
            await using var banking = new BankingDBContext(bankingOptions, tenant, new Actor());
            await using var checkoffServices = Services(checkoff, tenant);
            await using var bankingServices = Services(banking, tenant);
            var checkoffUow = checkoffServices.GetRequiredService<ICheckOffUnitOfWork>();
            var child = new ChildCheckoffChunkJob(
                checkoffUow,
                new LS.Application.Features.Banking.Contracts.Implementations.CheckoffDepositTargets(
                    bankingServices.GetRequiredService<IBankingUnitOfWork>()),
                new LS.Application.Features.Loans.Contracts.Implementations.LoanOwnershipQueries(Substitute.For<ILoansUnitOfWork>()),
                new RealCheckoffPaymentSender(bankingOptions, tenant, interrupt),
                tenant);

            await new MasterCheckoffBatchJob(checkoffUow, child, tenant).ExecuteAsync(dispatch.BatchId, CancellationToken.None);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Deliver(true));

        await using (var afterFailure = new CheckOffDBContext(checkoffOptions, tenant, new Actor()))
        {
            Assert.Equal(CheckoffRowStatus.Validated, (await afterFailure.CheckoffStagingRows.SingleAsync()).Status);
            Assert.Equal(CheckoffBatchStatus.Posting, (await afterFailure.CheckoffBatches.SingleAsync()).Status);
        }

        async Task Replay()
        {
            try
            {
                await Deliver(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                await Deliver(false);
            }
        }

        await Task.WhenAll(Replay(), Replay());

        await using var verifiedCheckoff = new CheckOffDBContext(checkoffOptions, tenant, new Actor());
        await using var verifiedBanking = new BankingDBContext(bankingOptions, tenant, new Actor());
        Assert.Equal(CheckoffBatchStatus.Posted, (await verifiedCheckoff.CheckoffBatches.SingleAsync()).Status);
        Assert.Equal(CheckoffRowStatus.Processed, (await verifiedCheckoff.CheckoffStagingRows.SingleAsync()).Status);
        Assert.Equal(100m, (await verifiedBanking.SavingsAccounts.SingleAsync()).Balance);
        Assert.Equal($"CHK:{row.Id:N}:S", (await verifiedBanking.SavingsTransactions.SingleAsync()).ExternalReferenceId);
    }

    [Fact]
    public async Task Checkoff_worker_leaves_rejected_rows_retryable_and_finishes_only_after_success()
    {
        var tenant = new Tenant();
        var options = Options<CheckOffDBContext>();
        var employer = Employer.Create(tenant.TenantId, "Employer", "Contact", "employer@example.test", "+254700000000", new Actor().ActorId);
        var member = Member.Create(tenant.TenantId, "M1", "One", "Member", "m1@example.test", "+254700000001", "ID1", new DateOnly(1990, 1, 1), default, new Actor().ActorId);
        var batch = CheckoffBatch.Create(tenant.TenantId, employer.Id, "POST", DateTime.UtcNow, 100, new Actor().ActorId);
        batch.Status = CheckoffBatchStatus.Posting;
        var row = CheckoffStagingRow.Create(tenant.TenantId, batch.Id, "E1", "One", 100, 0, 0, new Actor().ActorId);
        row.ResolvedMemberId = member.Id;
        row.Status = CheckoffRowStatus.Validated;

        await using (var setup = new CheckOffDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(employer, batch, row); // Members live in Membership; CheckOff references them by MemberId only.
            await setup.SaveChangesAsync();
        }
        var banking = Substitute.For<IBankingUnitOfWork>();
        var product = SavingsProduct.Create("Savings", "SAV", 0, 0, true, 0, null, null, true, new Actor().ActorId);
        banking.SavingsProductRepository.ListAsync(Arg.Any<Func<IQueryable<SavingsProduct>, IQueryable<SavingsProduct>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<SavingsProduct> { product });

        var payments = new CheckoffPaymentSender();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await using var db = new CheckOffDBContext(options, tenant, new Actor());
            await using var services = Services(db, tenant);
            var uow = services.GetRequiredService<ICheckOffUnitOfWork>();
            var child = new ChildCheckoffChunkJob(
                uow,
                new LS.Application.Features.Banking.Contracts.Implementations.CheckoffDepositTargets(banking),
                new LS.Application.Features.Loans.Contracts.Implementations.LoanOwnershipQueries(Substitute.For<ILoansUnitOfWork>()),
                payments,
                tenant);

            var master = new MasterCheckoffBatchJob(uow, child, tenant);

            if (attempt == 0)
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => master.ExecuteAsync(batch.Id, CancellationToken.None));
            }
            else
            {
                await master.ExecuteAsync(batch.Id, CancellationToken.None);
            }

            await using var fresh = new CheckOffDBContext(options, tenant, new Actor());
            Assert.Equal(
                attempt == 0 ? CheckoffRowStatus.Validated : CheckoffRowStatus.Processed,
                (await fresh.CheckoffStagingRows.SingleAsync()).Status);

            Assert.Equal(
                attempt == 0 ? CheckoffBatchStatus.Posting : CheckoffBatchStatus.Posted,
                (await fresh.CheckoffBatches.SingleAsync()).Status);

            payments.Reject = false;
        }
        Assert.Equal(2, payments.References.Count);
        Assert.All(payments.References, reference => Assert.Equal($"CHK:{row.Id:N}:S", reference));
    }

    [Fact]
    public async Task Journal_replay_preserves_one_posting_and_rejects_changed_entries()
    {
        var tenant = new Tenant();
        var options = Options<AccountingDBContext>();
        var debit = Account.Create(tenant.TenantId, "T-DEBIT", "Test debit", AccountType.Asset, null, new Actor().ActorId);
        var credit = Account.Create(tenant.TenantId, "T-CREDIT", "Test credit", AccountType.Liability, null, new Actor().ActorId);

        await using (var setup = new AccountingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(debit, credit);
            await setup.SaveChangesAsync();
        }
        var date = new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(7);
        Guid? journalId = null;

        foreach (var amount in new[] { 100m, 100m, 90m })
        {
            await using var db = new AccountingDBContext(options, tenant, new Actor());
            await using var services = Services(db, tenant);
            var ledger = new LedgerService(
                services.GetRequiredService<IAccountingUnitOfWork>(),
                tenant,
                services.GetRequiredService<LS.Application.Features.Shared.Branches.Contracts.Interfaces.IBranchDirectory>());

            Task<AppResponse<Guid>> Post() => ledger.PostJournalAsync(
                "replay",
                "test",
                date,
                [new CreateJournalEntryRequest { AccountId = debit.Id, Debit = amount }, new CreateJournalEntryRequest { AccountId = credit.Id, Credit = amount }],
                new Actor().ActorId);
            var result = await Post();

            if (amount == 90m)
            {
                Assert.False(result.IsSuccess);
                Assert.Equal(LS.SharedKernel.Features.Shared.Common.Enums.ErrorType.Conflict, result.Error?.Type);
            }
            else
            {
                Assert.True(result.IsSuccess);

                if (journalId is not null)
                {
                    Assert.Equal(journalId, result.Data);
                }

                journalId = result.Data;
            }
        }
        await using var verify = new AccountingDBContext(options, tenant, new Actor());
        Assert.Equal(1, await verify.Journals.CountAsync(j => j.ReferenceNumber == "replay"));
    }

    [Fact]
    public async Task Fosa_rejects_invalid_cash_and_preserves_balances_across_competing_updates()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var account = LS.Domain.Features.Banking.FOSA.Entities.FosaAccount.Create(Guid.CreateVersion7(), "FOSA-TEST", new Actor().ActorId);
        account.Balance = 1000;
        var till = LS.Domain.Features.Banking.FOSA.Entities.TellerTill.Create("Test till", 10000, new Actor().ActorId);
        till.Status = LS.Domain.Features.Banking.FOSA.Enums.TillStatus.Open;
        till.CurrentBalance = 1000;
        var vault = LS.Domain.Features.Banking.FOSA.Entities.Vault.Create("Test vault", new Actor().ActorId);

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(account, till, vault);
            await setup.SaveChangesAsync();
        }
        await using var stale = new BankingDBContext(options, tenant, new Actor());
        var staleAccount = await stale.FosaAccounts.SingleAsync(a => a.Id == account.Id);
        var staleTill = await stale.TellerTills.SingleAsync(t => t.Id == till.Id);

        await using (var db = new BankingDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(db, tenant);
            var sender = services.GetRequiredService<ISender>();

            foreach (var amount in new[] { -10m, 0m, 0.001m })
            {
                Assert.False((await sender.Send(new LS.Application.Features.Banking.FOSA.Commands.OverTheCounterTransactionCommand(
                    till.Id, account.Id, LS.Domain.Features.Banking.FOSA.Enums.OtcTransactionType.CashWithdrawal, amount, "invalid"))).IsSuccess);
            }

            Assert.False((await sender.Send(new LS.Application.Features.Banking.FOSA.Commands.OverTheCounterTransactionCommand(
                till.Id, account.Id, (LS.Domain.Features.Banking.FOSA.Enums.OtcTransactionType)99, 10, "invalid"))).IsSuccess);

            Assert.False((await sender.Send(new LS.Application.Features.Banking.FOSA.Commands.VaultTransferCommand(
                till.Id,
                vault.Id,
                new LS.Domain.Features.Banking.FOSA.ValueObjects.DenominationBreakdown(1, -1, 0, 0, 0, 0, 0, 0, 0),
                "invalid"))).IsSuccess);

            await services.GetRequiredService<IBankingUnitOfWork>().CompleteAsync();
        }

        await using (var verifyRejected = new BankingDBContext(options, tenant, new Actor()))
        {
            Assert.Equal(1000, (await verifyRejected.FosaAccounts.SingleAsync(a => a.Id == account.Id)).Balance);
            Assert.Equal(1000, (await verifyRejected.TellerTills.SingleAsync(t => t.Id == till.Id)).CurrentBalance);
            Assert.Empty(await verifyRejected.FosaTransactions.ToListAsync());
        }

        await using (var db = new BankingDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(db, tenant);
            var sender = services.GetRequiredService<ISender>();
            var withdrawal = new LS.Application.Features.Banking.FOSA.Commands.OverTheCounterTransactionCommand(
                till.Id, account.Id, LS.Domain.Features.Banking.FOSA.Enums.OtcTransactionType.CashWithdrawal, 100, "withdrawal");

            Assert.True((await sender.Send(withdrawal)).IsSuccess);
            db.ChangeTracker.Clear();
            Assert.True((await sender.Send(withdrawal)).IsSuccess);
            Assert.False((await sender.Send(withdrawal with { Amount = 101 })).IsSuccess);
            db.ChangeTracker.Clear();
            var transfer = new LS.Application.Features.Banking.FOSA.Commands.VaultTransferCommand(
                till.Id,
                vault.Id,
                new LS.Domain.Features.Banking.FOSA.ValueObjects.DenominationBreakdown(0, 0, 1, 0, 0, 0, 0, 0, 0),
                "vault transfer",
                Guid.CreateVersion7());

            Assert.True((await sender.Send(transfer)).IsSuccess);
            db.ChangeTracker.Clear();
            Assert.True((await sender.Send(transfer)).IsSuccess);
            Assert.False((await sender.Send(transfer with { Remarks = "changed" })).IsSuccess);
        }
        staleAccount.Balance -= 500;
        staleTill.CurrentBalance -= 500;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
        await using var verify = new BankingDBContext(options, tenant, new Actor());
        Assert.Equal(900, (await verify.FosaAccounts.SingleAsync(a => a.Id == account.Id)).Balance);
        Assert.Equal(700, (await verify.TellerTills.SingleAsync(t => t.Id == till.Id)).CurrentBalance);
        Assert.Equal(200, (await verify.Vaults.SingleAsync(v => v.Id == vault.Id)).CurrentBalance);
        var vaultRecord = await verify.Set<LS.Domain.Features.Banking.FOSA.Entities.VaultTransfer>().SingleAsync();
        Assert.Equal(200m, vaultRecord.Amount);
        Assert.Equal(vault.Id, vaultRecord.VaultId);
        var transaction = await verify.FosaTransactions.SingleAsync();
        Assert.Equal(100, transaction.Amount);
        Assert.Equal(new Actor().ActorId, transaction.CreatedBy);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Accounting_index_upgrade_restores_uniqueness_or_preserves_conflicting_data(bool existingDuplicates)
    {
        var tenant = new Tenant();
        AccountingDBContext CreateContext() => new AccountingPostgreSqlDBContext(
            new DbContextOptionsBuilder<AccountingPostgreSqlDBContext>(Options<AccountingPostgreSqlDBContext>())
                .ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, LS.Persistence.Features.Shared.Migrations.Generators.IdempotentNpgsqlMigrationsSqlGenerator>().Options,
            tenant,
            new Actor());
        await using var db = CreateContext();
        var migrator = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
        var previous = "20260909221215_AddAccountingDLQ";
        await migrator.MigrateAsync(previous);
        var indexes = new[] { ("Accounts", "AccountCode"), ("Journals", "ReferenceNumber"), ("TransactionTypeGlMappings", "TransactionTypeCode") };
        var generator = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>();

        foreach (var (table, column) in indexes)
        {
            var name = $"IX_{table}_TenantId_{column}";
            // Reproduce the actual legacy defect: the expected name exists, but UNIQUE is missing.
            Microsoft.EntityFrameworkCore.Migrations.Operations.MigrationOperation[] operations =
            [
                new Microsoft.EntityFrameworkCore.Migrations.Operations.DropIndexOperation { Name = name, Schema = "accounting", Table = table },
                new Microsoft.EntityFrameworkCore.Migrations.Operations.CreateIndexOperation { Name = name, Schema = "accounting", Table = table, Columns = ["TenantId", column], IsUnique = false }
            ];

            foreach (var sql in generator.Generate(operations))
            {
                await db.Database.ExecuteSqlRawAsync(sql.CommandText);
            }
        }
        // The database is at an old migration, so legacy rows are written with SQL matching that schema rather than
        // through the current model, which may have columns the old schema does not.
        async Task InsertLegacyJournalAsync(string description) =>
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO accounting."Journals" ("Id", "TenantId", "ReferenceNumber", "Description", "Status", "TransactionDate", "CreatedAt", "CreatedBy")
                VALUES ({Guid.CreateVersion7()}, {tenant.TenantId}, {"upgrade-reference"}, {description}, {"Draft"}, {DateTimeOffset.UtcNow}, {DateTimeOffset.UtcNow}, {new Actor().ActorId})
                """);

        await InsertLegacyJournalAsync("Preserve this journal");

        if (existingDuplicates)
        {
            await InsertLegacyJournalAsync("Preserve this conflict too");
        }

        db.ChangeTracker.Clear();

        if (existingDuplicates)
        {
            await Assert.ThrowsAnyAsync<Exception>(() => migrator.MigrateAsync());
            Assert.DoesNotContain(await db.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("_RepairAccountingUniqueIndexes", StringComparison.Ordinal));
            Assert.Equal(2, await db.Journals.CountAsync(j => j.ReferenceNumber == "upgrade-reference"));
        }
        else
        {
            await migrator.MigrateAsync();
            Assert.False(db.Database.HasPendingModelChanges());
            Assert.Equal(1, await db.Journals.CountAsync(j => j.ReferenceNumber == "upgrade-reference"));
            db.Journals.Add(Journal.Create(tenant.TenantId, "upgrade-reference", "Must be rejected", DateTimeOffset.UtcNow, new Actor().ActorId));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        await using var verify = CreateContext();
        var uniqueCount = await verify.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE schemaname = 'accounting' AND indexname IN ('IX_Accounts_TenantId_AccountCode', 'IX_Journals_TenantId_ReferenceNumber') AND indexdef LIKE 'CREATE UNIQUE INDEX%'").SingleAsync();
        Assert.Equal(existingDuplicates ? 0 : 2, uniqueCount);
    }

    [Fact]
    public async Task Journals_default_to_operational_and_a_cutover_batch_has_at_most_one_opening_journal()
    {
        var tenant = new Tenant();
        var options = new DbContextOptionsBuilder<AccountingPostgreSqlDBContext>(Options<AccountingPostgreSqlDBContext>())
            .ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, LS.Persistence.Features.Shared.Migrations.Generators.IdempotentNpgsqlMigrationsSqlGenerator>().Options;

        await using var db = new AccountingPostgreSqlDBContext(options, tenant, new Actor());
        await db.Database.MigrateAsync();

        var operational = Journal.Create(tenant.TenantId, "OPS-1", "Operational", DateTimeOffset.UtcNow, new Actor().ActorId);
        var batchId = Guid.CreateVersion7();
        var opening = Journal.Create(tenant.TenantId, $"OB:{batchId:N}", "Opening book", DateTimeOffset.UtcNow, new Actor().ActorId);
        opening.Kind = JournalKind.Opening;
        opening.SourceBatchId = batchId;
        db.Journals.AddRange(operational, opening);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(JournalKind.Operational, (await db.Journals.SingleAsync(j => j.ReferenceNumber == "OPS-1")).Kind);
        Assert.Equal(JournalKind.Opening, (await db.Journals.SingleAsync(j => j.SourceBatchId == batchId)).Kind);

        var second = Journal.Create(tenant.TenantId, $"OB:{batchId:N}:again", "Second opening for the same batch", DateTimeOffset.UtcNow, new Actor().ActorId);
        second.Kind = JournalKind.Opening;
        second.SourceBatchId = batchId;
        db.Journals.Add(second);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Loans_migration_chain_matches_the_current_runtime_model()
    {
        var options = new DbContextOptionsBuilder<LoansPostgreSqlDBContext>(Options<LoansPostgreSqlDBContext>())
            .ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, LS.Persistence.Features.Shared.Migrations.Generators.IdempotentNpgsqlMigrationsSqlGenerator>().Options;

        await using var migrated = new LoansPostgreSqlDBContext(options);
        await migrated.Database.MigrateAsync();
        Assert.False(migrated.Database.HasPendingModelChanges());

        await using var runtime = new LoansDBContext(Options<LoansDBContext>(), new Tenant(), new Actor());
        Assert.Empty(await runtime.LoanApplications.ToListAsync());
        Assert.Empty(await runtime.CollectionCases.ToListAsync());
        Assert.Empty(await runtime.CollectionActions.ToListAsync());
        Assert.Empty(await runtime.CollectionPromises.ToListAsync());
    }

    [Fact]
    public async Task Loan_repayment_replay_saves_one_payment_and_rejects_conflicting_receipt()
    {
        var tenant = new Tenant();
        var options = Options<LoansDBContext>();
        var product = LoanProduct.Create(tenant.TenantId, "TEST", "Test loan", null, 0, InterestMethod.Flat, 12, 10000, new Actor().ActorId);
        var loan = LoanApplication.Create(tenant.TenantId, "TEST-1", Guid.CreateVersion7(), product.Id, 100, 12, 0, InterestMethod.Flat, new Actor().ActorId);
        loan.Status = LoanStatus.Disbursed;

        await using (var setup = new LoansDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(product);
            setup.Add(loan);
            await setup.SaveChangesAsync();
        }
        Guid? paymentId = null;

        foreach (var amount in new[] { 100m, 100m, 90m })
        {
            await using var db = new LoansDBContext(options, tenant, new Actor());
            await using var services = Services(db, tenant);
            var result = await services.GetRequiredService<ISender>().Send(
                new ProcessRepaymentCommand { LoanApplicationId = loan.Id, Amount = amount, ReceiptNumber = "CHK:replay" });

            if (amount == 90m)
            {
                Assert.False(result.IsSuccess);
            }
            else
            {
                Assert.True(result.IsSuccess, result.Message);

                if (paymentId is not null)
                {
                    Assert.Equal(paymentId, result.Data);
                }

                paymentId = result.Data;
            }
        }
        await using var verify = new LoansDBContext(options, tenant, new Actor());
        Assert.Equal(0, (await verify.Set<LoanApplication>().SingleAsync(l => l.Id == loan.Id)).OutstandingPrincipal);
        Assert.Equal(1, await verify.Set<LoanRepayment>().CountAsync());
    }

    [Fact]
    public async Task Savings_and_share_replay_do_not_credit_twice_or_accept_changed_amounts()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var savings = SavingsProduct.Create("Savings", "SAV", 0, 0, true, 0, null, null, true, new Actor().ActorId);
        var shares = LS.Domain.Features.Banking.Shares.Entities.ShareProduct.Create("Shares", "SHR", 10, 1, new Actor().ActorId);
        var member = Guid.CreateVersion7();

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(savings);
            setup.Add(shares);
            await setup.SaveChangesAsync();
        }

        foreach (var amount in new[] { 100m, 100m, 90m })
        {
            await using var db = new BankingDBContext(options, tenant, new Actor());
            await using var services = Services(db, tenant);
            var sender = services.GetRequiredService<ISender>();
            var deposit = await sender.Send(new DepositSavingsCommand(new DepositSavingsRequest(member, savings.Id, amount, null, "CHK:savings")));
            var purchase = await sender.Send(new LS.Application.Features.Banking.Shares.Commands.PurchaseSharesCommand(member, shares.Id, amount, null, "CHK:shares"));
            Assert.Equal(amount == 100m, deposit.IsSuccess);
            Assert.Equal(amount == 100m, purchase.IsSuccess);
        }
        await using var verify = new BankingDBContext(options, tenant, new Actor());
        Assert.Equal(100m, (await verify.Set<SavingsAccount>().SingleAsync()).Balance);
        Assert.Equal(1, await verify.Set<SavingsTransaction>().CountAsync());
        Assert.Equal(1, await verify.Set<LS.Domain.Features.Banking.Shares.Entities.ShareTransaction>().CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Banking_outbox_rolls_back_and_recovers_committed_messages_after_host_restart(bool tenantRouting)
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var defaultOptions = Options<BankingDBContext>(suffix: "_default");
        var defaultTenant = new Tenant();

        if (tenantRouting)
        {
            await using var fallback = new BankingDBContext(defaultOptions, defaultTenant, new Actor());
            await fallback.Database.EnsureCreatedAsync();
        }

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
        }

        var received = new System.Collections.Concurrent.ConcurrentDictionary<Guid, bool>();
        IHost CreateHost(bool writerHost)
        {
            LogContext.ConfigureCurrentLogContext(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
            var builder = Host.CreateApplicationBuilder();
            builder.Services.AddSingleton<ICurrentTenantProvider>(tenant);
            builder.Services.AddSingleton<ICurrentActorProvider>(new Actor());
            builder.Services.AddScoped<LS.Infrastructure.Contracts.Implementations.Common.BackgroundExecutionContext>();
            builder.Services.AddScoped(sp =>
            {
                var selected = sp.GetRequiredService<LS.Infrastructure.Contracts.Implementations.Common.BackgroundExecutionContext>().TenantId;
                return !tenantRouting || writerHost || selected == tenant.TenantId
                    ? new BankingDBContext(options, tenant, new Actor())
                    : new BankingDBContext(defaultOptions, defaultTenant, new Actor());
            });

            if (tenantRouting && !writerHost)
            {
                var stampId = Guid.CreateVersion7();
                var catalog = Substitute.For<LS.Domain.Features.ControlPlane.Contracts.IControlPlaneUnitOfWork>();
                var tenants = Substitute.For<LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories.ITenantRepository>();
                catalog.TenantRepository.Returns(tenants);
                var hostTenant = new LS.Domain.Features.ControlPlane.Tenants.Entities.Tenant
                {
                    Id = defaultTenant.TenantId,
                    DeploymentStampId = stampId,
                    Identifier = "host",
                    DisplayName = "Host",
                    HostName = "host.example.test",
                    CreatedBy = new Actor().ActorId
                };

                tenants.FindByIdAsync(defaultTenant.TenantId, Arg.Any<CancellationToken>()).Returns(hostTenant);
                tenants.ListAsync(Arg.Any<Func<IQueryable<LS.Domain.Features.ControlPlane.Tenants.Entities.Tenant>, IQueryable<Guid>>>(), Arg.Any<CancellationToken>())
                    .Returns(new List<Guid> { tenant.TenantId });

                builder.Services.AddSingleton(catalog);
                builder.Services.Configure<LS.Infrastructure.Configuration.OrgSettings>(_ => { });
                builder.Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(
                    new LS.Infrastructure.Configuration.OrgSettings { DefaultTenantId = defaultTenant.TenantId }));
            }
            builder.Services.AddMassTransit(bus =>
            {
                bus.AddEntityFrameworkOutbox<BankingDBContext>(outbox =>
                {
                    outbox.UsePostgres(false);
                    outbox.UseBusOutbox();
                    outbox.QueryDelay = TimeSpan.FromMilliseconds(100);
                });

                bus.UsingInMemory((context, cfg) => cfg.ReceiveEndpoint(
                    "phase2-recovery",
                    endpoint =>
                        endpoint.Handler<SavingsDepositedIntegrationEvent>(message =>
                        {
                            received.TryAdd(message.Message.TransactionId, true);
                            return Task.CompletedTask;
                        })));
            });

            if (tenantRouting && !writerHost)
            {
                LS.Infrastructure.Messaging.TenantOutboxDeliveryExtensions.RouteEntityFrameworkOutboxDeliveryByTenant(builder.Services);
            }

            return builder.Build();
        }
        // Mirrors ContextEventPublisher: MassTransit 8.x stages each event through a scoped bus
        // context bound explicitly to the owning DbContext.
        static async Task Stage(IServiceProvider services, BankingDBContext db, SavingsDepositedIntegrationEvent message)
        {
            using var outbox = new MassTransit.EntityFrameworkCoreIntegration.EntityFrameworkScopedBusContext<IBus, BankingDBContext>(
                services.GetRequiredService<IBus>(),
                db,
                services.GetRequiredService<MassTransit.Middleware.Outbox.IBusOutboxNotification>(),
                services.GetRequiredService<MassTransit.DependencyInjection.Bind<IBus, IClientFactory>>().Value,
                services);

            await outbox.PublishEndpoint.Publish(message);
        }
        SavingsDepositedIntegrationEvent Message(Guid id) => new(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            100m,
            "outbox-test")
        { TenantId = tenant.TenantId, TransactionId = id, OccurredAt = DateTimeOffset.UtcNow };
        var rejectedId = Guid.CreateVersion7();
        var committedIds = new[] { Guid.CreateVersion7(), Guid.CreateVersion7() };

        using (var writer = CreateHost(writerHost: true))
        {
            await using (var scope = writer.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
                await using var transaction = await db.Database.BeginTransactionAsync();
                await Stage(scope.ServiceProvider, db, Message(rejectedId));
                await db.SaveChangesAsync();
                await transaction.RollbackAsync();
            }

            await using (var fresh = new BankingDBContext(options, tenant, new Actor()))
            {
                Assert.Equal(0, await fresh.Set<OutboxMessage>().CountAsync());
            }
            // Two commits in one scope exercise the same lifecycle as an interest job's successive batches.
            await using (var scope = writer.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();

                foreach (var id in committedIds)
                {
                    await Stage(scope.ServiceProvider, db, Message(id));
                    await db.SaveChangesAsync();
                }
            }
            await using var verify = new BankingDBContext(options, tenant, new Actor());
            Assert.Equal(2, await verify.Set<OutboxMessage>().CountAsync());
            Assert.Empty(received);
        }
        using var recovery = CreateHost(writerHost: false);
        await recovery.StartAsync();

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            while (committedIds.Any(id => !received.ContainsKey(id)))
            {
                await Task.Delay(100, timeout.Token);
            }

            Assert.False(received.ContainsKey(rejectedId));
        }
        finally
        {
            await recovery.StopAsync();
        }
    }

    [Fact]
    public async Task Provider_specific_checkoff_context_resolves_tenant_and_actor_through_DI()
    {
        ServiceProvider CreateProvider(Tenant tenant)
        {
            var services = new ServiceCollection().AddLogging();
            services.AddSingleton<ICurrentTenantProvider>(tenant);
            services.AddSingleton<ICurrentActorProvider>(new Actor());
            services.AddSingleton(Options<CheckOffPostgreSqlDBContext>());
            services.AddScoped<CheckOffDBContext, CheckOffPostgreSqlDBContext>();

            return services.BuildServiceProvider();
        }
        var tenant = new Tenant();

        await using (var services = CreateProvider(tenant))
        {
            var context = services.GetRequiredService<CheckOffDBContext>();
            Assert.Equal(tenant.TenantId, context.CurrentTenantId);
            await context.Database.EnsureCreatedAsync();
            var employer = Employer.Create(Guid.Empty, "Employer", "Contact", "contact@example.test", "+254700000001", "");
            context.Add(employer);
            await context.SaveChangesAsync();
            Assert.Equal(tenant.TenantId, employer.TenantId);
            Assert.Equal(new Actor().ActorId, employer.CreatedBy);
        }

        await using (var services = CreateProvider(tenant))
        {
            Assert.Single(await services.GetRequiredService<CheckOffDBContext>().Employers.ToListAsync());
        }
        await using var otherTenant = CreateProvider(new Tenant());
        Assert.Empty(await otherTenant.GetRequiredService<CheckOffDBContext>().Employers.ToListAsync());
    }

    [Fact]
    public async Task Banking_migration_chain_matches_the_current_runtime_model()
    {
        var options = new DbContextOptionsBuilder<BankingPostgreSqlDBContext>(Options<BankingPostgreSqlDBContext>())
            .ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, LS.Persistence.Features.Shared.Migrations.Generators.IdempotentNpgsqlMigrationsSqlGenerator>().Options;

        await using var migrated = new BankingPostgreSqlDBContext(options);
        await migrated.Database.MigrateAsync();
        Assert.False(migrated.Database.HasPendingModelChanges());

        var tenant = new Tenant();
        await using var runtime = new BankingDBContext(Options<BankingDBContext>(), tenant, new Actor());
        // Query the actual tables/columns from the deployed model, including previously missing mappings.
        Assert.Empty(await runtime.SavingsAccounts.ToListAsync());
        Assert.Empty(await runtime.DepositAccounts.ToListAsync());
        Assert.Empty(await runtime.SavingsProducts.ToListAsync());
        Assert.Empty(await runtime.FosaAccounts.ToListAsync());
        Assert.Empty(await runtime.FosaTransactions.ToListAsync());
        Assert.Empty(await runtime.TellerTills.ToListAsync());
        Assert.Empty(await runtime.TillBalancingRecords.ToListAsync());
        Assert.Empty(await runtime.Vaults.ToListAsync());
    }

    [Fact]
    public async Task Interest_jobs_are_repeat_safe_bounded_and_stop_deposit_accrual_at_maturity()
    {
        var tenant = new Tenant();
        var reads = new Reads();
        var options = Options<BankingDBContext>(reads);
        var today = new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var depositProduct = new DepositProduct { Name = "Fixed", Code = "FIX", CreatedBy = new Actor().ActorId, InterestRate = 36.5m };

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(depositProduct);

            for (var i = 0; i < 201; i++)
            {
                var memberId = Guid.CreateVersion7();
                var deposit = DepositAccount.Create(memberId, depositProduct.Id, today.AddDays(2), new Actor().ActorId);
                deposit.Balance = 10000;
                setup.Add(deposit);
            }
            await setup.SaveChangesAsync();
        }
        // Repeat each date using a fresh scope/context, as a restarted background worker would.
        foreach (var date in new[] { today, today, today.AddDays(1), today.AddDays(1) })
        {
            await using var context = new BankingDBContext(options, tenant, new Actor());
            await using var services = Services(context, tenant, clock: new FixedClock(date));
            reads.Count = 0;
            await ActivatorUtilities.CreateInstance<CalculateDepositInterestJob>(services).ProcessAsync(CancellationToken.None);
            Assert.InRange(reads.Count, 1, 8);
        }

        await using (var fresh = new BankingDBContext(options, tenant, new Actor()))
        {
            Assert.All(await fresh.DepositAccounts.ToListAsync(), a => Assert.Equal(20m, a.AccruedInterest));
        }

        for (var run = 0; run < 2; run++)
        {
            await using var context = new BankingDBContext(options, tenant, new Actor());
            await using var services = Services(context, tenant, clock: new FixedClock(today.AddDays(2)));
            await ActivatorUtilities.CreateInstance<CalculateDepositInterestJob>(services).ProcessAsync(CancellationToken.None);
            await ActivatorUtilities.CreateInstance<ProcessDepositMaturitiesJob>(services).ProcessAsync(CancellationToken.None);
        }
        await using var final = new BankingDBContext(options, tenant, new Actor());
        Assert.All(
            await final.DepositAccounts.ToListAsync(),
            a =>
            {
                Assert.Equal(10017m, a.Balance); // 20 interest less 15% tax
                Assert.Equal(0m, a.AccruedInterest);
            });

        Assert.Equal(402, await final.DepositTransactions.CountAsync()); // interest and tax
    }

    [Fact]
    public async Task Failed_interest_payment_leaves_no_partial_balances_or_transactions()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var product = SavingsProduct.Create("Savings", "SAV", 36.5m, 0, true, 0, null, null, true, new Actor().ActorId);
        await using var context = new BankingDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        var run = new SavingsInterestRun
        {
            SavingsProductId = product.Id,
            Year = 2025,
            Status = SavingsInterestRunStatus.Approved,
            PreparedBy = new Actor().ActorId,
            CreatedBy = new Actor().ActorId
        };

        context.AddRange(product, run);

        for (var i = 0; i < 2; i++)
        {
            var account = SavingsAccount.Create(Guid.CreateVersion7(), product.Id, new Actor().ActorId);
            account.Balance = 10000;
            context.Add(account);
            context.Add(new SavingsInterestAllocation
            {
                SavingsInterestRunId = run.Id,
                SavingsAccountId = account.Id,
                MemberId = account.MemberId,
                Interest = 10,
                CreatedBy = new Actor().ActorId
            });
        }
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        await using var services = Services(context, tenant, failInterestPublication: true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.GetRequiredService<ISender>().Send(new PaySavingsInterestCommand(run.Id)));
        await services.GetRequiredService<IBankingUnitOfWork>().CompleteAsync();
        await using var fresh = new BankingDBContext(options, tenant, new Actor());
        Assert.All(
            await fresh.SavingsAccounts.ToListAsync(),
            a => Assert.Equal(10000m, a.Balance));

        Assert.All(await fresh.SavingsInterestAllocations.ToListAsync(), a => Assert.Null(a.PaidAt));
        Assert.Equal(SavingsInterestRunStatus.Approved, (await fresh.SavingsInterestRuns.SingleAsync()).Status);
        Assert.False(await fresh.SavingsTransactions.AnyAsync());
    }

    [Fact]
    public async Task Banking_rejects_competing_detached_balance_updates()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var product = SavingsProduct.Create("Savings", "SAV", 0, 0, true, 0, null, null, true, new Actor().ActorId);
        var account = SavingsAccount.Create(Guid.CreateVersion7(), product.Id, new Actor().ActorId);

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(product, account);
            await setup.SaveChangesAsync();
        }
        await using var first = new BankingDBContext(options, tenant, new Actor());
        await using var second = new BankingDBContext(options, tenant, new Actor());
        await using var firstServices = Services(first, tenant);
        await using var secondServices = Services(second, tenant);
        var firstUow = firstServices.GetRequiredService<IBankingUnitOfWork>();
        var secondUow = secondServices.GetRequiredService<IBankingUnitOfWork>();
        var a = await firstUow.SavingsAccountRepository.FirstOrDefaultAsync(x => x.Id == account.Id);
        var b = await secondUow.SavingsAccountRepository.FirstOrDefaultAsync(x => x.Id == account.Id);
        a!.Balance += 100;
        b!.Balance += 200;
        await firstUow.SavingsAccountRepository.UpdateAsync(a);
        await secondUow.SavingsAccountRepository.UpdateAsync(b);
        await firstUow.CompleteAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondUow.CompleteAsync());
        await using var fresh = new BankingDBContext(options, tenant, new Actor());
        Assert.Equal(100m, (await fresh.SavingsAccounts.SingleAsync()).Balance);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retry_failure_clears_writes_even_after_database_save(bool concurrencyFailure)
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        await using var context = new HrDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        await using var services = Services(context, tenant);
        var uow = services.GetRequiredService<IHrUnitOfWork>();
        var attempts = 0;
        var original = concurrencyFailure ? new DbUpdateConcurrencyException("Injected conflict") : new InvalidOperationException("Injected failure") as Exception;
        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => uow.ExecuteInTransactionWithRetryAsync<int>(
            async () =>
            {
                attempts++;
                await uow.PayrollPeriodRepository.CreateAsync(PayrollPeriod.Create(2025, attempts, new Actor().ActorId));
                await context.SaveChangesAsync();
                throw original;
            },
            maxRetries: 2,
            baseDelayMs: 0));

        Assert.Same(original, thrown);
        Assert.Equal(concurrencyFailure ? 2 : 1, attempts);
        Assert.Empty(context.ChangeTracker.Entries());
        await uow.CompleteAsync();
        await using var fresh = new HrDBContext(options, tenant, new Actor());
        Assert.False(await fresh.PayrollPeriods.AnyAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retry_cancellation_rolls_back_and_stops_further_attempts(bool duringBackoff)
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        await using var context = new HrDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        await using var services = Services(context, tenant);
        var uow = services.GetRequiredService<IHrUnitOfWork>();
        using var cancellation = new CancellationTokenSource();
        var attempts = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => uow.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                attempts++;
                await uow.PayrollPeriodRepository.CreateAsync(PayrollPeriod.Create(2025, attempts, new Actor().ActorId));
                await context.SaveChangesAsync();
                cancellation.Cancel();

                if (duringBackoff)
                {
                    throw new DbUpdateConcurrencyException("Injected conflict before backoff");
                }

                return true;
            },
            baseDelayMs: 60000,
            cancellationToken: cancellation.Token));

        Assert.Equal(1, attempts);
        Assert.Empty(context.ChangeTracker.Entries());
        await uow.CompleteAsync();
        await using var fresh = new HrDBContext(options, tenant, new Actor());
        Assert.False(await fresh.PayrollPeriods.AnyAsync());
    }

    [Fact]
    public async Task Retry_reloads_after_conflict_and_commits_only_the_successful_attempt()
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        await using var context = new HrDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        await using var services = Services(context, tenant);
        var uow = services.GetRequiredService<IHrUnitOfWork>();
        var attempts = 0;
        var result = await uow.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                attempts++;
                Assert.False(await uow.PayrollPeriodRepository.AnyAsync(p => p.Year == 2025));
                await uow.PayrollPeriodRepository.CreateAsync(PayrollPeriod.Create(2025, attempts, new Actor().ActorId));

                if (attempts == 1)
                {
                    await context.SaveChangesAsync();
                    throw new DbUpdateConcurrencyException("Injected first-attempt conflict");
                }
                return attempts;
            },
            baseDelayMs: 0);

        Assert.Equal(2, result);
        await using var fresh = new HrDBContext(options, tenant, new Actor());
        Assert.Equal(2, (await fresh.PayrollPeriods.SingleAsync()).Month);
    }

    [Fact]
    public async Task Explicit_commit_predicate_rolls_back_already_saved_writes_on_expected_rejection()
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        await using var context = new HrDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        await using var services = Services(context, tenant);
        var uow = services.GetRequiredService<IHrUnitOfWork>();
        var result = await uow.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                await uow.PayrollPeriodRepository.CreateAsync(PayrollPeriod.Create(2025, 1, new Actor().ActorId));
                // Reproduce an embedded persistence API (such as Identity) saving before returning failure.
                await context.SaveChangesAsync();
                return AppResponses.Failure<bool>(AppError.BusinessRule("Expected rejection after an embedded save."));
            },
            shouldCommit: response => response.IsSuccess);

        Assert.False(result.IsSuccess);
        Assert.Empty(context.ChangeTracker.Entries());
        await uow.CompleteAsync();
        await using var fresh = new HrDBContext(options, tenant, new Actor());
        Assert.Empty(await fresh.PayrollPeriods.ToListAsync());
    }

    [Fact]
    public async Task Rejected_result_can_still_commit_intentional_diagnostics()
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        await using var context = new HrDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        await using var services = Services(context, tenant);
        var uow = services.GetRequiredService<IHrUnitOfWork>();
        var result = await uow.ExecuteInTransactionWithRetryAsync(async () =>
        {
            await uow.PayrollPeriodRepository.CreateAsync(PayrollPeriod.Create(2025, 1, new Actor().ActorId));
            return LS.SharedKernel.Dtos.Common.AppResponses.Failure<bool>("Expected rejection after intentional writes.");
        });

        Assert.False(result.IsSuccess);
        await using var fresh = new HrDBContext(options, tenant, new Actor());
        Assert.Single(await fresh.PayrollPeriods.ToListAsync());
    }

    [Fact]
    public async Task Savings_deposits_and_withdrawal_persist_balances_and_fee_from_fresh_contexts()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var memberId = Guid.CreateVersion7();
        var product = SavingsProduct.Create("Savings", "SAV", 0, 10, true, 5, null, null, true, new Actor().ActorId);

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(product);
            await setup.SaveChangesAsync();
        }
        // The second deposit must update a detached existing account, not just insert a transaction.
        foreach (var amount in new[] { 100m, 50m })
        {
            await using var context = new BankingDBContext(options, tenant, new Actor());
            await using var services = Services(context, tenant);
            var result = await services.GetRequiredService<ISender>().Send(new DepositSavingsCommand(
                new DepositSavingsRequest(memberId, product.Id, amount, null, null)));

            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        await using (var context = new BankingDBContext(options, tenant, new Actor()))
        {
            Assert.Equal(150m, (await context.SavingsAccounts.AsNoTracking().SingleAsync()).Balance);
            await using var services = Services(context, tenant);
            var result = await services.GetRequiredService<ISender>().Send(new WithdrawSavingsCommand(
                new WithdrawSavingsRequest(memberId, product.Id, 40m, null, null)));

            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(105m, result.Data!.Balance);
        }

        await using (var fresh = new BankingDBContext(options, tenant, new Actor()))
        {
            var account = await fresh.SavingsAccounts.SingleAsync();
            Assert.Equal(105m, account.Balance);
            Assert.Equal(95m, account.GetAvailableBalance(product.MinimumBalance));
            var transactions = await fresh.SavingsTransactions.ToListAsync();
            Assert.Equal(4, transactions.Count);
            Assert.Equal(150m, transactions.Where(t => t.Type == SavingsTransactionType.Deposit).Sum(t => t.Amount));
            Assert.Equal(40m, Assert.Single(transactions, t => t.Type == SavingsTransactionType.Withdrawal).Amount);
            Assert.Equal(5m, Assert.Single(transactions, t => t.Type == SavingsTransactionType.Fee).Amount);
        }
    }

    [Fact]
    public async Task First_savings_deposit_does_not_commit_an_empty_account_when_publication_fails()
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var product = SavingsProduct.Create("Savings", "SAV", 0, 0, true, 0, null, null, true, new Actor().ActorId);

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(product);
            await setup.SaveChangesAsync();
        }

        await using (var context = new BankingDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(context, tenant, failSavingsPublication: true);
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => services.GetRequiredService<ISender>()
                .Send(new DepositSavingsCommand(new DepositSavingsRequest(Guid.CreateVersion7(), product.Id, 100, null, null))));

            Assert.Equal("Injected publication failure.", failure.Message);
        }
        await using var fresh = new BankingDBContext(options, tenant, new Actor());
        Assert.False(await fresh.SavingsAccounts.AnyAsync());
        Assert.False(await fresh.SavingsTransactions.AnyAsync());
    }

    [Theory]
    [InlineData(100, false, 100)]
    [InlineData(110, true, 0)]
    public async Task Early_withdrawal_checks_penalty_before_staging_changes(decimal balance, bool succeeds, decimal expectedBalance)
    {
        var tenant = new Tenant();
        var options = Options<BankingDBContext>();
        var product = new DepositProduct { Name = "Fixed", Code = "FIX", CreatedBy = new Actor().ActorId, PenaltyStrategy = EarlyWithdrawalPenaltyStrategy.FlatPercentage, FlatPenaltyRate = 10 };
        var account = DepositAccount.Create(Guid.CreateVersion7(), product.Id, DateTimeOffset.UtcNow.AddMonths(1), new Actor().ActorId);
        account.Balance = balance;
        account.AccruedInterest = 25;

        await using (var setup = new BankingDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(product, account);
            await setup.SaveChangesAsync();
        }

        await using (var context = new BankingDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(context, tenant);
            var result = await services.GetRequiredService<ISender>().Send(new WithdrawFromDepositCommand(account.Id, new DepositTransactionRequest(100, "test")));
            Assert.Equal(succeeds, result.IsSuccess);
            // A later save on the same unit of work must not charge a rejected withdrawal's penalty.
            await services.GetRequiredService<IBankingUnitOfWork>().CompleteAsync(CancellationToken.None);
        }
        await using var fresh = new BankingDBContext(options, tenant, new Actor());
        var persisted = await fresh.DepositAccounts.SingleAsync();
        Assert.Equal(expectedBalance, persisted.Balance);
        Assert.Equal(25m, persisted.AccruedInterest);
        var transactions = await fresh.DepositTransactions.ToListAsync();
        Assert.Equal(succeeds ? 2 : 0, transactions.Count);

        if (succeeds)
        {
            Assert.Equal(10m, Assert.Single(transactions, t => t.Type == DepositTransactionType.Penalty).Amount);
            Assert.Equal(100m, Assert.Single(transactions, t => t.Type == DepositTransactionType.Withdrawal).Amount);
        }
    }

    [Fact]
    public async Task Payroll_uses_period_configuration_and_preserves_prior_run_from_a_fresh_context()
    {
        var tenant = new Tenant();
        var reads = new Reads();
        var options = Options<HrDBContext>(reads);
        Guid periodId;

        await using (var context = new HrDBContext(options, tenant, new Actor()))
        {
            await context.Database.EnsureCreatedAsync();
            var department = Department.Create("PAY", "Payroll", "", new Actor().ActorId);
            var employee = Employee.Create("E1", "e1@example.test", "One", "Employee", "123", "+254", "700000001", "+254700000001", department.Id, null, new Actor().ActorId);
            var period = PayrollPeriod.Create(2025, 1, new Actor().ActorId);
            periodId = period.Id;
            var effective = PayrollStatutoryConfiguration.Create(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), 0, 0, 0, 0, 0, 0, new Actor().ActorId);
            effective.AddOrUpdatePayeTaxBand(0, null, 10);
            var future = PayrollStatutoryConfiguration.Create(new DateTimeOffset(2025, 2, 1, 0, 0, 0, TimeSpan.Zero), 0, 0, 0, 0, 0, 0, new Actor().ActorId);
            future.AddOrUpdatePayeTaxBand(0, null, 90);
            context.AddRange(department, employee, period, effective, future, EmployeeSalary.Create(employee.Id, 10000, new Actor().ActorId));
            await context.SaveChangesAsync();
        }

        await using (var context = new HrDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(context, tenant);
            reads.Count = 0;
            var result = await services.GetRequiredService<ISender>().Send(new RunPayrollCommand(periodId));
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.InRange(reads.Count, 1, 9);
        }
        Guid payslipId;

        await using (var fresh = new HrDBContext(options, tenant, new Actor()))
        {
            var payslip = await fresh.Payslips.SingleAsync(p => p.PayrollPeriodId == periodId);
            Assert.Equal(1000m, payslip.PayeAmount);
            Assert.Equal(9000m, payslip.NetPay);
            payslipId = payslip.Id;
            Assert.NotNull((await fresh.PayrollPeriods.SingleAsync(p => p.Id == periodId)).ProcessedAt);
            await using var services = Services(fresh, tenant);
            Assert.False((await services.GetRequiredService<ISender>().Send(new RunPayrollCommand(periodId))).IsSuccess);
        }
        await using var verify = new HrDBContext(options, tenant, new Actor());
        Assert.Equal(payslipId, (await verify.Payslips.SingleAsync(p => p.PayrollPeriodId == periodId)).Id);
    }

    [Fact]
    public async Task Close_payroll_refuses_the_actor_who_ran_it_and_records_an_independent_closer()
    {
        var tenant = new Tenant();
        var closer = new Actor();
        var options = Options<HrDBContext>();
        var ranByCloser = PayrollPeriod.Create(2025, 1, closer.ActorId);
        ranByCloser.RecordPayrollRun(closer.ActorId);
        var ranByPreparer = PayrollPeriod.Create(2025, 2, PreparerId);
        ranByPreparer.RecordPayrollRun(PreparerId);

        await using (var setup = new HrDBContext(options, tenant, new Actor(PreparerId)))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.AddRange(ranByCloser, ranByPreparer);
            await setup.SaveChangesAsync();
        }

        await using (var context = new HrDBContext(options, tenant, closer))
        {
            await using var services = Services(context, tenant);
            var sender = services.GetRequiredService<ISender>();
            var own = await sender.Send(new ClosePayrollPeriodCommand(ranByCloser.Id));
            var independent = await sender.Send(new ClosePayrollPeriodCommand(ranByPreparer.Id));
            Assert.Equal(ErrorType.Forbidden, own.Error?.Type);
            Assert.True(independent.IsSuccess, independent.Error?.Message);
        }

        await using var fresh = new HrDBContext(options, tenant, closer);
        var refused = await fresh.PayrollPeriods.SingleAsync(p => p.Id == ranByCloser.Id);
        var closed = await fresh.PayrollPeriods.SingleAsync(p => p.Id == ranByPreparer.Id);
        Assert.Equal(PayrollPeriodStatus.Open, refused.Status);
        Assert.Null(refused.ClosedBy);
        Assert.Equal(PayrollPeriodStatus.Closed, closed.Status);
        Assert.Equal(PreparerId, closed.ProcessedBy);
        Assert.Equal(closer.ActorId, closed.ClosedBy);
        Assert.NotNull(closed.ClosedAt);
    }

    [Fact]
    public async Task Close_payroll_persists_then_reports_conflict_and_missing_period()
    {
        var tenant = new Tenant();
        var actor = new Actor();
        var options = Options<HrDBContext>();
        var period = PayrollPeriod.Create(2025, 1, actor.ActorId);

        await using (var setup = new HrDBContext(options, tenant, actor))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Add(period);
            await setup.SaveChangesAsync();
        }

        await using (var context = new HrDBContext(options, tenant, actor))
        {
            await using var services = Services(context, tenant);
            var response = await services.GetRequiredService<ISender>().Send(new ClosePayrollPeriodCommand(period.Id));
            Assert.True(response.IsSuccess, response.Error?.Message);
            Assert.True(response.Data);
        }

        await using var fresh = new HrDBContext(options, tenant, actor);
        Assert.Equal(PayrollPeriodStatus.Closed, (await fresh.PayrollPeriods.SingleAsync()).Status);
        await using var verification = Services(fresh, tenant);
        var sender = verification.GetRequiredService<ISender>();
        var repeated = await sender.Send(new ClosePayrollPeriodCommand(period.Id));
        var missing = await sender.Send(new ClosePayrollPeriodCommand(Guid.CreateVersion7()));

        Assert.Equal(ErrorType.Conflict, repeated.Error?.Type);
        Assert.Equal(ErrorType.NotFound, missing.Error?.Type);
    }

    [Fact]
    public async Task Transaction_rollback_discards_staged_mutations_even_when_context_is_reused()
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        await using var context = new HrDBContext(options, tenant, new Actor());
        await context.Database.EnsureCreatedAsync();
        await using var services = Services(context, tenant);
        var uow = services.GetRequiredService<IHrUnitOfWork>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.ExecuteInTransactionAsync<bool>(
            async () =>
            {
                await uow.PayrollPeriodRepository.CreateAsync(PayrollPeriod.Create(2025, 2, new Actor().ActorId));
                await context.SaveChangesAsync(); // Simulate a downstream failure after a database write inside the transaction.
                throw new InvalidOperationException("Injected failure after saving");
            },
            CancellationToken.None));

        await uow.CompleteAsync();
        await using var fresh = new HrDBContext(options, tenant, new Actor());
        Assert.Empty(await fresh.PayrollPeriods.ToListAsync());
    }

    [Fact]
    public async Task Validation_persists_rows_batches_and_rejects_duplicate_payroll_numbers()
    {
        var tenant = new Tenant();
        var reads = new Reads();
        var options = Options<CheckOffDBContext>(reads);
        Guid validId;
        Guid invalidId;

        await using (var context = new CheckOffDBContext(options, tenant, new Actor()))
        {
            await context.Database.EnsureCreatedAsync();
            var employer = Employer.Create(tenant.TenantId, "Employer", "Contact", "employer@example.test", "+254700000000", new Actor().ActorId);
            var member = Member.Create(tenant.TenantId, "M1", "One", "Member", "m1@example.test", "+254700000001", "ID1", new DateOnly(1990, 1, 1), default, new Actor().ActorId);
            var valid = CheckoffBatch.Create(tenant.TenantId, employer.Id, "VALID", DateTime.SpecifyKind(new DateTime(2025, 1, 1), DateTimeKind.Utc), 200, new Actor().ActorId);
            var invalid = CheckoffBatch.Create(tenant.TenantId, employer.Id, "DUPLICATE", DateTime.SpecifyKind(new DateTime(2025, 1, 1), DateTimeKind.Utc), 20, new Actor().ActorId);
            validId = valid.Id;
            invalidId = invalid.Id;
            context.AddRange(employer, valid, invalid, MemberEmployment.Create(tenant.TenantId, member.Id, employer.Id, "E1", new Actor().ActorId));
            context.AddRange(
                CheckoffStagingRow.Create(tenant.TenantId, valid.Id, "E1", "One", 10, 0, 0, new Actor().ActorId),
                CheckoffStagingRow.Create(tenant.TenantId, invalid.Id, "E1", "One", 10, 0, 0, new Actor().ActorId),
                CheckoffStagingRow.Create(tenant.TenantId, invalid.Id, "E1", "One", 10, 0, 0, new Actor().ActorId));

            for (var number = 2; number <= 20; number++)
            {
                var payrollNumber = "E" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                context.Add(MemberEmployment.Create(tenant.TenantId, member.Id, employer.Id, payrollNumber, new Actor().ActorId));
                context.Add(CheckoffStagingRow.Create(tenant.TenantId, valid.Id, payrollNumber, "One", 10, 0, 0, new Actor().ActorId));
            }
            await context.SaveChangesAsync();
        }

        await using (var context = new CheckOffDBContext(options, tenant, new Actor()))
        {
            await using var services = Services(context, tenant);
            var sender = services.GetRequiredService<ISender>();
            reads.Count = 0;
            Assert.True((await sender.Send(new ValidateCheckoffBatchCommand(validId))).Data);
            Assert.InRange(reads.Count, 1, 3);
            var rejected = await sender.Send(new ValidateCheckoffBatchCommand(invalidId));
            Assert.True(rejected.IsSuccess);
            Assert.False(rejected.Data);
            Assert.Null(rejected.Error);
        }

        await using (var fresh = new CheckOffDBContext(options, tenant, new Actor()))
        {
            Assert.Equal(CheckoffBatchStatus.Validated, (await fresh.CheckoffBatches.SingleAsync(b => b.Id == validId)).Status);
            var validatedRows = await fresh.CheckoffStagingRows.Where(r => r.CheckoffBatchId == validId).ToListAsync();
            Assert.Equal(20, validatedRows.Count);
            Assert.All(validatedRows, row => Assert.Equal(CheckoffRowStatus.Validated, row.Status));
            Assert.Equal(CheckoffBatchStatus.Failed, (await fresh.CheckoffBatches.SingleAsync(b => b.Id == invalidId)).Status);
            Assert.All(
                await fresh.CheckoffStagingRows.Where(r => r.CheckoffBatchId == invalidId).ToListAsync(),
                r =>
                {
                    Assert.Null(r.ResolvedMemberId);
                    Assert.Contains("Duplicate", r.ExceptionReason);
                });
        }
        await using var otherTenant = new CheckOffDBContext(options, new Tenant(), new Actor());
        Assert.Empty(await otherTenant.CheckoffBatches.ToListAsync());
        Assert.Empty(await otherTenant.CheckoffStagingRows.ToListAsync());
    }

    [Fact]
    public async Task Two_payroll_runs_cannot_both_commit_the_same_period()
    {
        var tenant = new Tenant();
        var options = Options<HrDBContext>();
        Guid periodId;

        await using (var setup = new HrDBContext(options, tenant, new Actor()))
        {
            await setup.Database.EnsureCreatedAsync();
            var period = PayrollPeriod.Create(2025, 3, new Actor().ActorId);
            setup.Add(period);
            periodId = period.Id;
            await setup.SaveChangesAsync();
        }
        await using var first = new HrDBContext(options, tenant, new Actor());
        await using var second = new HrDBContext(options, tenant, new Actor());
        var firstPeriod = await first.PayrollPeriods.SingleAsync(p => p.Id == periodId);
        var secondPeriod = await second.PayrollPeriods.SingleAsync(p => p.Id == periodId);
        firstPeriod.RecordPayrollRun(new Actor().ActorId);
        secondPeriod.RecordPayrollRun(new Actor().ActorId);
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}
