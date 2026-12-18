using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Queries;

internal sealed class PreviewTenantModuleQueryHandler(
    IControlPlaneUnitOfWork unit,
    IWorkspaceAdministratorAccess access,
    TimeProvider timeProvider)
    : IRequestHandler<PreviewTenantModuleQuery, AppResponse<ModuleAccessPreviewResponse>>
{
    public async Task<AppResponse<ModuleAccessPreviewResponse>> Handle(PreviewTenantModuleQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var assignments = await unit.TenantRepository.FirstOrDefaultAsync(
            query => query.Where(tenant => tenant.Id == request.TenantId).Select(tenant => tenant.Modules.ToArray()),
            cancellationToken).ConfigureAwait(false);

        if (assignments is null)
        {
            return AppResponses.NotFound<ModuleAccessPreviewResponse>("Tenant not found.");
        }

        // Refuse here what enabling would refuse, before the operator is asked to confirm it.
        var definitions = await unit.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);

        return ModuleAssignmentRules.FindEnableProblem(definitions, assignments, request.ModuleKey, timeProvider.GetUtcNow()) is { } problem
            ? AppResponses.Failure<ModuleAccessPreviewResponse>(problem)
            : AppResponses.Success(await access.PreviewAsync(request.TenantId, request.ModuleKey, cancellationToken).ConfigureAwait(false));
    }
}
