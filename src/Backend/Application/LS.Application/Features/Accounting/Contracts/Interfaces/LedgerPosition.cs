namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <param name="Assets">Everything owned.</param>
/// <param name="Equity">The equity accounts, not counting results, which no closing entry moves there.</param>
/// <param name="EarlierResults">Income less expenses in every year before the current one.</param>
/// <param name="CurrentResult">Income less expenses so far in the current year.</param>
public sealed record LedgerPosition(decimal Assets, decimal Equity, decimal EarlierResults, decimal CurrentResult);
