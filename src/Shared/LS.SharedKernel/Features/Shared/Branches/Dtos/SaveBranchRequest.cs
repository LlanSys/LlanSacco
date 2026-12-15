namespace LS.SharedKernel.Features.Shared.Branches.Dtos;

public sealed record SaveBranchRequest
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}
