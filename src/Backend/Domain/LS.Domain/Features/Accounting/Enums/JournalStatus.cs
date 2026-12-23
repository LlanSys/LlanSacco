namespace LS.Domain.Features.Accounting.Enums;

public enum JournalStatus
{
    Draft = 1,
    PendingApproval = 2,
    Posted = 3,
    Rejected = 4,
    Reversed = 5,

    /// <summary>Recalled by its preparer before anyone reviewed it. Final: it never reaches the books.</summary>
    Withdrawn = 6
}
