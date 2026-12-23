namespace LS.SharedKernel.Features.Loans.Reversals.Dtos;

/// <param name="Title">The kind as people read it.</param>
/// <param name="Reference">The receipt number; empty for a disbursement.</param>
/// <param name="Status">Recorded, ReversalPending or Reversed.</param>
/// <param name="WhyNotReversible">Why its reversal cannot be requested, or null when it can.</param>
public sealed record LoanTransactionResponse(
    Guid Id,
    string Kind,
    string Title,
    string? Member,
    string LoanNumber,
    decimal Amount,
    string? Reference,
    DateTimeOffset RecordedAt,
    string? RecordedBy,
    string Status,
    string? WhyNotReversible);
