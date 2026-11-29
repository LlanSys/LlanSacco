using System;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.ControlPlane.Tenants.Contracts;

public interface IStampProvisioner
{
    /// <summary>
    /// Dispatches the isolated-stamp provisioning workflow for one attempt. The workflow reports the result to
    /// the control plane with the same <paramref name="operationId"/>.
    /// </summary>
    Task ProvisionIsolatedStampAsync(
        Guid tenantId,
        Guid operationId,
        Guid stampId,
        string resourceGroup,
        CancellationToken cancellationToken = default);
}
