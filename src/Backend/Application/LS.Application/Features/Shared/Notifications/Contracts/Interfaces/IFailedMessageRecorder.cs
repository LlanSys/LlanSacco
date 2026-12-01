using LS.Domain.Features.Shared.FailedMessages.Entities;

namespace LS.Application.Features.Shared.Notifications.Contracts.Interfaces;

/// <summary>Shared-owned dead-letter store for messages that exhausted their retries.</summary>
public interface IFailedMessageRecorder
{
    /// <summary>Stores the failure and commits it.</summary>
    Task RecordAsync(FailedMessage failedMessage, CancellationToken cancellationToken);
}
