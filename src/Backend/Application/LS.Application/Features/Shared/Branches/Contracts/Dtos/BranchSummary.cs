namespace LS.Application.Features.Shared.Branches.Contracts.Dtos;

public sealed record BranchSummary(Guid Id, string Code, string Name, bool IsHeadOffice, bool IsActive);
