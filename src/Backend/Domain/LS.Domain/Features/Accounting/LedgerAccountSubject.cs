using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting;

/// <summary>
/// Something postings find ledger accounts for. <paramref name="AppliesTo"/> describes what a subject with a single mapping
/// covers; it is null when each item, such as a product, has its own mapping. <paramref name="InterestType"/> is null when the
/// subject has no interest account. Saved mappings hold the code, so never change it.
/// </summary>
public sealed record LedgerAccountSubject(
    string Code,
    string Name,
    AccountType ControlType,
    string? AppliesTo = null,
    AccountType? InterestType = null)
{
    public bool IsTenantWide => AppliesTo is not null;
}
