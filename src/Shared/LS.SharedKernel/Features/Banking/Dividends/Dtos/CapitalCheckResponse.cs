namespace LS.SharedKernel.Features.Banking.Dividends.Dtos;

public sealed record CapitalCheckResponse(string Name, decimal Actual, decimal Minimum, bool IsPercentage, bool IsMet);
