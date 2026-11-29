namespace LS.Domain.Features.Accounting.Entities;

/// <summary>Lifecycle of an <see cref="AccountingIntegrationError"/> in the ledger dead-letter queue.</summary>
public static class AccountingIntegrationStatuses
{
    /// <summary>Posting was rejected; an operator may retry.</summary>
    public const string Failed = "Failed";

    /// <summary>A retry or reissue was sent; the consumer's outcome decides the next status.</summary>
    public const string Retrying = "Retrying";

    /// <summary>The event later posted (or was confirmed already posted).</summary>
    public const string Resolved = "Resolved";

    /// <summary>Legacy status written before retries were outcome-driven; treated like <see cref="Failed"/>.</summary>
    public const string PendingRetry = "PendingRetry";

    public static bool IsOpen(string status) => status is Failed or Retrying or PendingRetry;

    public static bool CanRetry(string status) => status is Failed or PendingRetry;
}
