namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>One ledger account and what the records behind it add up to. Positive is the account's normal side.</summary>
public sealed record BalanceCheckRowResponse(
    string AccountCode,
    string AccountName,
    decimal RecordsBalance,
    decimal LedgerBalance,
    List<BalanceCheckPartResponse> Parts)
{
    public decimal Difference => LedgerBalance - RecordsBalance;
}
