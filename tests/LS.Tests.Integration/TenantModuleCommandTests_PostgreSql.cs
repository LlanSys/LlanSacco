using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.ControlPlane.Auditing.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;
using LS.Persistence.Features.ControlPlane;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.ControlPlane.Modules.Repositories;
using LS.Persistence.Features.ControlPlane.Tenants.Repositories;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>An operator's change to a workspace's modules must reach the database, not only the answer.</summary>
public sealed class TenantModuleCommandTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"tenant_modules_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Adding_removing_and_adding_again_is_saved()
    {
        var workspace = await CreateWorkspaceAsync();

        Assert.True(await AddAsync(workspace, " HR "));
        Assert.Equal((true, null), await StoredAsync(workspace, "hr"));

        Assert.True(await RemoveAsync(workspace, "HR"));
        Assert.Equal((false, null), await StoredAsync(workspace, "hr"));

        Assert.True(await AddAsync(workspace, "hr"));
        Assert.Equal((true, null), await StoredAsync(workspace, "hr"));
        Assert.False(await AddAsync(workspace, "hr"));
    }

    [Fact]
    public async Task Adding_an_expired_module_renews_it()
    {
        var workspace = await CreateWorkspaceAsync();
        Assert.True(await AddAsync(workspace, "hr", DateTimeOffset.UtcNow.AddMinutes(-1)));

        Assert.True(await AddAsync(workspace, "hr"));

        Assert.Equal((true, null), await StoredAsync(workspace, "hr"));
    }

    [Theory]
    [InlineData("core")]
    [InlineData(" IAM ")]
    public async Task A_workspace_cannot_lose_an_essential_module(string module)
    {
        var workspace = await CreateWorkspaceAsync();

        Assert.False(await AddAsync(workspace, module, DateTimeOffset.UtcNow.AddYears(1)));
        Assert.True(await AddAsync(workspace, module));
        Assert.False(await RemoveAsync(workspace, module));

        Assert.Equal((true, null), await StoredAsync(workspace, module.Trim().ToLowerInvariant()));
    }

    private async Task<bool> AddAsync(Guid workspace, string module, DateTimeOffset? expires = null)
    {
        await using var plane = CreateControlPlane();
        await using var unit = CreateUnit(plane);
        var response = await new AddTenantModuleCommandHandler(unit, NullLogger<AddTenantModuleCommandHandler>.Instance, Actor(),
                Substitute.For<IWorkspaceAdministratorAccess>(), TimeProvider.System)
            .Handle(new AddTenantModuleCommand(workspace, new AddTenantModuleRequest { ModuleKey = module, ExpiresAt = expires }), CancellationToken.None);
        return response.IsSuccess;
    }

    private async Task<bool> RemoveAsync(Guid workspace, string module)
    {
        await using var plane = CreateControlPlane();
        await using var unit = CreateUnit(plane);
        var response = await new RemoveTenantModuleCommandHandler(unit, NullLogger<RemoveTenantModuleCommandHandler>.Instance, Actor(), TimeProvider.System)
            .Handle(new RemoveTenantModuleCommand(workspace, new RemoveTenantModuleRequest { ModuleKey = module }), CancellationToken.None);
        return response.IsSuccess;
    }

    private async Task<(bool IsActive, DateTimeOffset? ExpiresAt)> StoredAsync(Guid workspace, string module)
    {
        await using var plane = CreateControlPlane();
        var stored = await plane.TenantModules.AsNoTracking().SingleAsync(item => item.TenantId == workspace && item.ModuleKey == module);
        return (stored.IsActive, stored.ExpiresAt);
    }

    private async Task<Guid> CreateWorkspaceAsync()
    {
        await using var plane = CreateControlPlane();
        await plane.Database.MigrateAsync();
        var tenant = new Tenant
        {
            Identifier = "demo",
            DisplayName = "Demo SACCO",
            HostName = "demo.invalid",
            DeploymentStampId = Tenant.PlatformTenantId,
            Status = TenantStatus.Active,
            CreatedBy = "fixture"
        };
        plane.Tenants.Add(tenant);
        await plane.SaveChangesAsync();
        return tenant.Id;
    }

    private static ICurrentActorProvider Actor()
    {
        var actor = Substitute.For<ICurrentActorProvider>();
        actor.ActorId.Returns("operator");
        return actor;
    }

    private static ControlPlaneUnitOfWork CreateUnit(ControlPlanePostgreSqlDBContext plane)
        => new(
            plane, new TenantRepository(plane), Substitute.For<IDeploymentStampRepository>(), Substitute.For<IImpersonationRecordRepository>(),
            new ModuleDefinitionRepository(plane), new ModuleCatalogueRepository(plane), new ModuleFeatureFlagRepository(plane));

    private ControlPlanePostgreSqlDBContext CreateControlPlane()
        => new(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);
}
