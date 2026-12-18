using System.Security.Claims;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Application.Features.IAM.Permissions.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.IAM.Permissions.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Features.ControlPlane.Modules;
using LS.Infrastructure.Features.ControlPlane.Provisioning;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.Infrastructure.Features.IAM.Provisioning;
using LS.Infrastructure.Features.IAM.RoleTemplates;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.ControlPlane.Extensions;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Extensions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace LS.Tests.Integration.TestFixtures;

/// <summary>
/// The app's own control-plane, identity and module services over a migrated PostgreSQL database, for tests of what
/// workspaces and their roles receive. Every test adds its own workspaces.
/// </summary>
public sealed class WorkspaceHost : PostgreSqlDbFixture
{
    private ServiceProvider? _provider;

    public IServiceProvider Services => _provider ?? throw new InvalidOperationException("The host has not started.");

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:DefaultConnection", GetConnectionString())]).Build();
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(Substitute.For<IPublisher>());
        services.AddHttpContextAccessor();
        services.Configure<OrgSettings>(_ => { });
        services.AddControlPlanePersistence(configuration, environment);
        services.AddIamPersistence(configuration, environment);
        services.AddScoped(_ => Substitute.For<ITenantConnectionResolver>());
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped<ICurrentTenantProvider, ScopeTenant>();
        services.AddScoped<ICurrentActorProvider, ScopeActor>();
        services.AddIdentityCore<AppUser>().AddRoles<AppRole>().AddEntityFrameworkStores<IamDBContext>();
        services.AddScoped<IWorkspacePermissionDirectory, WorkspacePermissionDirectory>();
        services.AddScoped<IEffectiveModulePolicy, EffectiveModulePolicy>();
        services.AddScoped<IamDelegation>();
        services.AddScoped<TenantRoleProvisioner>();
        services.AddScoped<WorkspaceRoleGrants>();
        services.AddScoped<IRoleTemplates, RoleTemplates>();
        services.AddScoped<IWorkspaceAdministratorAccess, WorkspaceAdministratorAccess>();
        _provider = services.BuildServiceProvider(validateScopes: true);

        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.MigrateAsync();
    }

    public override async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    /// <summary>A scope that acts for one workspace, as a request or a background job does.</summary>
    public AsyncServiceScope Scope(Guid workspace)
    {
        var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(workspace, "test");
        return scope;
    }

    /// <summary>Signs in someone who holds these permissions, for the code that runs in <paramref name="scope"/>.</summary>
    public static void SignIn(AsyncServiceScope scope, IEnumerable<string> permissions)
    {
        var identity = new ClaimsIdentity(permissions.Select(key => new Claim("permission", key)), "test");
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
    }

    /// <summary>Adds an active workspace on the platform stamp that has only the essential modules and no roles yet.</summary>
    public async Task<Guid> AddWorkspaceAsync(params string[] modules)
    {
        await using var scope = Services.CreateAsyncScope();
        var plane = scope.ServiceProvider.GetRequiredService<ControlPlaneDBContext>();
        var id = Guid.CreateVersion7();
        var tenant = new Tenant
        {
            Id = id,
            Identifier = $"w-{id:N}",
            DisplayName = "Demo SACCO",
            HostName = $"{id:N}.invalid",
            DeploymentStampId = Tenant.PlatformTenantId,
            Status = TenantStatus.Active,
            CreatedBy = "fixture"
        };

        foreach (var module in (string[])["core", "iam", .. modules])
        {
            tenant.Modules.Add(new TenantModule { TenantId = id, ModuleKey = module, CreatedBy = "fixture" });
        }

        plane.Tenants.Add(tenant);
        await plane.SaveChangesAsync();
        return id;
    }

    private sealed class ScopeTenant(BackgroundExecutionContext context) : ICurrentTenantProvider
    {
        public Guid TenantId => context.TenantId ?? Tenant.PlatformTenantId;
    }

    private sealed class ScopeActor(BackgroundExecutionContext context) : ICurrentActorProvider
    {
        public string ActorId => context.ActorId ?? "operator";
    }
}
