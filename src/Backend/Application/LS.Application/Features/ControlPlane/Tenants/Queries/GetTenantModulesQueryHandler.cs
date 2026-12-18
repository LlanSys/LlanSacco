using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Queries;

internal sealed class GetTenantModulesQueryHandler(IControlPlaneUnitOfWork unit, TimeProvider timeProvider)
    : IRequestHandler<GetTenantModulesQuery, AppResponse<IReadOnlyList<TenantModuleResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<TenantModuleResponse>>> Handle(GetTenantModulesQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var assignments = await unit.TenantRepository.FirstOrDefaultAsync(
            query => query.Where(tenant => tenant.Id == request.TenantId).Select(tenant => tenant.Modules.ToArray()),
            cancellationToken).ConfigureAwait(false);

        if (assignments is null)
        {
            return AppResponses.NotFound<IReadOnlyList<TenantModuleResponse>>("Tenant not found.");
        }

        var now = timeProvider.GetUtcNow();
        var definitions = await unit.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
        var flags = await unit.ModuleFeatureFlagRepository.ListAsync(
            query => query.Where(flag => flag.ScopeTenantId == Guid.Empty || flag.ScopeTenantId == request.TenantId),
            cancellationToken).ConfigureAwait(false);
        var available = ModuleAvailability.Resolve(
            definitions, flags, assignments.Where(module => module.IsAvailable(now)).Select(module => module.ModuleKey));

        var modules =
            from module in definitions
            let assignment = assignments.FirstOrDefault(item => item.ModuleKey == module.Key && item.IsActive)
            where assignment is not null || (!module.IsRetired && ModuleImplementations.Contains(module.Key))
            let state = assignment is null ? TenantModuleState.NotEnabled
                : !assignment.IsAvailable(now) ? TenantModuleState.Ended
                : available.Modules.Contains(module.Key) ? TenantModuleState.Working
                : TenantModuleState.Stopped
            orderby module.IsEssential descending, module.Name
            select new TenantModuleResponse(
                module.Key, module.Name, module.Description,
                [.. definitions.Where(other => !other.IsEssential && module.DependencyKeys.Contains(other.Key, StringComparer.Ordinal))
                    .Select(other => other.Name).Order(StringComparer.Ordinal)],
                module.IsEssential, state, assignment?.ExpiresAt, FindProblem(module, state));

        return AppResponses.Success<IReadOnlyList<TenantModuleResponse>>([.. modules]);

        string? FindProblem(ModuleDefinition module, TenantModuleState state)
        {
            if (state == TenantModuleState.Working)
            {
                return null;
            }

            if (module.IsRetired)
            {
                return "Withdrawn from every workspace.";
            }

            if (!module.IsActive)
            {
                return "Switched off for every workspace.";
            }

            if (available.SwitchedOff.Contains(module.Key))
            {
                return "Switched off by its feature flag.";
            }

            if (state != TenantModuleState.Stopped)
            {
                return ModuleAssignmentRules.FindEnableProblem(definitions, assignments, module.Key, now);
            }

            var missing = definitions
                .Where(other => module.DependencyKeys.Contains(other.Key, StringComparer.Ordinal) && !available.Modules.Contains(other.Key))
                .Select(other => other.Name)
                .Order(StringComparer.Ordinal);
            return $"Waiting for {string.Join(", ", missing)}.";
        }
    }
}
