namespace LS.Domain.Features.Cutover.Enums;

/// <summary>What an opening-balance row carries over from the legacy book.</summary>
public enum OpeningBalanceRowKind
{
    /// <summary>A member's savings balance (Banking savings product).</summary>
    Savings,

    /// <summary>A member's fixed or recurring deposit (Banking deposit product).</summary>
    Deposit,

    /// <summary>A member's share holding at book value (Banking share product).</summary>
    Shares,

    /// <summary>A member's outstanding loan (Loans product).</summary>
    Loan,

    /// <summary>One line of the approved opening trial balance (Accounting).</summary>
    LedgerLine
}
