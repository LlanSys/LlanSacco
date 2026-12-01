using LS.SharedKernel.Features.ControlPlane.Tenants;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

namespace LS.UI.Blazor.Features.IAM.Users.Implementations;

/// <summary>
/// The UI address this circuit was opened on and the workspace it belongs to. Set once per circuit by
/// <c>Routes</c> before any page or session work, then sent on every API call. Ported from StarterTemplate.
/// </summary>
public sealed class FrontendTenantContext
{
    public string? Origin { get; private set; }

    public WorkspaceInfoResponse? Workspace { get; private set; }

    public bool IsBound => Workspace?.IsFrontendBound == true;

    public bool Initialize(string baseUri)
    {
        Workspace = null;
        Origin = null;

        if (!Uri.TryCreate(baseUri, UriKind.Absolute, out var uri)
            || !FrontendOrigin.TryNormalize(uri.GetLeftPart(UriPartial.Authority), out var canonical))
        {
            return false;
        }

        Origin = canonical;
        return true;
    }

    public void Apply(WorkspaceInfoResponse workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        Workspace = workspace;
    }
}
