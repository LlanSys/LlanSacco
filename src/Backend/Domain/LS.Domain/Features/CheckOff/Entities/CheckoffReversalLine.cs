using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.CheckOff.Entities;

/// <summary>One batch line in a reversal request, with what became of it.</summary>
public sealed class CheckoffReversalLine : BaseEntity, IRetainedFinancialRecord
{
    public const int MaxProblemLength = 500;

    public Guid CheckoffReversalId { get; init; }
    public Guid CheckoffStagingRowId { get; init; }

    /// <summary>What was posted for the line when the reversal was asked for.</summary>
    public decimal Amount { get; init; }

    public decimal ReversedAmount { get; private set; }
    public CheckoffReversalLineStatus Status { get; private set; } = CheckoffReversalLineStatus.Requested;

    /// <summary>Why the line, or the rest of it, was not reversed.</summary>
    public string? Problem { get; private set; }

    public CheckoffReversal Reversal { get; init; } = null!;

    public bool IsUnfinished => Status is CheckoffReversalLineStatus.Requested or CheckoffReversalLineStatus.WaitingForBanking;

    /// <param name="reversed">Everything reversed of the line so far.</param>
    public void WaitForBanking(decimal reversed)
    {
        RequireUnfinished();
        ReversedAmount = reversed;
        Status = CheckoffReversalLineStatus.WaitingForBanking;
    }

    /// <summary>Ends the line, reversed when there is no <paramref name="problem"/>.</summary>
    /// <param name="reversed">Everything reversed of the line so far.</param>
    public void Finish(decimal reversed, string? problem)
    {
        RequireUnfinished();
        ReversedAmount = reversed;
        Problem = problem is { Length: > MaxProblemLength } ? problem[..MaxProblemLength] : problem;
        Status = problem is null ? CheckoffReversalLineStatus.Reversed
            : reversed > 0 ? CheckoffReversalLineStatus.PartlyReversed
            : CheckoffReversalLineStatus.Refused;
    }

    public void Drop()
    {
        RequireUnfinished();
        Status = CheckoffReversalLineStatus.Dropped;
    }

    public void Restart()
    {
        if (Status != CheckoffReversalLineStatus.PartlyReversed)
        {
            throw new InvalidOperationException("Only a partly reversed line can be tried again.");
        }

        Status = CheckoffReversalLineStatus.Requested;
        Problem = null;
    }

    private void RequireUnfinished()
    {
        if (!IsUnfinished)
        {
            throw new InvalidOperationException("The line already has an outcome.");
        }
    }
}
