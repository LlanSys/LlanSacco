namespace LS.SharedKernel.Features.Loans.Reversals.Dtos;

/// <param name="Title">The kind of transaction as people read it.</param>
/// <param name="GuaranteeShortfall">How much of the guarantees could not be held again.</param>
/// <param name="WhyYouCannotDecide">Why you may not approve or reject it, or null when you may.</param>
public sealed record LoanReversalResponse(
    Guid Id,
    string Kind,
    string Title,
    string? Member,
    decimal Amount,
    string JournalReference,
    DateTimeOffset TransactionAt,
    string RecordedBy,
    string Reason,
    string RequestedBy,
    DateTimeOffset RequestedAt,
    string Status,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? DecisionReason,
    decimal GuaranteeShortfall,
    string? WhyYouCannotDecide,
    bool CanWithdraw);
