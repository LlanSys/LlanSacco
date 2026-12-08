using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting;

/// <summary>
/// An account a workspace starts with. One that <paramref name="IsAddedLater"/> also goes to workspaces that already have
/// accounts but not this one.
/// </summary>
public sealed record StandardAccount(string Code, string Name, AccountType Type, string Description, bool IsAddedLater = false);
