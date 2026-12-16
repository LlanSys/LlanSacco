using LS.Domain.Features.ControlPlane.Auditing.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Persistence.Features.ControlPlane.DataContext;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Persistence.Features.ControlPlane;

public class ControlPlaneUnitOfWork(
    ControlPlaneDBContext context,
    ITenantRepository tenants,
    IDeploymentStampRepository deploymentStamps,
    IImpersonationRecordRepository impersonationRecords,
    IModuleDefinitionRepository moduleDefinitions,
    IModuleCatalogueRepository moduleCatalogue,
    IModuleFeatureFlagRepository moduleFeatureFlags) : IControlPlaneUnitOfWork
{
    private readonly ControlPlaneDBContext _context = context ?? throw new ArgumentNullException(nameof(context));

    public ITenantRepository TenantRepository { get; } = tenants ?? throw new ArgumentNullException(nameof(tenants));
    public IDeploymentStampRepository DeploymentStampRepository { get; } = deploymentStamps ?? throw new ArgumentNullException(nameof(deploymentStamps));
    public IImpersonationRecordRepository ImpersonationRecordRepository { get; } = impersonationRecords ?? throw new ArgumentNullException(nameof(impersonationRecords));
    public IModuleDefinitionRepository ModuleDefinitionRepository { get; } = moduleDefinitions ?? throw new ArgumentNullException(nameof(moduleDefinitions));
    public IModuleCatalogueRepository ModuleCatalogueRepository { get; } = moduleCatalogue ?? throw new ArgumentNullException(nameof(moduleCatalogue));
    public IModuleFeatureFlagRepository ModuleFeatureFlagRepository { get; } = moduleFeatureFlags ?? throw new ArgumentNullException(nameof(moduleFeatureFlags));

    public async Task<int> CompleteAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
