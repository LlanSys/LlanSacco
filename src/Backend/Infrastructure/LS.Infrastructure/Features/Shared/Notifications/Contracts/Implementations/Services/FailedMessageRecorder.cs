using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.FailedMessages.Entities;

namespace LS.Infrastructure.Features.Shared.Notifications.Contracts.Implementations.Services;

internal sealed class FailedMessageRecorder(ISharedUnitOfWork unitOfWork) : IFailedMessageRecorder
{
    public async Task RecordAsync(FailedMessage failedMessage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(failedMessage);

        await unitOfWork.FailedMessageRepository.CreateAsync(failedMessage, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
    }
}
