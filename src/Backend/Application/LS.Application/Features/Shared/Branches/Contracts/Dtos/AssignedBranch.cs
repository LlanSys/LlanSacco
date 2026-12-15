namespace LS.Application.Features.Shared.Branches.Contracts.Dtos;

public sealed record AssignedBranch(Guid BranchId, string Code, string Name, bool IsHeadOffice, bool IsActive, bool IsPrimary);
