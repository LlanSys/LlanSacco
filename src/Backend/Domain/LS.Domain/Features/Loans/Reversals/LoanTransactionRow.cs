using LS.Domain.Features.Loans.Reversals.Enums;

namespace LS.Domain.Features.Loans.Reversals;

/// <summary>One disbursement, repayment or guarantor recovery.</summary>
public sealed class LoanTransactionRow
{
    /// <summary>The repayment, or the loan for a disbursement that stands, or the reversal for one that was reversed.</summary>
    public Guid Id { get; init; }

    public LoanTransactionKind Kind { get; init; }
    public Guid MemberId { get; init; }
    public required string LoanNumber { get; init; }

    /// <summary>The receipt number; empty for a disbursement.</summary>
    public string? Reference { get; init; }

    public decimal Amount { get; init; }
    public DateTimeOffset RecordedAt { get; init; }

    /// <summary>Empty for disbursements recorded before Loans kept who made them.</summary>
    public string? PostedBy { get; init; }

    public DateTimeOffset? ReversedAt { get; init; }
}
