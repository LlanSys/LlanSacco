namespace LS.Domain.Features.Loans.Reversals.Enums;

public enum LoanReversalStatus
{
    Pending,

    /// <summary>Approved, but nothing changes until Banking has changed the guarantors' savings.</summary>
    WaitingForBanking,

    /// <summary>Approved and done.</summary>
    Approved,
    Rejected,
    Withdrawn,

    /// <summary>Approved, but Banking refused it, so nothing changed.</summary>
    Refused
}
