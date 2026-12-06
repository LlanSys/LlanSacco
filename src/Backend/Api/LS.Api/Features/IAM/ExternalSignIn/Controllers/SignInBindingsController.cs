using Asp.Versioning;
using LS.Api.Common.Authorization;
using LS.Api.Common.Controllers;
using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.Application.Features.IAM.ExternalSignIn.Queries;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.ExternalSignIn;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LS.Api.Features.IAM.ExternalSignIn.Controllers;

/// <summary>
/// Workspace administration of the Microsoft directories and Google domains bound for sign-in. Changes need an
/// MFA-enrolled account. Ported from StarterTemplate.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/iam/sign-in/bindings")]
[ApiController]
[Authorize]
public sealed class SignInBindingsController(ISender sender, IAuthenticationSchemeProvider schemes) : BaseController
{
    [HttpGet]
    [RequirePermission(SignInPermissions.View)]
    public async Task<IActionResult> GetBindings(CancellationToken cancellationToken) => HandleResponse(await sender.Send(new GetSignInBindingsQuery(), cancellationToken).ConfigureAwait(false));

    [HttpPost("requests")]
    [RequirePermission(SignInPermissions.Manage)]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<IActionResult> RequestBinding(CreateSignInBindingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (Refusal() is { } refused)
        {
            return refused;
        }

        if (!ExternalSignInProviders.IsKnown(request.Provider)
            || await schemes.GetSchemeAsync(request.Provider).ConfigureAwait(false) is null)
        {
            return HandleResponse(AppResponses.Failure<SignInBindingLinkResponse>(
                AppError.BusinessRule("This provider isn't configured on this deployment.")));
        }

        return HandleResponse(await sender.Send(new RequestSignInBindingCommand(request.Provider), cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpDelete("requests/{requestId:guid}")]
    [RequirePermission(SignInPermissions.Manage)]
    public async Task<IActionResult> RevokeRequest(Guid requestId, CancellationToken cancellationToken)
    {
        if (Refusal() is { } refused)
        {
            return refused;
        }

        return HandleResponse(await sender.Send(new RevokeSignInBindingRequestCommand(requestId), cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpDelete("{bindingId:guid}")]
    [RequirePermission(SignInPermissions.Manage)]
    public async Task<IActionResult> RemoveBinding(Guid bindingId, CancellationToken cancellationToken)
    {
        if (Refusal() is { } refused)
        {
            return refused;
        }

        return HandleResponse(await sender.Send(new RemoveSignInBindingCommand(bindingId), cancellationToken)
            .ConfigureAwait(false));
    }

    private IActionResult? Refusal()
    {
        return PlatformAccess.HasMfa(User)
            ? null
            : HandleResponse(AppResponses.Failure<bool>(new AppError(
                ErrorType.Forbidden,
                "SIGN_IN_BINDING_STEP_UP",
                "Set up multi-factor authentication to change sign-in directories.")));
    }
}
