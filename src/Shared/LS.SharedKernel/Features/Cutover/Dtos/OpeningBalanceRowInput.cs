namespace LS.SharedKernel.Features.Cutover.Dtos;

/// <summary>
/// One row of an opening-balance upload. <see cref="Kind"/> is Savings, Deposit, Shares, Loan or LedgerLine; only the
/// fields that kind uses are read.
/// </summary>
public record OpeningBalanceRowInput
{
    public string SourceRowId { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string? MemberNumber { get; init; }
    public string? ProductCode { get; init; }
    public string? AccountCode { get; init; }
    public decimal? Amount { get; init; }
    public decimal? AccruedInterest { get; init; }
    public int? NumberOfShares { get; init; }
    public string? LoanNumber { get; init; }
    public decimal? OriginalPrincipal { get; init; }
    public decimal? InterestRate { get; init; }
    public int? OriginalTermMonths { get; init; }
    public int? RemainingTermMonths { get; init; }
    public DateTimeOffset? DisbursementDate { get; init; }
    public DateTimeOffset? NextDueDate { get; init; }
    public DateTimeOffset? MaturityDate { get; init; }
    public decimal? InterestArrears { get; init; }
    public decimal? Debit { get; init; }
    public decimal? Credit { get; init; }
}
