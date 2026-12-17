using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Mappings;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;

namespace LS.Application.Features.IAM.Permissions;

/// <summary>The permissions of a workspace: the built-in ones of every module, and those it added itself.</summary>
internal static class WorkspacePermissions
{
    /// <summary>
    /// Includes permissions of modules that are off, so that a role can still show what it holds. Their
    /// <see cref="PermissionResponse.ModuleKey"/> tells which module that is.
    /// </summary>
    public static async Task<IReadOnlyList<PermissionResponse>> ListAsync(
        IIamUnitOfWork unitOfWork, IEffectiveModulePolicy policy, CancellationToken cancellationToken)
    {
        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        var stored = await unitOfWork.PermissionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);

        return
        [
            .. stored.Select(static permission => permission.ToPermissionResponse())
                .Concat(BuiltIn(access).Select(static entry => entry.ToPermissionResponse()))
                .DistinctBy(static permission => permission.Key, StringComparer.OrdinalIgnoreCase)
        ];
    }

    public static bool IsBuiltIn(EffectiveModuleAccess access, Guid id) => BuiltIn(access).Any(entry => entry.Id == id);

    private static IEnumerable<ModuleCatalogueEntry> BuiltIn(EffectiveModuleAccess access)
        => access.Catalogue.Where(static entry => entry.Kind == ModuleCatalogueKind.Permission);
}
