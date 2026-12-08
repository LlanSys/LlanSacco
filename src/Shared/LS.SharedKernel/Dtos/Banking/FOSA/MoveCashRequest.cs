namespace LS.SharedKernel.Dtos.Banking.FOSA;

/// <param name="RequestId">Chosen by the caller, so sending the same request twice moves the cash once.</param>
/// <param name="Type">OpeningCash, BankToVault, VaultToBank or VaultToTill.</param>
public sealed record MoveCashRequest(Guid RequestId, string Type, Guid VaultId, Guid? TellerTillId, decimal Amount, string Reference);
