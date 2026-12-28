namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="ReversalStatus">What became of the latest reversal asked for the line, or null when there is none.</param>
/// <param name="ReversalProblem">Why the line, or the rest of it, was not reversed.</param>
public sealed record CheckoffStagingRowResponse(
    Guid Id,
    string EmployeePayrollNumber,
    string MemberName,
    decimal Total,
    decimal AmountForSavings,
    decimal AmountForShares,
    decimal AmountForLoans,
    decimal PostedAmount,
    decimal ReversedAmount,
    Guid? ResolvedMemberId,
    string Status,
    string? ExceptionReason,
    string? ReversalStatus,
    string? ReversalProblem,
    List<CheckoffStagingLoanAllocationResponse> LoanAllocations);
