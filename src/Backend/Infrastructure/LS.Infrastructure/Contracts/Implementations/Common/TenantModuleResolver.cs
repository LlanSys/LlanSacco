using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Infrastructure.Contracts.Implementations.Common;

/// <summary>The modules the current workspace can use now: assigned, not expired, and with everything they depend on.</summary>
internal sealed class TenantModuleResolver(
    ICurrentTenantProvider tenantProvider,
    IEffectiveModulePolicy policy) : ITenantModuleResolver
{
    public async Task<IReadOnlyList<string>> GetEnabledModulesAsync(CancellationToken cancellationToken = default)
    {
        if (!HasTenant())
        {
            return [];
        }

        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        return [.. access.Modules];
    }

    private bool HasTenant()
    {
        try
        {
            return tenantProvider.TenantId != Guid.Empty;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
