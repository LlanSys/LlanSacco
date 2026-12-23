namespace LS.Domain.Features.Banking.FOSA.Enums;

public enum CashMovementType
{
    /// <summary>Cash already in the vault when the SACCO started using the app. The opening journal covers it.</summary>
    OpeningCash,
    BankToVault,
    VaultToBank,
    VaultToTill,

    /// <summary>Takes back cash recorded in error as collected from the bank.</summary>
    BankToVaultReversal,

    /// <summary>Returns cash recorded in error as taken to the bank.</summary>
    VaultToBankReversal
}
