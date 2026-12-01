namespace LS.Application.Features.Loans.Contracts.Interfaces;

/// <summary>Loans-owned check that loans referenced by another context belong to the expected borrower.</summary>
public interface ILoanOwnershipQueries
{
    /// <summary>True when every distinct loan id exists in the tenant and belongs to the member.</summary>
    Task<bool> AllBelongToMemberAsync(Guid tenantId, Guid memberId, IReadOnlyCollection<Guid> loanIds, CancellationToken cancellationToken);
}
