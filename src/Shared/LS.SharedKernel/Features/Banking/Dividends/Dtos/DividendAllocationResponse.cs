namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

public sealed record DividendAllocationResponse(
    string MemberName,
    decimal AverageShares,
    decimal Dividend,
    decimal WithholdingTax,
    decimal Net,
    bool IsPaid);
