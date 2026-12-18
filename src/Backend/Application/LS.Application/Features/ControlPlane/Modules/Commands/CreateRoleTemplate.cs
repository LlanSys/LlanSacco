using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Commands;

/// <summary>Adds a role template. Workspaces with the module receive its role within minutes.</summary>
public sealed record CreateRoleTemplateCommand(string ModuleKey, CreateRoleTemplateRequest Request) : IRequest<AppResponse<CatalogueEntryResponse>>, INoCacheInvalidation;

internal sealed class CreateRoleTemplateCommandHandler(IControlPlaneUnitOfWork unit, ICurrentActorProvider actor)
    : IRequestHandler<CreateRoleTemplateCommand, AppResponse<CatalogueEntryResponse>>
{
    public async Task<AppResponse<CatalogueEntryResponse>> Handle(CreateRoleTemplateCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var moduleKey = ModuleKeys.Normalize(command.ModuleKey);
        var module = await unit.ModuleDefinitionRepository.FirstOrDefaultAsync(item => item.Key == moduleKey, cancellationToken).ConfigureAwait(false);

        if (module is null || module.IsRetired)
        {
            return AppResponses.NotFound<CatalogueEntryResponse>("Module not found.");
        }

        var request = command.Request;
        var title = request.Title.Trim();
        var required = PermissionKeySet.Normalize(request.PermissionKeys);
        var optional = PermissionKeySet.Normalize(request.OptionalPermissionKeys).Except(required, StringComparer.Ordinal).ToArray();
        var catalogue = await unit.ModuleCatalogueRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);

        if (RoleTemplateRules.FindProblem(module, catalogue, null, title, required, optional) is { } problem)
        {
            return AppResponses.Failure<CatalogueEntryResponse>(problem);
        }

        var entry = new ModuleCatalogueEntry
        {
            ModuleKey = module.Key,
            // A key of its own, so it can never clash with a template that a later release adds.
            Key = $"platform.{Guid.CreateVersion7():N}",
            Title = title,
            Description = request.Description.Trim(),
            Kind = ModuleCatalogueKind.RoleTemplate,
            ShowInNavigation = false,
            PermissionKeys = required,
            OptionalPermissionKeys = optional,
            CreatedBy = actor.ActorId
        };
        await unit.ModuleCatalogueRepository.CreateAsync(entry, cancellationToken).ConfigureAwait(false);
        await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success("Role template added.", entry.ToResponse());
    }
}
