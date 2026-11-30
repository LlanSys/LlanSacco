namespace LS.SharedKernel.Features.Cutover.Dtos;

/// <summary>
/// One control account in the dry-run comparison: the member subledger total for products mapped to it against the
/// opening trial balance for that account, both on the account's normal side.
/// </summary>
public record OpeningBalanceControlLine(
    string AccountCode,
    string AccountName,
    string AccountType,
    decimal SubledgerTotal,
    decimal LedgerBalance,
    decimal Difference);
