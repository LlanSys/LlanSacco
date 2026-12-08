namespace LS.SharedKernel.Features.Accounting.Dtos;

public sealed record BalanceCheckResponse(DateTimeOffset CheckedAt, int FailedPostings, List<BalanceCheckRowResponse> Rows);
