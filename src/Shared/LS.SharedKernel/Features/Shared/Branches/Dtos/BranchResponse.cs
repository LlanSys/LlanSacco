namespace LS.SharedKernel.Features.Shared.Branches.Dtos;

public sealed record BranchResponse(Guid Id, string Code, string Name, bool IsHeadOffice, bool IsActive);
