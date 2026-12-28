using LS.Application.Features.Accounting.Contracts;

namespace LS.Application.Features.Banking.Contracts.Interfaces;

/// <summary>Whether the savings and shares that checkoff paid for can be taken back.</summary>
public interface ICheckoffDepositReversals
{
    /// <summary>The payments that were made, by payment reference.</summary>
    Task<IReadOnlyDictionary<string, CheckoffPaymentCheck>> CheckAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken);
}
