namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

public sealed record DividendRunResponse(
    Guid Id,
    string ProductName,
    int Year,
    decimal Rate,
    decimal WithholdingTaxRate,
    string Status,
    int MemberCount,
    decimal TotalDividend,
    decimal TotalTax,
    decimal TotalNet,
    string? ApprovalReference);
