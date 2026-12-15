namespace LS.SharedKernel.Features.Shared.Branches.Dtos;

public sealed record StaffBranchesResponse(
    string UserId,
    IReadOnlyList<StaffBranchAssignmentResponse> Assignments,
    IReadOnlyList<StaffBranchAssignmentChangeResponse> History);
