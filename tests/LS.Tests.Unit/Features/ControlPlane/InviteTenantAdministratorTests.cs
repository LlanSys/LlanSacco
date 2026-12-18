using System.Linq.Expressions;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;
using LS.Infrastructure.Features.IAM.Provisioning;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Notifications.Dtos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LS.Tests.Unit.Features.ControlPlane;

/// <summary>
/// A platform operator's invitation creates the administrator inside the target tenant, with that tenant's own
/// Tenant Administrator role, and emails a one-time link on the tenant's own UI address.
/// </summary>
public sealed class InviteTenantAdministratorTests : IAsyncDisposable
{
    private static readonly Guid HostTenant = Guid.CreateVersion7();

    private readonly Tenant _tenant = new()
    {
        Identifier = "sacco2",
        DisplayName = "Second SACCO",
        HostName = "sacco2.example.test",
        CreatedBy = "platform",
        Status = TenantStatus.Active,
        DedicatedFrontendOrigin = "https://sacco2.example.test",
    };

    private readonly List<SendEmailRequest> _sent = [];
    private readonly ServiceProvider _provider;

    public InviteTenantAdministratorTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped<ICurrentTenantProvider>(provider =>
            new ScopeTenantProvider(provider.GetRequiredService<BackgroundExecutionContext>(), HostTenant));

        services.AddScoped<ICurrentActorProvider>(_ => new FixedActorProvider("platform-operator"));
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

        services.AddScoped<TenantRoleProvisioner>();
        services.AddScoped(_ => ControlPlane());
        services.AddScoped(_ => Iam());
        services.AddScoped(_ => Email());
        services.AddScoped(provider => new IamAccessActivator(
            provider.GetRequiredService<UserManager<AppUser>>(),
            provider.GetRequiredService<IIamUnitOfWork>(),
            provider.GetRequiredService<IEmailService>(),
            Options.Create(new IamProvisioningSettings { SignInUrl = "https://central.example.test/iam/sign-in" }),
            Options.Create(new EmailSettings { ClientBaseUrl = "https://central.example.test" }),
            Options.Create(new PasswordRecoverySettings()),
            provider.GetRequiredService<IControlPlaneUnitOfWork>()));

        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task Invited_administrator_is_created_in_the_tenant_with_its_own_admin_role_and_a_tenant_link()
    {
        var result = await InviteAsync();

        Assert.True(result.IsSuccess, result.Message);
        await using var scope = TenantScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var admin = await users.FindByEmailAsync("admin@sacco2.example.test");
        Assert.NotNull(admin);
        Assert.Equal(_tenant.Id, admin.TenantId);
        Assert.True(admin.IsActive);
        Assert.True(admin.RequirePasswordChange);
        Assert.True(await users.IsInRoleAsync(admin, "Tenant Administrator"));
        var role = await scope.ServiceProvider.GetRequiredService<IamDBContext>().Roles.SingleAsync(item => item.Name == "Tenant Administrator");
        Assert.Equal(_tenant.Id, role.TenantId);

        var email = Assert.Single(_sent);
        Assert.Contains("https://sacco2.example.test/iam/reset-password", email.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("central.example.test", email.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_active_administrator_cannot_be_invited_again()
    {
        Assert.True((await InviteAsync()).IsSuccess);

        var again = await InviteAsync();

        Assert.False(again.IsSuccess);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task A_deactivated_administrator_is_not_quietly_reactivated_by_a_new_invitation()
    {
        Assert.True((await InviteAsync()).IsSuccess);

        await using (var scope = TenantScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var admin = (await users.FindByEmailAsync("admin@sacco2.example.test"))!;
            admin.RevokeAccess("test", "Left the SACCO");
            Assert.True((await users.UpdateAsync(admin)).Succeeded);
        }

        var again = await InviteAsync();

        Assert.False(again.IsSuccess);
        Assert.Contains("deactivated", again.Error?.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(_sent);

        await using var check = TenantScope();
        var stored = await check.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByEmailAsync("admin@sacco2.example.test");
        Assert.False(stored!.IsActive);
    }

    [Fact]
    public async Task A_tenant_without_its_own_ui_address_cannot_invite()
    {
        _tenant.DedicatedFrontendOrigin = null;

        var result = await InviteAsync();

        Assert.False(result.IsSuccess);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task An_inactive_tenant_cannot_invite()
    {
        _tenant.Status = TenantStatus.Suspended;

        var result = await InviteAsync();

        Assert.False(result.IsSuccess);
        Assert.Empty(_sent);
    }

    private async Task<AppResponse<bool>> InviteAsync()
    {
        await using var scope = _provider.CreateAsyncScope();
        var handler = new InviteTenantAdministratorCommandHandler(
            scope.ServiceProvider.GetRequiredService<IControlPlaneUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<TenantRoleProvisioner>(),
            Substitute.For<IWorkspaceAdministratorAccess>(),
            _provider.GetRequiredService<IServiceScopeFactory>(),
            scope.ServiceProvider.GetRequiredService<ICurrentActorProvider>());

        return await handler.Handle(
            new InviteTenantAdministratorCommand(_tenant.Id, "admin@sacco2.example.test", "Ada", "Admin"), CancellationToken.None);
    }

    private AsyncServiceScope TenantScope()
    {
        var scope = _provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(_tenant.Id, "test");
        return scope;
    }

    private IControlPlaneUnitOfWork ControlPlane()
    {
        var tenants = Substitute.For<ITenantRepository>();
        tenants.FindByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<Tenant?>(call.Arg<Guid>() == _tenant.Id ? _tenant : null));

        tenants.FirstOrDefaultAsync(Arg.Any<Func<IQueryable<Tenant>, IQueryable<string>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<Func<IQueryable<Tenant>, IQueryable<string>>>()(new[] { _tenant }.AsQueryable()).FirstOrDefault()));

        var unitOfWork = Substitute.For<IControlPlaneUnitOfWork>();
        unitOfWork.TenantRepository.Returns(tenants);
        return unitOfWork;
    }

    private static IIamUnitOfWork Iam()
    {
        // The InMemory provider has no transactions; run each transactional callback once.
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

    private sealed class ScopeTenantProvider(BackgroundExecutionContext context, Guid fallback) : ICurrentTenantProvider
    {
        public Guid TenantId => context.TenantId ?? fallback;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
