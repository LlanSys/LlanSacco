namespace LS.SharedKernel.Features.Accounting.Dtos;

public record UpsertLedgerAccountMappingRequest
{
    /// <summary>LOAN_PRODUCT, SAVINGS_PRODUCT, DEPOSIT_PRODUCT, SHARE_PRODUCT, DEFAULT_PAYMENT_CHANNEL, FEE_INCOME, INTEREST_PAYABLE or WITHHOLDING_TAX_PAYABLE.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>The product identity; omit for the subjects that are not products.</summary>
    public Guid? SubjectId { get; init; }

    public Guid ControlGlAccountId { get; init; }
    public Guid? InterestGlAccountId { get; init; }
    public string? Description { get; init; }
}
