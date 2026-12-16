using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Features.Shared.Payments.Events;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;
using LS.Domain.Shared.ValueObjects;

namespace LS.Domain.Features.Shared.Payments.Entities;

public class PaymentRecord : BaseEntity, IAuditable, ISoftDeletable, IHasDomainEvents
{
    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
    public void ClearDomainEvents() => _domainEvents.Clear();
    public void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public Money Amount { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string CustomerReference { get; private set; } = null!;
    public string Provider { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? ProviderReference { get; private set; }

    /// <summary>
    /// The provider's own number for the money received (M-Pesa's receipt number, which its STK callback and its C2B
    /// confirmation both carry). No two payments share one, so money reported twice is counted once.
    /// </summary>
    public string? ProviderReceipt { get; private set; }
    public string? StatusMessage { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string? CheckoutUrl { get; private set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public void MarkAsDeleted(string deletedBy)
    {
        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedBy = deletedBy;
    }

    // Required by EF Core
    protected PaymentRecord()
    {
    }

    public PaymentRecord(
        Guid id,
        Money amount,
        string description,
        string customerReference,
        string provider,
        string? idempotencyKey = null,
        PaymentStatus status = PaymentStatus.Initiated)
    {
        Id = id;
        Amount = amount;
        Description = description;
        CustomerReference = customerReference;
        Provider = provider;
        IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        Status = status;
    }

    /// <summary>
    /// Moves the payment to <paramref name="status"/>. Returns false, changing nothing, when the payment already has a final
    /// status, so a repeated or late report neither announces the payment again nor undoes it.
    /// </summary>
    public bool UpdateStatus(PaymentStatus status, string? providerReference = null, string? statusMessage = null)
    {
        if (Status == PaymentStatus.Success || Status == PaymentStatus.Failed || Status == PaymentStatus.Cancelled)
        {
            return false;
        }

        Status = status;

        if (providerReference != null)
        {
            ProviderReference = providerReference;
        }

        if (statusMessage != null)
        {
            StatusMessage = string.IsNullOrWhiteSpace(statusMessage) ? null : statusMessage.Trim();
        }

        if (status == PaymentStatus.Success)
        {
            RaiseDomainEvent(new PaymentCompletedEvent(Id, CustomerReference, Provider, Amount));
        }
        else if (status == PaymentStatus.Failed)
        {
            RaiseDomainEvent(new PaymentFailedEvent(Id, CustomerReference, Provider, Amount, StatusMessage ?? "Asynchronous payment failed."));
        }
        else if (status == PaymentStatus.Cancelled)
        {
            RaiseDomainEvent(new PaymentCancelledEvent(Id, CustomerReference, Provider, Amount, StatusMessage ?? "Asynchronous payment was cancelled."));
        }

        return true;
    }

    /// <summary>
    /// Records the receipt of a completed payment. Returns false, changing nothing, when the payment is not completed or
    /// already has a receipt.
    /// </summary>
    public bool RecordReceipt(string receipt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(receipt);

        if (Status != PaymentStatus.Success || ProviderReceipt is not null)
        {
            return false;
        }

        ProviderReceipt = receipt.Trim();
        return true;
    }

    /// <summary>Gives up the receipt, so the payment it was really for can record it.</summary>
    public void ReleaseReceipt() => ProviderReceipt = null;

    /// <summary>
    /// Completes this payment with money that was already recorded, and announced, on another record. It is not
    /// announced again.
    /// </summary>
    public void CompleteWithRecordedReceipt(string receipt, string? statusMessage)
    {
        if (Status is PaymentStatus.Failed or PaymentStatus.Cancelled || ProviderReceipt is not null)
        {
            throw new InvalidOperationException("Only an open or completed payment without a receipt can take one over.");
        }

        if (Status != PaymentStatus.Success)
        {
            Status = PaymentStatus.Success;
            StatusMessage = string.IsNullOrWhiteSpace(statusMessage) ? null : statusMessage.Trim();
        }

        RecordReceipt(receipt);
    }

    public void SetCheckoutUrl(string? checkoutUrl) => CheckoutUrl = string.IsNullOrWhiteSpace(checkoutUrl) ? null : checkoutUrl.Trim();

    public void SetProviderReference(string? providerReference) => ProviderReference = string.IsNullOrWhiteSpace(providerReference) ? null : providerReference.Trim();
}
