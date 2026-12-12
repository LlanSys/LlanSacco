using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Contracts.Dtos;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Dtos;

namespace LS.Application.Features.Banking.Contracts.Interfaces;

/// <summary>
/// Banking-owned reads of a member's savings and share positions for other contexts (credit, guarantees).
/// Banking keeps the balance rules (locked funds, minimum balances, product eligibility) in one place.
/// </summary>
public interface IMemberFundsQueries
{
    /// <summary>Sum of every savings balance and share value the member holds, used for credit scoring.</summary>
    Task<MemberHoldings> GetHoldingsAsync(Guid memberId, CancellationToken cancellationToken);

    /// <summary>Total balance of active savings accounts whose active product counts toward the loan limit.</summary>
    Task<decimal> GetLoanLimitDepositsAsync(Guid memberId, CancellationToken cancellationToken);

    /// <summary>Every savings account of the member, with its unreserved balance above the product minimum.</summary>
    Task<List<GuarantorSavingsAccountResponse>> ListGuarantorReviewAccountsAsync(Guid memberId, CancellationToken cancellationToken);

    /// <summary>The journal lines lowering the savings an approved guarantor recovery took, one for each savings product.</summary>
    Task<List<JournalPostingLine>> ListGuarantorRecoveryLinesAsync(Guid recoveryId, CancellationToken cancellationToken);

    /// <summary>Active accounts on active products that allow guarantor reservations, with available balance floored at zero.</summary>
    Task<List<GuarantorSavingsAccountResponse>> ListPledgeableAccountsAsync(Guid memberId, CancellationToken cancellationToken);
}
