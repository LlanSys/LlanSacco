using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Contracts;

namespace LS.Infrastructure.Features.ControlPlane.Tenants.Services;

internal sealed class TenantAccountLimits(IControlPlaneUnitOfWork controlPlane) : ITenantAccountLimits
{
    public async Task<int?> GetLimitAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var tenant = await controlPlane.TenantRepository.FindByIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
        return tenant?.MaxUsers;
    }
}
