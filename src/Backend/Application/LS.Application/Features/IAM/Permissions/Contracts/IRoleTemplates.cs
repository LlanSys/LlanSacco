using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;

namespace LS.Application.Features.IAM.Permissions.Contracts;

/// <summary>The role templates of the current workspace's modules.</summary>
public interface IRoleTemplates
{
    /// <summary>The templates the workspace can apply now, and which of its roles use them.</summary>
    Task<IReadOnlyList<RoleTemplateResponse>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Creates a role from a template, or adds the template's permissions to a role made from it. Never removes one.
    /// </summary>
    Task<AppResponse<AdminRoleListResponse>> ApplyAsync(ApplyRoleTemplateRequest request, CancellationToken cancellationToken);
}
