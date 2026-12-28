using LS.Application.Features.Accounting.Contracts;

namespace LS.Application.Features.Loans.Contracts.Interfaces;

/// <summary>Whether the loan repayments that checkoff made can be reversed.</summary>
public interface ICheckoffRepaymentReversals
{
    /// <summary>The repayments that were made, by receipt number.</summary>
    Task<IReadOnlyDictionary<string, CheckoffPaymentCheck>> CheckAsync(IReadOnlyCollection<string> receiptNumbers, CancellationToken cancellationToken);
}
