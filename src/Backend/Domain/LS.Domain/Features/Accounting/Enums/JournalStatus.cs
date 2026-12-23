namespace LS.Domain.Features.Accounting.Enums;

/// <summary>
/// Where a journal stands. A reversed journal stays <see cref="Posted"/>: its reversal is a second journal, and the two
/// together cancel out. 5 was a status that was never used.
/// </summary>
public enum JournalStatus
{
    Draft = 1,
    PendingApproval = 2,
    Posted = 3,
    Rejected = 4,

    /// <summary>Recalled by its preparer before anyone reviewed it. Final: it never reaches the books.</summary>
    Withdrawn = 6
}
