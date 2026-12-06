using System.Linq.Expressions;
using System.Text;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Dtos;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.IAM.Users.Queries;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Contracts.Repositories;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Contracts.Settings;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.QueryHandlers;
using LS.Persistence.Features.IAM.DataContext;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// A signed-in user can remove their own passkeys, including ones left over from another local address, and the list
/// shows which domain each was registered for. Ported from StarterTemplate #48.
/// </summary>
public sealed class PasskeyManagementTests : IAsyncDisposable
{
    private static readonly Guid TenantId = Guid.CreateVersion7();
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    public PasskeyManagementTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantProvider(TenantId),
            new FixedActorProvider("test-actor")));

        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
    }

    private IamDBContext Context => _scope.ServiceProvider.GetRequiredService<IamDBContext>();

    private UserManager<AppUser> Users => _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    [Fact]
    public async Task RemovingAPasskeySoftDeletesOnlyTheCallersOwnCredential()
    {
        var owner = await AddUserAsync("owner");
        var other = await AddUserAsync("other");
        var owned = AddCredential(owner, [21], "llansacco.localhost");
        var foreign = AddCredential(other, [22], "llansacco.localhost");
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        var remove = new RemovePasskey(CurrentUser(owner.Id), UnitOfWork(), NullLogger<RemovePasskey>.Instance);

        var denied = await remove.Handle(new RemovePasskeyCommand(foreign.Id), CancellationToken.None);
        Assert.False(denied.IsSuccess);
        Assert.Equal("Passkey not found.", denied.Error?.Message);
        Assert.False((await StoredAsync(foreign.Id)).IsDeleted);

        var removed = await remove.Handle(new RemovePasskeyCommand(owned.Id), CancellationToken.None);
        Assert.True(removed.IsSuccess);
        var stored = await StoredAsync(owned.Id);
        Assert.True(stored.IsDeleted);
        Assert.Equal(owner.Id, stored.DeletedBy);
        Assert.NotNull(stored.DeletedAt);

        // A removed passkey is gone from normal reads, so it can no longer be found to sign in or be removed again.
        Assert.False(await Context.Fido2Credentials.AsNoTracking().AnyAsync(item => item.Id == owned.Id));
        Assert.False((await remove.Handle(new RemovePasskeyCommand(owned.Id), CancellationToken.None)).IsSuccess);

        var anonymous = new RemovePasskey(CurrentUser(string.Empty), UnitOfWork(), NullLogger<RemovePasskey>.Instance);
        Assert.False((await anonymous.Handle(new RemovePasskeyCommand(foreign.Id), CancellationToken.None)).IsSuccess);
        Assert.False((await StoredAsync(foreign.Id)).IsDeleted);
    }

    [Fact]
    public async Task PasskeyListShowsEachDomainAndFlagsOnesThatCannotSignInHere()
    {
        var owner = await AddUserAsync("lister");
        var current = AddCredential(owner, [31], "llansacco.localhost");
        var moved = AddCredential(owner, [32], "localhost");
        var legacy = AddCredential(owner, [33], null);
        var removed = AddCredential(owner, [34], "llansacco.localhost");
        removed.MarkAsDeleted(owner.Id);
        await Context.SaveChangesAsync();
        var list = new GetPasskeys(
            CurrentUser(owner.Id),
            Users,
            Options.Create(new PasskeySettings { ServerDomain = "LlanSacco.localhost" }));

        var response = await list.Handle(new GetPasskeysQuery(), CancellationToken.None);

        Assert.True(response.IsSuccess);
        Assert.Equal(3, response.Data!.Count);
        var byId = response.Data.ToDictionary(item => item.Id);
        Assert.Equal("llansacco.localhost", byId[current.Id].Domain);
        Assert.True(byId[current.Id].IsUsableHere);
        Assert.Equal("localhost", byId[moved.Id].Domain);
        Assert.False(byId[moved.Id].IsUsableHere);
        Assert.Null(byId[legacy.Id].Domain);
        Assert.False(byId[legacy.Id].IsUsableHere);
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    private async Task<AppUser> AddUserAsync(string name)
    {
        var user = AppUser.Create(TenantId, null, name, "Test", "User", $"{name}@example.test", "+254700000000", "test-actor");
        Assert.True((await Users.CreateAsync(user)).Succeeded);
        return user;
    }

    private Fido2Credential AddCredential(AppUser user, byte[] credentialId, string? domain)
    {
        var credential = new Fido2Credential
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            TenantId = TenantId,
            CredentialId = credentialId,
            UserHandle = Encoding.UTF8.GetBytes(user.Id),
            PublicKey = [1],
            RegDate = DateTimeOffset.UnixEpoch,
            RelyingPartyDomain = domain,
            CreatedBy = user.Id
        };

        Context.Fido2Credentials.Add(credential);
        return credential;
    }

    private Task<Fido2Credential> StoredAsync(Guid id) => Context.Fido2Credentials.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Id == id);

    // The handler's Unit of Work over the same context: reads honour query filters, writes are saved on commit.
    private IIamUnitOfWork UnitOfWork()
    {
        var context = Context;
        var repository = Substitute.For<IFido2CredentialRepository>();
        repository.FirstOrDefaultAsync(Arg.Any<Expression<Func<Fido2Credential, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => context.Fido2Credentials.AsNoTracking()
                .FirstOrDefaultAsync(call.Arg<Expression<Func<Fido2Credential, bool>>>(), call.Arg<CancellationToken>()));

        repository.UpdateAsync(Arg.Any<Fido2Credential>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var credential = call.Arg<Fido2Credential>();
                context.Fido2Credentials.Update(credential);
                return Task.FromResult(credential);
            });

        var unitOfWork = Substitute.For<IIamUnitOfWork>();
        unitOfWork.Fido2CredentialRepository.Returns(repository);
        unitOfWork.CompleteAsync(Arg.Any<CancellationToken>())
            .Returns(call => context.SaveChangesAsync(call.Arg<CancellationToken>()));

        return unitOfWork;
    }

    private static IUserContextService CurrentUser(string userId)
    {
        var context = Substitute.For<IUserContextService>();
        context.GetCurrentContext().Returns(new UserIdentityContext { AppUserId = userId, TenantId = TenantId });
        return context;
    }

    private sealed class FixedTenantProvider(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
