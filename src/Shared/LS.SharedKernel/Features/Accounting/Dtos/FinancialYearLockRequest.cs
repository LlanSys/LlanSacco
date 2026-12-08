namespace LS.SharedKernel.Features.Accounting.Dtos;

public sealed record FinancialYearLockRequest(int Year, string? Reason);
