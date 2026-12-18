using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.ControlPlane.Modules.Commands;

/// <summary>Switches a module on or off for every workspace, or withdraws it for good.</summary>
public sealed record ChangeModuleLifecycleCommand(Guid Id, ModuleLifecycleAction Action) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed partial class ChangeModuleLifecycleCommandHandler(
    IControlPlaneUnitOfWork unit,
    ICurrentActorProvider actor,
    TimeProvider timeProvider,
    ILogger<ChangeModuleLifecycleCommandHandler> logger)
    : IRequestHandler<ChangeModuleLifecycleCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ChangeModuleLifecycleCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var module = await unit.ModuleDefinitionRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (module is null)
        {
            return AppResponses.NotFound<bool>("Module not found.");
        }

        if (command.Action == ModuleLifecycleAction.Retire)
        {
            var modules = await unit.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
            var dependents = modules
                .Where(other => !other.IsRetired && other.DependencyKeys.Contains(module.Key, StringComparer.Ordinal))
                .Select(other => other.Name)
                .Order(StringComparer.Ordinal)
                .ToArray();

            if (dependents.Length > 0 && !module.IsEssential)
            {
                return AppResponses.Failure<bool>($"These modules need it, so retire them first: {string.Join(", ", dependents)}.");
            }
        }

        if (!module.ChangeAvailability(timeProvider.GetUtcNow(), command.Action == ModuleLifecycleAction.Enable,
            command.Action == ModuleLifecycleAction.Retire, actor.ActorId))
        {
            return AppResponses.Failure<bool>(module.IsEssential
                ? "Every workspace needs this module, so it must stay on."
                : "A retired module cannot be changed.");
        }

        await unit.ModuleDefinitionRepository.UpdateAsync(module, cancellationToken).ConfigureAwait(false);
        await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);
        LogChanged(logger, module.Key, command.Action, actor.ActorId);

        return AppResponses.Success("Module saved.", true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Module {ModuleKey}: {Action} for every workspace, by {ActorId}.")]
    private static partial void LogChanged(ILogger logger, string moduleKey, ModuleLifecycleAction action, string actorId);
}
