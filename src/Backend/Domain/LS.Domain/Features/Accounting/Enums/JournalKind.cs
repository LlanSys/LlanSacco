namespace LS.Domain.Features.Accounting.Enums;

/// <summary>Why a journal exists, so reports and controls can treat opening, correction and close entries separately.</summary>
public enum JournalKind
{
    /// <summary>Day-to-day posting from a business event or a manual journal.</summary>
    Operational = 1,

    /// <summary>The opening balances of a cutover batch, dated at its cutoff.</summary>
    Opening = 2,

    /// <summary>A reversal, linked to the journal it cancels by <c>ReversalOfJournalId</c>.</summary>
    Correction = 3,

    /// <summary>A period-close entry (later Phase 2 item).</summary>
    Close = 4
}
