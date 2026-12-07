namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>The ledger accounts, by code, that a posting subject such as a product should start with.</summary>
public sealed record LedgerAccountLink(string Subject, Guid SubjectId, string ControlAccountCode, string? InterestAccountCode, string Description);
