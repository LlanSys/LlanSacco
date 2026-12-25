namespace LS.Application.Features.Loans.Contracts;

/// <param name="Owed">The most a repayment can be now.</param>
/// <param name="CanRepay">False for a loan that is not paid out, or is already repaid.</param>
public sealed record RepayableLoan(Guid Id, string Number, Guid MemberId, decimal Owed, bool CanRepay);
