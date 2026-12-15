namespace LS.SharedKernel.Features.Shared.Branches.Dtos;

public sealed record StaffBranchAssignmentResponse(
    Guid BranchId,
    string BranchCode,
    string BranchName,
    bool IsBranchActive,
    bool IsPrimary,
    DateTimeOffset AssignedAt);
