namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

public sealed record DividendSurplusResponse(decimal YearSurplus, decimal LeftToShare, bool IsYearLocked);
