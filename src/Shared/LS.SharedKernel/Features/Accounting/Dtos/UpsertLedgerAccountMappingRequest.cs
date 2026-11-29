namespace LS.SharedKernel.Features.Accounting.Dtos;

public record UpsertLedgerAccountMappingRequest
{
    /// <summary>LOAN_PRODUCT, SAVINGS_PRODUCT, SHARE_PRODUCT or DEFAULT_PAYMENT_CHANNEL.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>The product identity; omit for DEFAULT_PAYMENT_CHANNEL.</summary>
    public Guid? SubjectId { get; init; }

    public Guid ControlGlAccountId { get; init; }
    public Guid? InterestGlAccountId { get; init; }
    public string? Description { get; init; }
}
