using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Commands;

/// <summary>Renames or describes a module. Its key and what it needs follow the code, so they never change here.</summary>
public sealed record SaveModuleCommand(Guid Id, SaveModuleRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class SaveModuleCommandHandler(IControlPlaneUnitOfWork unit, ICurrentActorProvider actor, TimeProvider timeProvider)
    : IRequestHandler<SaveModuleCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(SaveModuleCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var module = await unit.ModuleDefinitionRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (module is null)
        {
            return AppResponses.NotFound<bool>("Module not found.");
        }

        if (module.IsRetired)
        {
            return AppResponses.Failure<bool>("A retired module cannot be changed.");
        }

        module.Name = command.Request.Name.Trim();
        module.Description = command.Request.Description.Trim();
        module.UpdatedAt = timeProvider.GetUtcNow();
        module.UpdatedBy = actor.ActorId;
        await unit.ModuleDefinitionRepository.UpdateAsync(module, cancellationToken).ConfigureAwait(false);
        await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success("Module saved.", true);
    }
}
