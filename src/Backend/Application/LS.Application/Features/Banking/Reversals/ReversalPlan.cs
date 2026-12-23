using LS.Domain.Features.Banking.Reversals;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Reversals;

/// <summary>What reversing one transaction would do, and why it may not be done.</summary>
internal sealed record ReversalPlan
{
    public required IReversibleTransaction Transaction { get; init; }

    /// <summary>The reference of the transaction's journal in the ledger.</summary>
    public required string JournalReference { get; init; }

    /// <summary>The payment reference it was recorded with.</summary>
    public string? PaymentReference { get; init; }

    public Guid? MemberId { get; init; }
    public Guid? TellerTillId { get; init; }
    public required decimal Amount { get; init; }
    public required DateTimeOffset RecordedAt { get; init; }
    public required string PostedBy { get; init; }

    /// <summary>What stands in the way now, such as money already spent.</summary>
    public AppError? Problem { get; init; }

    /// <summary>Changes the balances and adds the linked transaction. Takes the note to save and who approved it.</summary>
    public required Func<string, string, CancellationToken, Task> ApplyAsync { get; init; }
}
