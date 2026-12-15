namespace LS.SharedKernel.Features.Shared.Branches.Dtos;

public sealed record StaffBranchAssignmentChangeResponse(
    Guid BranchId,
    string BranchCode,
    string BranchName,
    string Kind,
    string ChangedBy,
    DateTimeOffset ChangedAt);
