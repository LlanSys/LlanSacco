using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Modules.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Modules.Queries;

internal sealed class GetModulesQueryHandler(IControlPlaneUnitOfWork unit, TimeProvider timeProvider)
    : IRequestHandler<GetModulesQuery, AppResponse<IReadOnlyList<ModuleResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<ModuleResponse>>> Handle(GetModulesQuery request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var modules = await unit.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
        var workspaces = (await unit.TenantRepository.ListAsync(
                query => query.SelectMany(tenant => tenant.Modules)
                    .Where(module => module.IsActive && (module.ExpiresAt == null || module.ExpiresAt > now))
                    .GroupBy(module => module.ModuleKey)
                    .Select(group => new { group.Key, Count = group.Count() }),
                cancellationToken).ConfigureAwait(false))
            .ToDictionary(item => item.Key, item => item.Count, StringComparer.Ordinal);

        return AppResponses.Success<IReadOnlyList<ModuleResponse>>([.. modules
            .OrderBy(module => module.Name, StringComparer.Ordinal)
            .Select(module => new ModuleResponse(
                module.Id, module.Key, module.Name, module.Description, module.IsActive, module.IsRetired, module.IsEssential,
                ModuleImplementations.Contains(module.Key),
                Names(other => module.DependencyKeys.Contains(other.Key, StringComparer.Ordinal)),
                Names(FindDependents(module).Contains),
                workspaces.GetValueOrDefault(module.Key)))]);

        // Modules that need it through another module stop with it as well.
        HashSet<ModuleDefinition> FindDependents(ModuleDefinition module)
        {
            var found = new HashSet<ModuleDefinition>();
            var pending = new Queue<string>([module.Key]);

            while (pending.TryDequeue(out var key))
            {
                foreach (var other in modules.Where(other => !other.IsRetired && other.DependencyKeys.Contains(key, StringComparer.Ordinal)))
                {
                    if (found.Add(other))
                    {
                        pending.Enqueue(other.Key);
                    }
                }
            }

            return found;
        }

        string[] Names(Func<ModuleDefinition, bool> predicate)
            => [.. modules.Where(predicate).Select(module => module.Name).Order(StringComparer.Ordinal)];
    }
}
