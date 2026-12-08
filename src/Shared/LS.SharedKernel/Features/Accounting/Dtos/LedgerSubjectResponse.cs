namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>Something ledger accounts are chosen for. With no <paramref name="AppliesTo"/>, each item has its own accounts.</summary>
public sealed record LedgerSubjectResponse(
    string Code,
    string Name,
    string? AppliesTo,
    string ControlAccountType,
    string? InterestAccountType,
    IReadOnlyList<LedgerSubjectItemResponse> Items);
