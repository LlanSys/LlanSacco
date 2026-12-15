using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Features.ControlPlane.Tenants;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Middleware;

/// <summary>
/// Resolves the request tenant before anything reads it. A tenant host must map to exactly one Active
/// tenant on this deployment stamp; on a central API host the workspace selector header must name an
/// Active tenant on this stamp. Malformed or conflicting selectors are rejected instead of ignored.
/// </summary>
public class TenantResolutionMiddleware(RequestDelegate next, IOptions<OrgSettings> options)
{
    public const string ResolvedTenantItem = "ResolvedRequestTenant";
    public const string FrontendTenantItem = "ResolvedFrontendTenant";

    public async Task InvokeAsync(HttpContext context, IControlPlaneUnitOfWork controlPlane)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(controlPlane);

        if (context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/ready", StringComparison.OrdinalIgnoreCase))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var settings = options.Value;
        var headers = context.Request.Headers;
        var host = TenantKeys.NormalizeHostName(context.Request.Host.Host);
        var stampId = settings.DeploymentStampId;
        Guid? selectedTenant = null;

        if (headers.TryGetValue(settings.HeaderName, out var values))
        {
            if (values.Count != 1 || !Guid.TryParse(values[0], out var selector) || selector == Guid.Empty)
            {
                await Reject(context, StatusCodes.Status400BadRequest, "The workspace selector is invalid.").ConfigureAwait(false);
                return;
            }

            selectedTenant = selector;
        }

        // A UI served from a tenant's dedicated origin is bound to that tenant; a shared UI must be a configured
        // central origin. Any other origin is refused rather than treated as the default tenant.
        if (headers.TryGetValue(FrontendOrigin.HeaderName, out var frontendValues))
        {
            if (frontendValues.Count != 1 || !FrontendOrigin.TryNormalize(frontendValues[0], out var origin))
            {
                await Reject(context, StatusCodes.Status400BadRequest, "The organization address is invalid.").ConfigureAwait(false);
                return;
            }

            var bound = await controlPlane.TenantRepository.ListAsync(query => query
                .Where(tenant => tenant.DedicatedFrontendOrigin == origin)
                .Take(2), context.RequestAborted).ConfigureAwait(false);

            if (bound.Count > 0)
            {
                if (bound.Count != 1 || bound[0].Status != TenantStatus.Active
                    || (stampId.HasValue && bound[0].DeploymentStampId != stampId))
                {
                    await Reject(context, StatusCodes.Status404NotFound, "This organization address is unavailable.").ConfigureAwait(false);
                    return;
                }

                if (selectedTenant.HasValue && selectedTenant != bound[0].Id)
                {
                    await Reject(context, StatusCodes.Status400BadRequest, "The organization selection conflicts with this address.").ConfigureAwait(false);
                    return;
                }

                selectedTenant = bound[0].Id;
                context.Items[FrontendTenantItem] = selectedTenant.Value;
            }
            else if (!settings.CentralFrontendOrigins.Any(shared => FrontendOrigin.TryNormalize(shared, out var canonical)
                && string.Equals(canonical, origin, StringComparison.Ordinal)))
            {
                await Reject(context, StatusCodes.Status404NotFound, "This organization address is unavailable.").ConfigureAwait(false);
                return;
            }
        }

        if (!settings.CentralApiHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            var tenants = await controlPlane.TenantRepository.ListAsync(query => query
                .Where(item => item.HostName == host && (!stampId.HasValue || item.DeploymentStampId == stampId))
                .Take(2), context.RequestAborted).ConfigureAwait(false);

            if (tenants.Count != 1 || tenants[0].Status != TenantStatus.Active)
            {
                await Reject(context, StatusCodes.Status404NotFound, "This workspace host is unavailable.").ConfigureAwait(false);
                return;
            }

            if (selectedTenant is Guid supplied && supplied != tenants[0].Id)
            {
                await Reject(context, StatusCodes.Status400BadRequest, "The workspace selector conflicts with the request host.").ConfigureAwait(false);
                return;
            }

            selectedTenant = tenants[0].Id;
        }
        else if (selectedTenant is Guid supplied && !await controlPlane.TenantRepository.AnyAsync(
            item => item.Id == supplied && item.Status == TenantStatus.Active && (!stampId.HasValue || item.DeploymentStampId == stampId),
            context.RequestAborted).ConfigureAwait(false))
        {
            await Reject(context, StatusCodes.Status404NotFound, "This workspace is unavailable.").ConfigureAwait(false);
            return;
        }

        if (selectedTenant is Guid tenantId)
        {
            context.Items[ResolvedTenantItem] = tenantId;
            headers[settings.HeaderName] = tenantId.ToString();
        }

        await next(context).ConfigureAwait(false);
    }

    private static Task Reject(HttpContext context, int status, string title)
    {
        return Results.Problem(statusCode: status, title: title).ExecuteAsync(context);
    }
}
