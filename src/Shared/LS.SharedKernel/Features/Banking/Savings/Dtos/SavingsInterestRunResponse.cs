namespace LS.SharedKernel.Features.Banking.Savings.Dtos;

public sealed record SavingsInterestRunResponse(
    Guid Id,
    string ProductName,
    int Year,
    decimal Rate,
    decimal WithholdingTaxRate,
    string Status,
    int AccountCount,
    decimal TotalInterest,
    decimal TotalTax,
    decimal TotalNet,
    string? ApprovalReference);
