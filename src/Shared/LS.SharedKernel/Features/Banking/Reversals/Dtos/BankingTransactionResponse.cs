namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <param name="Title">The kind as people read it.</param>
/// <param name="Account">The product, till or vault it belongs to.</param>
/// <param name="Status">Recorded, ReversalPending or Reversed.</param>
/// <param name="WhyNotReversible">Why its reversal cannot be requested, or null when it can.</param>
public sealed record BankingTransactionResponse(
    Guid Id,
    string Kind,
    string Title,
    string? Member,
    string? Account,
    decimal Amount,
    string? Reference,
    DateTimeOffset RecordedAt,
    string RecordedBy,
    string Status,
    string? WhyNotReversible);
