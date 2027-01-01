using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;

namespace LS.Application.Features.Loans.Reversals;

/// <summary>A loan transaction that may be reversed now.</summary>
internal sealed record LoanReversalPlan(
    LoanTransactionKind Kind,
    LoanApplication Loan,
    string JournalReference,
    decimal Amount,
    DateTimeOffset RecordedAt,
    string PostedBy)
{
    /// <summary>The interest journals reversed with a disbursement.</summary>
    public IReadOnlyList<string> InterestReferences { get; init; } = [];

    /// <summary>What Banking must do to the guarantees first, or null when Loans can finish alone.</summary>
    public string? BankingOperation { get; init; }

    /// <summary>The pledges <see cref="BankingOperation"/> covers.</summary>
    public IReadOnlyList<LoanGuarantor> Pledges { get; init; } = [];
}
