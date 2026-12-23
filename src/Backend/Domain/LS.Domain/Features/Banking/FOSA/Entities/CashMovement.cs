using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Banking.FOSA.Entities;

/// <summary>Cash moved into or out of a vault. Till to vault is a <see cref="VaultTransfer"/>, which also records the notes counted.</summary>
public sealed class CashMovement : BaseEntity, IRetainedFinancialRecord, IReversibleTransaction
{
    public CashMovementType Type { get; init; }
    public Guid VaultId { get; init; }
    public Guid? TellerTillId { get; init; }
    public decimal Amount { get; init; }
    public required string Reference { get; init; }
    public DateTimeOffset? ReversedAt { get; set; }
    public Guid? ReversalOfId { get; init; }
}
