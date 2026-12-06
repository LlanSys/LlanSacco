namespace LS.Domain.Features.ControlPlane.Tenants.Contracts;

/// <summary>
/// The control plane's answer to "how many staff accounts may this workspace hold?". IAM admission reads it through
/// this contract instead of the control-plane database.
/// </summary>
public interface ITenantAccountLimits
{
    /// <summary>
    /// The workspace's <c>MaxUsers</c>, where 0 means no limit, or null when the workspace does not exist.
    /// </summary>
    Task<int?> GetLimitAsync(Guid tenantId, CancellationToken cancellationToken);
}
