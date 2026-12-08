namespace LS.SharedKernel.Features.Banking.Savings.Dtos;

public sealed record SavingsInterestAllocationResponse(
    string MemberName,
    decimal AverageBalance,
    decimal Interest,
    decimal WithholdingTax,
    decimal Net,
    bool IsPaid);
