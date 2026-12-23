using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Shared.Contracts.Common;
using System;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.Shares.Entities;

public class ShareTransaction : BaseEntity, IRetainedFinancialRecord, IReversibleTransaction
{
    public Guid ShareAccountId { get; set; }
    public ShareAccount Account { get; set; } = null!;

    public ShareTransactionType TransactionType { get; set; }

    public int NumberOfShares { get; set; }
    public decimal PricePerShare { get; set; }
    public decimal TotalAmount { get; set; }

    public DateTimeOffset TransactionDate { get; set; }

    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }

    // For transfer tracking
    public Guid? CounterpartyAccountId { get; set; }

    public DateTimeOffset? ReversedAt { get; set; }
    public Guid? ReversalOfId { get; init; }

    /// <summary>
    /// Cancels a purchase. The shares leave from <paramref name="transactionDate"/>, normally the purchase's own date, so
    /// that together they earn no dividend. <see cref="BaseEntity.CreatedAt"/> is when it was done.
    /// </summary>
    public static ShareTransaction ReversePurchase(ShareTransaction purchase, DateTimeOffset transactionDate, string notes, string createdBy)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        return new ShareTransaction
        {
            ShareAccountId = purchase.ShareAccountId,
            TransactionType = ShareTransactionType.PurchaseReversal,
            NumberOfShares = purchase.NumberOfShares,
            PricePerShare = purchase.PricePerShare,
            TotalAmount = purchase.TotalAmount,
            TransactionDate = transactionDate,
            Notes = notes,
            ReversalOfId = purchase.Id,
            CreatedBy = createdBy
        };
    }

    public static ShareTransaction CreatePurchase(
        Guid shareAccountId,
        int numberOfShares,
        decimal pricePerShare,
        string? referenceNumber,
        string? notes,
        string createdBy)
    {
        return new ShareTransaction
        {
            ShareAccountId = shareAccountId,
            TransactionType = ShareTransactionType.Purchase,
            NumberOfShares = numberOfShares,
            PricePerShare = pricePerShare,
            TotalAmount = numberOfShares * pricePerShare,
            TransactionDate = DateTimeOffset.UtcNow,
            ReferenceNumber = referenceNumber,
            Notes = notes,
            CreatedBy = createdBy
        };
    }

    public static ShareTransaction CreateOpening(
        Guid shareAccountId,
        int numberOfShares,
        decimal bookValue,
        DateTimeOffset cutoff,
        string referenceNumber,
        string createdBy)
    {
        return new ShareTransaction
        {
            ShareAccountId = shareAccountId,
            TransactionType = ShareTransactionType.Opening,
            NumberOfShares = numberOfShares,
            PricePerShare = decimal.Round(bookValue / numberOfShares, 4, MidpointRounding.ToEven),
            TotalAmount = bookValue,
            TransactionDate = cutoff,
            ReferenceNumber = referenceNumber,
            Notes = "Opening holding at cutover",
            CreatedBy = createdBy
        };
    }

    public static ShareTransaction CreateTransfer(
        Guid sourceAccountId,
        Guid destinationAccountId,
        int numberOfShares,
        decimal pricePerShare,
        ShareTransactionType type,
        string? referenceNumber,
        string? notes,
        string createdBy)
    {
        return new ShareTransaction
        {
            ShareAccountId = type == ShareTransactionType.TransferOut ? sourceAccountId : destinationAccountId,
            CounterpartyAccountId = type == ShareTransactionType.TransferOut ? destinationAccountId : sourceAccountId,
            TransactionType = type,
            NumberOfShares = numberOfShares,
            PricePerShare = pricePerShare,
            TotalAmount = numberOfShares * pricePerShare,
            TransactionDate = DateTimeOffset.UtcNow,
            ReferenceNumber = referenceNumber,
            Notes = notes,
            CreatedBy = createdBy
        };
    }
}
