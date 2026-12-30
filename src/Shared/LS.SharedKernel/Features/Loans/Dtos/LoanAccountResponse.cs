namespace LS.SharedKernel.Features.Loans.Dtos;

/// <summary>What a paid-out loan owes today, its instalments and its payments.</summary>
/// <param name="Interest">Interest charged and not paid.</param>
/// <param name="InterestBroughtForward">The part of it from before the loan was kept here.</param>
/// <param name="DueNow">Everything due by today and not paid.</param>
/// <param name="SettlementAmount">What closes the loan today, and so the most that can be paid.</param>
/// <param name="CanRepay">Whether a repayment can be recorded.</param>
public sealed record LoanAccountResponse(
    Guid Id,
    string LoanNumber,
    string Member,
    string Product,
    string Status,
    decimal PrincipalAmount,
    decimal InterestRate,
    string InterestMethod,
    int TermInMonths,
    DateTimeOffset? PaidOutAt,
    decimal Principal,
    decimal Interest,
    decimal InterestBroughtForward,
    decimal PendingRecovery,
    decimal DueNow,
    decimal SettlementAmount,
    bool CanRepay,
    IReadOnlyList<LoanInstalmentResponse> Instalments,
    IReadOnlyList<LoanPaymentResponse> Payments);
