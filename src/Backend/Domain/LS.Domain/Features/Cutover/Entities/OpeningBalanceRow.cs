using LS.Domain.Features.Cutover.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Cutover.Entities;

/// <summary>
/// One source row of an opening-balance batch, kept exactly as uploaded plus what the dry run resolved. Member rows
/// name a member number and product code; ledger lines name a GL account code and a debit or credit.
/// </summary>
public class OpeningBalanceRow : BaseEntity, IRetainedFinancialRecord
{
    public Guid BatchId { get; set; }
    public OpeningBalanceBatch Batch { get; set; } = null!;

    public int RowNumber { get; set; }

    /// <summary>The legacy system's identifier for this row; unique within the batch.</summary>
    public required string SourceRowId { get; set; }

    public OpeningBalanceRowKind Kind { get; set; }

    public string? MemberNumber { get; set; }
    public string? ProductCode { get; set; }
    public string? AccountCode { get; set; }

    /// <summary>Savings balance, deposit principal, share book value, or loan outstanding principal.</summary>
    public decimal? Amount { get; set; }

    public decimal? AccruedInterest { get; set; }
    public int? NumberOfShares { get; set; }

    public string? LoanNumber { get; set; }
    public decimal? OriginalPrincipal { get; set; }
    public decimal? InterestRate { get; set; }
    public int? OriginalTermMonths { get; set; }
    public int? RemainingTermMonths { get; set; }
    public DateTimeOffset? DisbursementDate { get; set; }
    public DateTimeOffset? NextDueDate { get; set; }
    public DateTimeOffset? MaturityDate { get; set; }
    public decimal? InterestArrears { get; set; }

    /// <summary>Opening trial balance line amounts; exactly one is positive.</summary>
    public decimal? Debit { get; set; }
    public decimal? Credit { get; set; }

    public Guid? ResolvedMemberId { get; set; }
    public Guid? ResolvedProductId { get; set; }

    /// <summary>The GL account the row lands on: the ledger line's account, or the product's mapped control account.</summary>
    public Guid? ResolvedGlAccountId { get; set; }

    public OpeningBalanceRowStatus Status { get; set; } = OpeningBalanceRowStatus.Pending;

    public string? ExceptionReason { get; set; }
}
