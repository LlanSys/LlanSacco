using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting;

/// <summary>One account in the <see cref="StandardChartOfAccounts"/>.</summary>
public sealed record StandardAccount(string Code, string Name, AccountType Type, string Description);
