using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

/// <summary>
/// Soft-deletes one of the signed-in user's own passkeys, so it can no longer sign in. Another user's passkey is
/// reported as not found, without revealing that it exists.
/// </summary>
internal sealed class RemovePasskey(
    IUserContextService userContext,
    IIamUnitOfWork unitOfWork,
    ILogger<RemovePasskey> logger) : IRequestHandler<RemovePasskeyCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(RemovePasskeyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var userId = userContext.GetCurrentContext().AppUserId;

        if (string.IsNullOrEmpty(userId))
        {
            return AppResponses.Failure<bool>(AppError.Unauthorized("Please sign in to remove a passkey."));
        }

        var credential = await unitOfWork.Fido2CredentialRepository
            .FirstOrDefaultAsync(item => item.Id == request.PasskeyId && item.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (credential is null)
        {
            return AppResponses.NotFound<bool>("Passkey not found.");
        }

        credential.MarkAsDeleted(userId);
        await unitOfWork.Fido2CredentialRepository.UpdateAsync(credential, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        SecurityLogDefinitions.LogSecurityEvent(logger, "PasskeyRemoved", userId, $"Passkey {credential.Id} removed by its owner");

        return AppResponses.Success("Passkey removed.", true);
    }
}
