namespace LS.Domain.Features.Shared.Payments.Enums;

public enum PaymentStatus
{
    Initiated,
    Pending,
    Success,
    Failed,
    Refunded,
    Cancelled,

    /// <summary>
    /// The provider was asked but its answer never came, so the customer may still pay. Not final: the provider's report
    /// settles it.
    /// </summary>
    Unconfirmed
}
