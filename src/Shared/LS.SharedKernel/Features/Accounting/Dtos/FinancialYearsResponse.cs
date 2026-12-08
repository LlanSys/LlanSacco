namespace LS.SharedKernel.Features.Accounting.Dtos;

public sealed record FinancialYearsResponse(
    DateOnly? LockedThrough,
    int? NewestLockedYear,
    List<OpenFinancialYearResponse> OpenYears,
    List<FinancialYearChangeResponse> History);
