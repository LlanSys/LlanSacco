namespace LS.SharedKernel.Features.Shared.Branches.Dtos;

public sealed record AssignStaffBranchRequest
{
    public Guid BranchId { get; init; }
    public bool IsPrimary { get; init; }
}
