namespace LS.SharedKernel.Features.Accounting.Dtos;

public sealed record FinancialYearChangeResponse(int Year, bool IsReopening, string? Reason, DateTimeOffset ChangedAt);
