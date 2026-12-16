using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations;

internal sealed class WebhookWorkspace(
    IHttpContextAccessor httpContextAccessor,
    IControlPlaneUnitOfWork controlPlane,
    BackgroundExecutionContext workspace,
    IOptions<OrgSettings> options) : IWebhookWorkspace
{
    public async Task<bool> EnterAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        if (httpContextAccessor.HttpContext?.Items[TenantResolutionMiddleware.ResolvedTenantItem] is Guid resolved
            && resolved != workspaceId)
        {
            return false;
        }

        var stampId = options.Value.DeploymentStampId;
        var isServedHere = await controlPlane.TenantRepository.AnyAsync(
            tenant => tenant.Id == workspaceId && tenant.Status == TenantStatus.Active
                && (!stampId.HasValue || tenant.DeploymentStampId == stampId),
            cancellationToken)
            .ConfigureAwait(false);

        if (!isServedHere)
        {
            return false;
        }

        workspace.Initialize(workspaceId, ICurrentActorProvider.SystemActor);
        return true;
    }
}
