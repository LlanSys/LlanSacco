using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Commands;

/// <summary>Sets a module's flag for the platform or for one workspace, or removes a workspace's own setting.</summary>
public sealed record SaveModuleFlagCommand(string ModuleKey, SaveModuleFlagRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class SaveModuleFlagCommandHandler(IControlPlaneUnitOfWork unit, ICurrentActorProvider actor, TimeProvider timeProvider)
    : IRequestHandler<SaveModuleFlagCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(SaveModuleFlagCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var moduleKey = ModuleKeys.Normalize(command.ModuleKey);
        var request = command.Request;
        var key = ModuleKeys.Normalize(request.Key);
        var module = await unit.ModuleDefinitionRepository.FirstOrDefaultAsync(item => item.Key == moduleKey, cancellationToken).ConfigureAwait(false);

        if (module is null || module.IsRetired)
        {
            return AppResponses.NotFound<bool>("Module not found.");
        }

        if (module.IsEssential && key == ModuleAvailability.EnabledFlag)
        {
            return AppResponses.Failure<bool>("Every workspace needs this module, so it must stay on.");
        }

        var existing = await unit.ModuleFeatureFlagRepository.FirstOrDefaultAsync(
            flag => flag.ModuleKey == moduleKey && flag.Key == key && flag.ScopeTenantId == request.TenantId, cancellationToken).ConfigureAwait(false);

        if (request.TenantId == Guid.Empty)
        {
            if (request.UseDefault)
            {
                return AppResponses.Failure<bool>("Only a workspace's own setting can go back to the platform default.");
            }
        }
        else if (!await unit.TenantRepository.AnyAsync(tenant => tenant.Id == request.TenantId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.NotFound<bool>("Tenant not found.");
        }
        else if (!await unit.ModuleFeatureFlagRepository.AnyAsync(
            flag => flag.ModuleKey == moduleKey && flag.Key == key && flag.ScopeTenantId == Guid.Empty, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>("Add the platform default first.");
        }

        if (request.UseDefault)
        {
            if (existing is not null)
            {
                await unit.ModuleFeatureFlagRepository.DeleteAsync(existing.Id, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (existing is null)
        {
            await unit.ModuleFeatureFlagRepository.CreateAsync(new ModuleFeatureFlag
            {
                ScopeTenantId = request.TenantId,
                ModuleKey = moduleKey,
                Key = key,
                Name = request.Name.Trim(),
                IsEnabled = request.IsEnabled,
                CreatedBy = actor.ActorId
            }, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            existing.Name = request.Name.Trim();
            existing.IsEnabled = request.IsEnabled;
            existing.UpdatedAt = timeProvider.GetUtcNow();
            existing.UpdatedBy = actor.ActorId;
            await unit.ModuleFeatureFlagRepository.UpdateAsync(existing, cancellationToken).ConfigureAwait(false);
        }

        await unit.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success("Flag saved.", true);
    }
}
