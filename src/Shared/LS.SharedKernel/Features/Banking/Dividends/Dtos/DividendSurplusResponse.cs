namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

/// <param name="LeftToShare">After the reserve transfer, whether or not it has been recorded yet.</param>
/// <param name="ReserveRequired">What the year must move to the statutory reserve.</param>
/// <param name="ReserveRecorded">What staff have moved so far.</param>
/// <param name="IsReserveSetAside">The whole transfer has reached the ledger.</param>
public sealed record DividendSurplusResponse(
    decimal YearSurplus,
    decimal LeftToShare,
    bool IsYearLocked,
    decimal ReserveRequired,
    decimal ReserveRecorded,
    bool IsReserveSetAside,
    IReadOnlyList<CapitalCheckResponse> Capital);
