using LS.Api.Common.Authorization;
using LS.Application.Features.ControlPlane.Modules;

namespace LS.Api.Middleware;

/// <summary>
/// Refuses a signed-in request to a module the workspace cannot use now. Requests without a session, such as payment
/// provider callbacks, pass: they report on work that already happened.
/// </summary>
internal sealed class ModuleAvailabilityMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IEffectiveModulePolicy policy)
    {
        var required = context.GetEndpoint()?.Metadata.GetMetadata<RequireModuleAttribute>();

        if (required is not null && context.User.Identity?.IsAuthenticated == true)
        {
            var access = await policy.GetAsync(context.RequestAborted).ConfigureAwait(false);

            if (!access.Modules.Contains(required.ModuleKey))
            {
                await Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "This feature is not enabled for your workspace.").ExecuteAsync(context).ConfigureAwait(false);
                return;
            }
        }

        await next(context).ConfigureAwait(false);
    }
}
