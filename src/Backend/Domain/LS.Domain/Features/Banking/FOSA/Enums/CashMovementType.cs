namespace LS.Domain.Features.Banking.FOSA.Enums;

public enum CashMovementType
{
    /// <summary>Cash already in the vault when the SACCO started using the app. The opening journal covers it.</summary>
    OpeningCash,
    BankToVault,
    VaultToBank,
    VaultToTill
}
