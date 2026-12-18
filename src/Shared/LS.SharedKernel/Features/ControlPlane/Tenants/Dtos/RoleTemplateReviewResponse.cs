namespace LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;

/// <summary>
/// A workspace whose administrator has not yet applied the latest role templates to these roles.
/// <paramref name="IsChecked"/> is false when its roles could not be read.
/// </summary>
public sealed record RoleTemplateReviewResponse(Guid TenantId, string DisplayName, IReadOnlyList<string> Roles, bool IsChecked = true);
