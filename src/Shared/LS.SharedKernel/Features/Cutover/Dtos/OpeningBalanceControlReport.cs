namespace LS.SharedKernel.Features.Cutover.Dtos;

/// <summary>The dry-run evidence stored with a batch: trial-balance totals and the control comparison.</summary>
public record OpeningBalanceControlReport(
    decimal LedgerDebits,
    decimal LedgerCredits,
    IReadOnlyList<OpeningBalanceControlLine> Controls,
    IReadOnlyDictionary<string, decimal> TotalsByKind);
