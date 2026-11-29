using LS.Domain.Shared.Entities;
using System;

namespace LS.Domain.Features.Accounting.Entities;

public class AccountingIntegrationError : BaseEntity
{
    public required string EventType { get; set; }
    public required string EventPayload { get; set; }
    public required string ErrorMessage { get; set; }
    /// <summary>One of <see cref="AccountingIntegrationStatuses"/>.</summary>
    public required string Status { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>The transport message identity of the delivery that failed.</summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// The business identity of the source event (for example the loan or repayment). A reissued or retried event
    /// carries the same identity, so its outcome resolves or updates this record instead of adding a new one.
    /// </summary>
    public Guid? SourceEventId { get; set; }
    
    public static AccountingIntegrationError Create(
        Guid tenantId,
        string eventType,
        string eventPayload,
        string errorMessage,
        string createdBy)
    {
        return new AccountingIntegrationError
        {
            TenantId = tenantId,
            EventType = eventType,
            EventPayload = eventPayload,
            ErrorMessage = errorMessage,
            Status = AccountingIntegrationStatuses.Failed,
            OccurredAt = DateTimeOffset.UtcNow,
            CreatedBy = createdBy,
            EventId = Guid.Empty // Default or passed in if modified
        };
    }
}
