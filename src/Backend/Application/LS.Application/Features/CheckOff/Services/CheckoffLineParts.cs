using LS.Application.Features.Accounting.Contracts;

namespace LS.Application.Features.CheckOff.Services;

/// <summary>The payments a line was posted as, in the order they are reversed.</summary>
internal sealed class CheckoffLineParts(IReadOnlyList<CheckoffPart> parts)
{
    public decimal Posted => parts.Sum(part => part.Check.Amount);

    public decimal Reversed => parts.Where(part => part.Check.State == CheckoffPaymentState.Reversed).Sum(part => part.Check.Amount);

    public bool IsWaitingForBanking => parts.Any(part => part.Check.State == CheckoffPaymentState.WaitingForBanking);

    public IReadOnlyList<CheckoffPart> Remaining { get; } = [.. parts.Where(part => part.Check.State == CheckoffPaymentState.Posted)];

    /// <summary>Why one of the remaining parts cannot be reversed, or null.</summary>
    public string? Problem => Remaining
        .Where(part => part.Check.Problem is not null)
        .Select(part => $"{part.Title}: {part.Check.Problem}")
        .FirstOrDefault();
}
