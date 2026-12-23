namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <param name="Title">The kind of transaction as people read it.</param>
/// <param name="NeedsTill">Whether an open till must be chosen for the cash.</param>
/// <param name="TellerTillId">The till the cash first went through.</param>
/// <param name="WhyYouCannotDecide">Why you may not approve or reject it, or null when you may.</param>
public sealed record BankingReversalResponse(
    Guid Id,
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
    bool NeedsTill,
    Guid? TellerTillId,
    string? WhyYouCannotDecide,
    bool CanWithdraw);
