using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.ExternalSignIn.CommandHandlers;

/// <summary>Revokes an unused binding link of the current workspace (soft delete).</summary>
internal sealed class RevokeSignInBindingRequest(
    IIamUnitOfWork unitOfWork,
    ICurrentActorProvider actor,
    TimeProvider clock,
    ILogger<RevokeSignInBindingRequest> logger) : IRequestHandler<RevokeSignInBindingRequestCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(RevokeSignInBindingRequestCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var bindingRequest = await unitOfWork.SignInBindingRequestRepository
            .FirstOrDefaultAsync(item => item.Id == request.RequestId && item.ConsumedAt == null, cancellationToken)
            .ConfigureAwait(false);

        if (bindingRequest is null)
        {
            return AppResponses.NotFound<bool>("Binding link not found.");
        }

        bindingRequest.MarkAsDeleted(actor.ActorId, clock.GetUtcNow());
        await unitOfWork.SignInBindingRequestRepository.UpdateAsync(bindingRequest, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        SecurityLogDefinitions.LogSecurityEvent(
            logger,
            "SignInBindingRequestRevoked",
            actor.ActorId,
            $"Binding link {bindingRequest.Id} revoked");

        return AppResponses.Success("Binding link revoked.", true);
    }
}
