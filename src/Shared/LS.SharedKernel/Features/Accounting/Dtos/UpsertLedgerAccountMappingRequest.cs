namespace LS.SharedKernel.Features.Accounting.Dtos;

public record UpsertLedgerAccountMappingRequest
{
    /// <summary>A subject code from the ledger subjects list, for example DEFAULT_PAYMENT_CHANNEL.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>The product identity; omit for the subjects that are not products.</summary>
    public Guid? SubjectId { get; init; }

    public Guid ControlGlAccountId { get; init; }
    public Guid? InterestGlAccountId { get; init; }
    public string? Description { get; init; }
}
