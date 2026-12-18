using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using LS.SharedKernel.Features.IAM.Users;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Commands;

/// <summary>Changes a page, permission or role template for every workspace.</summary>
public sealed record SaveCatalogueEntryCommand(string ModuleKey, Guid Id, SaveCatalogueEntryRequest Request) : IRequest<AppResponse<CatalogueEntryResponse>>, INoCacheInvalidation;

internal sealed class SaveCatalogueEntryCommandHandler(IControlPlaneUnitOfWork unit, ICurrentActorProvider actor, TimeProvider timeProvider)
    : IRequestHandler<SaveCatalogueEntryCommand, AppResponse<CatalogueEntryResponse>>
{
    public async Task<AppResponse<CatalogueEntryResponse>> Handle(SaveCatalogueEntryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var moduleKey = ModuleKeys.Normalize(command.ModuleKey);
        var module = await unit.ModuleDefinitionRepository.FirstOrDefaultAsync(item => item.Key == moduleKey, cancellationToken).ConfigureAwait(false);
        var entry = await unit.ModuleCatalogueRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (module is null || module.IsRetired || entry is null || entry.ModuleKey != module.Key)
        {
            return AppResponses.NotFound<CatalogueEntryResponse>("Catalogue entry not found.");
        }

        var request = command.Request;

        if (entry.Version != request.ExpectedVersion)
        {
            return AppResponses.Conflict<CatalogueEntryResponse>("Someone else changed this entry. Reload the page and try again.");
        }

        var flag = ModuleKeys.NormalizeOptional(request.FeatureFlag);

        if (await FindProblemAsync(module, entry, request, flag, cancellationToken).ConfigureAwait(false) is { } problem)
        {
            return AppResponses.Failure<CatalogueEntryResponse>(problem);
        }

        entry.Title = request.Title.Trim();
        entry.Description = request.Description.Trim();
        entry.FeatureFlag = flag;
        entry.IsActive = request.IsActive;

        if (entry.Kind == ModuleCatalogueKind.Page)
        {
            entry.Icon = request.Icon.Trim();
            entry.Placement = request.Placement.Trim();
            entry.DisplayOrder = request.DisplayOrder;
            entry.ShowInNavigation = request.ShowInNavigation;
        }
        else if (entry.Kind == ModuleCatalogueKind.RoleTemplate)
        {
            (entry.PermissionKeys, entry.OptionalPermissionKeys) = Permissions(request);
        }

        entry.Version++;
        entry.UpdatedAt = timeProvider.GetUtcNow();
        entry.UpdatedBy = actor.ActorId;
        await unit.ModuleCatalogueRepository.UpdateAsync(entry, cancellationToken).ConfigureAwait(false);
        await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success("Catalogue entry saved.", entry.ToResponse());
    }

    private async Task<string?> FindProblemAsync(
        ModuleDefinition module, ModuleCatalogueEntry entry, SaveCatalogueEntryRequest request, string? flag, CancellationToken cancellationToken)
    {
        if (entry.Key == RoleAccessRules.TenantAdministratorTemplateKey)
        {
            return "The Tenant Administrator role always has every permission of the workspace, so its template cannot change.";
        }

        // Without these pages and permissions a workspace's administrators could lock themselves out.
        if (module.IsEssential && entry.Kind != ModuleCatalogueKind.RoleTemplate && (!request.IsActive || flag is not null))
        {
            return "Every workspace needs this, so it must stay on.";
        }

        if (flag is not null && !await unit.ModuleFeatureFlagRepository.AnyAsync(
            item => item.ModuleKey == module.Key && item.Key == flag && item.ScopeTenantId == Guid.Empty, cancellationToken).ConfigureAwait(false))
        {
            return "Add the flag to this module first.";
        }

        if (entry.Kind == ModuleCatalogueKind.Page && request.Placement.Trim() != entry.Placement
            && !(IsMenu(entry.Placement) && IsMenu(request.Placement.Trim())))
        {
            return "A page can move between the sidebar and the Admin Center only. One on its module's own page stays there.";
        }

        if (entry.Kind != ModuleCatalogueKind.RoleTemplate)
        {
            return null;
        }

        var (required, optional) = Permissions(request);
        var catalogue = await unit.ModuleCatalogueRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
        return RoleTemplateRules.FindProblem(module, catalogue, entry.Id, request.Title.Trim(), required, optional);
    }

    private static bool IsMenu(string placement) => placement is "Sidebar" or "AdminCenter";

    private static (string[] Required, string[] Optional) Permissions(SaveCatalogueEntryRequest request)
    {
        var required = PermissionKeySet.Normalize(request.PermissionKeys);
        return (required, [.. PermissionKeySet.Normalize(request.OptionalPermissionKeys).Except(required, StringComparer.Ordinal)]);
    }
}
