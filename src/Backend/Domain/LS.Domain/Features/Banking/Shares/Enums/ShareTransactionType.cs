namespace LS.Domain.Features.Banking.Shares.Enums;

public enum ShareTransactionType
{
    Purchase,
    TransferIn,
    TransferOut,
    DividendCapitalization,
    AdminAdjustment,

    /// <summary>Opening holding loaded at cutover; carries no ledger event (the opening journal covers it).</summary>
    Opening,

    /// <summary>Takes back a purchase recorded in error.</summary>
    PurchaseReversal
}
