using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.ControlPlane.Auditing.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.ControlPlane.Modules;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.Persistence.Features.ControlPlane;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.ControlPlane.Modules.Repositories;
using LS.Persistence.Features.ControlPlane.Tenants.Repositories;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Permissions.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace LS.Tests.Integration.TestFixtures;

/// <summary>Reads a workspace's module access with the real policy from a migrated database.</summary>
internal static class ModulePolicies
{
    public static async Task<EffectiveModuleAccess> ReadAsync(
        string connection, Guid tenantId, TimeProvider? time = null, string? preview = null)
    {
        var tenant = new FixedTenant(tenantId);
        await using var plane = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(connection).Options);
        await using var iam = new IamPostgreSqlDBContext(
            new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(connection).Options, tenant);
        await using var unit = new ControlPlaneUnitOfWork(
            plane, new TenantRepository(plane), Substitute.For<IDeploymentStampRepository>(), Substitute.For<IImpersonationRecordRepository>(),
            new ModuleDefinitionRepository(plane), new ModuleCatalogueRepository(plane), new ModuleFeatureFlagRepository(plane));
        var iamUnit = Substitute.For<IIamUnitOfWork>();
        iamUnit.PermissionRepository.Returns(new IamPermissionRepository(iam));
        var policy = new EffectiveModulePolicy(unit, tenant, new WorkspacePermissionDirectory(iamUnit), time ?? TimeProvider.System);

        return preview is null ? await policy.GetAsync() : await policy.PreviewAsync(preview);
    }

    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }
}
