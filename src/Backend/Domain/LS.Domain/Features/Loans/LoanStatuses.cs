using LS.Domain.Features.Loans.Enums;

namespace LS.Domain.Features.Loans;

public static class LoanStatuses
{
    /// <summary>No money has gone out. Every other loan counts as paid out, so one with an unexpected status is not missed.</summary>
    public static IReadOnlyList<LoanStatus> NotPaidOut { get; } =
    [
        LoanStatus.Draft, LoanStatus.Submitted, LoanStatus.UnderReview, LoanStatus.Approved, LoanStatus.Rejected,
        LoanStatus.DisbursementPending, LoanStatus.Cancelled
    ];

    public static bool CanBeRepaid(LoanStatus status) =>
        status is LoanStatus.Disbursed or LoanStatus.Active or LoanStatus.Arrears or LoanStatus.Defaulted;
}
