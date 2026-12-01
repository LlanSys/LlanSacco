using System.Security.Claims;
using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.ControlPlane.Staff;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Staff;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.Shared.Notifications.Dtos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LS.Tests.Unit.Features.ControlPlane;

/// <summary>
/// Platform staff changes are delegated (only permissions you hold), never self-service, keep a staff administrator,
/// and are audited.
/// </summary>
public sealed class PlatformStaffServiceTests : IAsyncDisposable
{
    private static readonly Guid Host = Guid.CreateVersion7();
    private readonly List<SendEmailRequest> _sent = [];
    private readonly ServiceProvider _provider;
    private string _actor = "nobody";

    public PlatformStaffServiceTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<ICurrentTenantProvider>(_ => new FixedTenant(Host));
        services.AddScoped<ICurrentActorProvider>(_ => new DelegateActor(() => _actor));
        services.AddScoped(provider => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(databaseName).Options,
            provider.GetRequiredService<ICurrentTenantProvider>(),
            provider.GetRequiredService<ICurrentActorProvider>()));
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>(DependencyInjection.ConfigureIdentityOptions)
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<AccountActivationTokenProvider>(AccountActivationTokenProvider.ProviderName);
        services.AddScoped(_ => Iam());
        services.AddScoped(_ => Email());
        services.AddScoped(provider => new IamAccessActivator(
            provider.GetRequiredService<UserManager<AppUser>>(),
            provider.GetRequiredService<IIamUnitOfWork>(),
            provider.GetRequiredService<IEmailService>(),
            Options.Create(new IamProvisioningSettings { SignInUrl = "https://platform.example.test/iam/sign-in" }),
            Options.Create(new EmailSettings { ClientBaseUrl = "https://platform.example.test" }),
            Options.Create(new PasswordRecoverySettings()),
            NoTenantOrigins()));
        services.AddScoped(provider => new PlatformStaffService(
            provider.GetRequiredService<IamDBContext>(),
            provider.GetRequiredService<UserManager<AppUser>>(),
            provider.GetRequiredService<IIamUnitOfWork>(),
            provider.GetRequiredService<IamAccessActivator>(),
            provider.GetRequiredService<ICurrentActorProvider>(),
            Options.Create(new OrgSettings { DefaultTenantId = Host }),
            TimeProvider.System));
        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task Staff_administrator_can_grant_a_permission_they_hold_and_the_change_is_audited()
    {
        var admin = await SeedAsync("admin@platform.test", PlatformPermissions.ManagePlatformStaff, PlatformPermissions.ViewTenants);
        var target = await SeedAsync("staff@platform.test");
        _actor = admin;

        var result = await Service(scope => scope.UpdateAsync(target, new([PlatformPermissions.ViewTenants], "Joined onboarding"), CancellationToken.None));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal([PlatformPermissions.ViewTenants], result.Data!.Permissions);
        var history = await Service(scope => scope.HistoryAsync(target, CancellationToken.None));
        var change = Assert.Single(history.Data!);
        Assert.Equal(admin, change.ActorId);
        Assert.Equal("Joined onboarding", change.Reason);
        Assert.Empty(change.PreviousPermissions);
        Assert.Equal([PlatformPermissions.ViewTenants], change.CurrentPermissions);
    }

    [Fact]
    public async Task A_permission_the_operator_does_not_hold_cannot_be_granted()
    {
        _actor = await SeedAsync("admin@platform.test", PlatformPermissions.ManagePlatformStaff);
        var target = await SeedAsync("staff@platform.test");

        var result = await Service(scope => scope.UpdateAsync(target, new([PlatformPermissions.ApproveKyc], "Needs KYC"), CancellationToken.None));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
    }

    [Fact]
    public async Task An_operator_cannot_change_their_own_platform_access()
    {
        _actor = await SeedAsync("admin@platform.test", PlatformPermissions.ManagePlatformStaff, PlatformPermissions.ViewTenants);

        var result = await Service(scope => scope.UpdateAsync(_actor, new([PlatformPermissions.ManagePlatformStaff], "Trim my access"), CancellationToken.None));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
    }

    [Fact]
    public async Task The_last_staff_administrator_keeps_staff_management()
    {
        _actor = await SeedAsync("admin@platform.test", PlatformPermissions.ManagePlatformStaff);
        var other = await SeedAsync("other@platform.test", PlatformPermissions.ManagePlatformStaff);
        await DisableMfaAsync(_actor);

        // The only remaining MFA-enrolled staff administrator would be the actor, who is not enrolled.
        var result = await Service(scope => scope.UpdateAsync(other, new([], "Leaving the team"), CancellationToken.None));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Conflict, result.Error?.Type);
    }

    [Fact]
    public async Task Invited_staff_get_a_host_account_their_permissions_and_a_set_password_link()
    {
        _actor = await SeedAsync("admin@platform.test", PlatformPermissions.ManagePlatformStaff, PlatformPermissions.ViewTenants);

        var result = await Service(scope => scope.InviteAsync(
            new("new@platform.test", "New", "Staff", [PlatformPermissions.ViewTenants], "Onboarding hire"), CancellationToken.None));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal([PlatformPermissions.ViewTenants], result.Data!.Permissions);
        await using var scope = _provider.CreateAsyncScope();
        var invited = await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByEmailAsync("new@platform.test");
        Assert.NotNull(invited);
        Assert.Equal(Host, invited.TenantId);
        Assert.True(invited.RequirePasswordChange);
        Assert.Contains("https://platform.example.test/iam/reset-password", Assert.Single(_sent).Body, StringComparison.Ordinal);
    }

    private async Task<T> Service<T>(Func<PlatformStaffService, Task<T>> action)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<PlatformStaffService>());
    }

    private async Task<string> SeedAsync(string email, params string[] permissions)
    {
        await using var scope = _provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = AppUser.Create(Host, null, email, "Test", "User", email, string.Empty, "seed");
        user.IsActive = true;
        user.EmailConfirmed = true;
        user.TwoFactorEnabled = true;
        Assert.True((await users.CreateAsync(user, "Seed-Password1!")).Succeeded);
        if (permissions.Length > 0)
        {
            Assert.True((await users.AddClaimsAsync(user, permissions.Select(key => new Claim("permission", key)))).Succeeded);
        }

        return user.Id;
    }

    private async Task DisableMfaAsync(string userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByIdAsync(userId))!;
        user.TwoFactorEnabled = false;
        await users.UpdateAsync(user);
    }

    private static IControlPlaneUnitOfWork NoTenantOrigins()
    {
        var tenants = Substitute.For<ITenantRepository>();
        tenants.FirstOrDefaultAsync(Arg.Any<Func<IQueryable<Tenant>, IQueryable<string>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        var unitOfWork = Substitute.For<IControlPlaneUnitOfWork>();
        unitOfWork.TenantRepository.Returns(tenants);
        return unitOfWork;
    }

    private static IIamUnitOfWork Iam()
    {
        var iam = Substitute.For<IIamUnitOfWork>();
        iam.ExecuteInTransactionWithRetryAsync(
                Arg.Any<Func<Task<AppResponse<bool>>>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<Func<AppResponse<bool>, bool>?>())
            .Returns(call => call.Arg<Func<Task<AppResponse<bool>>>>()());
        iam.ExecuteInTransactionWithRetryAsync(
                Arg.Any<Func<Task<bool>>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<Func<bool, bool>?>())
            .Returns(call => call.Arg<Func<Task<bool>>>()());
        return iam;
    }

    private IEmailService Email()
    {
        var email = Substitute.For<IEmailService>();
        email.SendEmailAsync(Arg.Any<SendEmailRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var request = call.Arg<SendEmailRequest>();
                _sent.Add(request);
                return AppResponses.Success(new SendEmailResponse("id", DateTimeOffset.UtcNow, request.To ?? string.Empty, request.Subject ?? string.Empty));
            });
        return email;
    }

    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();

    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class DelegateActor(Func<string> actor) : ICurrentActorProvider
    {
        public string ActorId => actor();
    }
}
