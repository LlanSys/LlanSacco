namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>A finished year that is not locked yet. <paramref name="Blockers"/> must be resolved before it can be.</summary>
public sealed record OpenFinancialYearResponse(int Year, DateOnly EndsOn, List<string> Blockers, List<string> Warnings);
