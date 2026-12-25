namespace LS.SharedKernel.Features.CheckOff.Dtos;

public sealed record CheckoffStagingLoanAllocationResponse(Guid Id, Guid? LoanId, string? LoanNumber, decimal Amount);
