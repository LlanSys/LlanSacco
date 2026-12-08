using LS.Domain.Features.Accounting;

namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>The ledger accounts a feature needs, given to each new workspace beside the standard ones. Codes must not repeat.</summary>
public interface IStartingAccounts
{
    IReadOnlyList<StandardAccount> Accounts { get; }
}
