using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.ExternalSignIn.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.IAM.ExternalSignIn.CommandHandlers;

/// <summary>
/// Gate 1: creates a single-use binding link for the current workspace. The ticket is returned once and only its hash
/// is stored, so the link can be forwarded to the customer's directory administrator.
/// </summary>
internal sealed class RequestSignInBinding(
    IIamUnitOfWork unitOfWork,
    ICurrentTenantProvider tenant,
    ICurrentActorProvider actor,
    IOptions<ExternalSignInSettings> settings,
    TimeProvider clock,
    ILogger<RequestSignInBinding> logger) : IRequestHandler<RequestSignInBindingCommand, AppResponse<SignInBindingLinkResponse>>
{
    public async Task<AppResponse<SignInBindingLinkResponse>> Handle(
        RequestSignInBindingCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var origin = settings.Value.PublicApiOrigin?.TrimEnd('/');

        if (string.IsNullOrWhiteSpace(origin) || tenant.TenantId == Guid.Empty)
        {
            return AppResponses.Failure<SignInBindingLinkResponse>(AppError.DependencyUnavailable(
                "Directory links aren't configured on this deployment."));
        }

        var ticket = SingleUseCredential.Create();
        var bindingRequest = new SignInBindingRequest(
            tenant.TenantId,
            request.Provider,
            SingleUseCredential.Hash(ticket),
            actor.ActorId,
            clock.GetUtcNow());

        await unitOfWork.SignInBindingRequestRepository.CreateAsync(bindingRequest, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        SecurityLogDefinitions.LogSecurityEvent(
            logger,
            "SignInBindingRequested",
            actor.ActorId,
            $"{request.Provider} binding link {bindingRequest.Id} created for workspace {tenant.TenantId}");

        var link = $"{origin}/api/v1/iam/auth/sso/bind?workspace={tenant.TenantId:D}&ticket={ticket}";
        return AppResponses.Success(new SignInBindingLinkResponse(bindingRequest.Id, link, bindingRequest.ExpiresAt));
    }
}
