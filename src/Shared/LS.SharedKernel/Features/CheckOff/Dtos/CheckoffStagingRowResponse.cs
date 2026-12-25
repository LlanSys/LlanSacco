namespace LS.SharedKernel.Features.CheckOff.Dtos;

public sealed record CheckoffStagingRowResponse(
    Guid Id,
    string EmployeePayrollNumber,
    string MemberName,
    decimal Total,
    decimal AmountForSavings,
    decimal AmountForShares,
    decimal AmountForLoans,
    decimal PostedAmount,
    Guid? ResolvedMemberId,
    string Status,
    string? ExceptionReason,
    List<CheckoffStagingLoanAllocationResponse> LoanAllocations);
