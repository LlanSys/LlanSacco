namespace LS.SharedKernel.Features.Accounting.Dtos;

public record LedgerAccountMappingResponse
{
    public Guid Id { get; init; }
    public required string Subject { get; init; }
    public Guid SubjectId { get; init; }
    public Guid ControlGlAccountId { get; init; }
    public string? ControlAccountCode { get; init; }
    public string? ControlAccountName { get; init; }
    public Guid? InterestGlAccountId { get; init; }
    public string? InterestAccountCode { get; init; }
    public string? InterestAccountName { get; init; }
    public string? Description { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public string? UpdatedBy { get; init; }
}
