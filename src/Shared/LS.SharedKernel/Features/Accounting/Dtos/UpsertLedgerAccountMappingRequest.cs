namespace LS.SharedKernel.Features.Accounting.Dtos;

public record UpsertLedgerAccountMappingRequest
{
    /// <summary>LOAN_PRODUCT, SAVINGS_PRODUCT, DEPOSIT_PRODUCT, SHARE_PRODUCT, DEFAULT_PAYMENT_CHANNEL or FEE_INCOME.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>The product identity; omit for DEFAULT_PAYMENT_CHANNEL and FEE_INCOME.</summary>
    public Guid? SubjectId { get; init; }

    public Guid ControlGlAccountId { get; init; }
    public Guid? InterestGlAccountId { get; init; }
    public string? Description { get; init; }
}
