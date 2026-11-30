using LS.Domain.Features.Cutover.Enums;

namespace LS.Application.Features.Cutover.OpeningBalances.Services;

/// <summary>
/// What the dry run needs from other contexts, resolved through their own queries: members by number, products by
/// kind and code, GL accounts by code, and Accounting's product control accounts.
/// </summary>
internal sealed record OpeningBalanceLookups(
    IReadOnlyDictionary<string, OpeningBalanceMember> MembersByNumber,
    IReadOnlyDictionary<(OpeningBalanceRowKind Kind, string Code), Guid> ProductsByCode, // codes upper-cased
    IReadOnlyDictionary<string, OpeningBalanceGlAccount> GlAccountsByCode,
    IReadOnlyDictionary<(string Subject, Guid ProductId), Guid> ControlAccountsByProduct);

internal sealed record OpeningBalanceMember(Guid Id, string Status);

internal sealed record OpeningBalanceGlAccount(Guid Id, string Code, string Name, string Type, bool IsActive)
{
    /// <summary>Assets and expenses carry debit balances; liabilities, equity and revenue carry credit balances.</summary>
    public bool IsDebitNormal => Type is "Asset" or "Expense";
}
