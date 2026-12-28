using LS.Domain.Features.Banking.Reversals.Enums;

namespace LS.Application.Features.Banking.Reversals;

/// <summary>One transaction to check for reversal, or to reverse.</summary>
/// <param name="TellerTillId">The till the cash goes through, for a transaction at the counter; its own till when empty.</param>
/// <param name="IsApproval">False while the reversal is only being requested, when cash need not be ready yet.</param>
/// <param name="IsForCheckoff">CheckOff reverses a payment it made. Nobody else may.</param>
internal sealed record ReversalStep(
    BankingTransactionKind Kind,
    Guid TransactionId,
    Guid TenantId,
    Guid? TellerTillId,
    bool IsApproval,
    DateTimeOffset Now,
    bool IsForCheckoff = false);
