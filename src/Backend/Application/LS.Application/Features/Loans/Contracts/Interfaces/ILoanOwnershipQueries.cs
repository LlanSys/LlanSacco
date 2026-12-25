namespace LS.Application.Features.Loans.Contracts.Interfaces;

/// <summary>Loans-owned checks on a member's loans for other contexts.</summary>
public interface ILoanOwnershipQueries
{
    /// <summary>True when every distinct loan id exists in the tenant and belongs to the member.</summary>
    Task<bool> AllBelongToMemberAsync(Guid tenantId, Guid memberId, IReadOnlyCollection<Guid> loanIds, CancellationToken cancellationToken);

    /// <summary>The loans with these numbers, by number; those that are not found are absent.</summary>
    Task<IReadOnlyDictionary<string, RepayableLoan>> FindByNumbersAsync(
        Guid tenantId, IReadOnlyCollection<string> loanNumbers, CancellationToken cancellationToken);

    /// <summary>True when the member owes money on a loan or has one about to be paid out.</summary>
    Task<bool> HasOpenLoanAsync(Guid tenantId, Guid memberId, CancellationToken cancellationToken);
}
