namespace LS.SharedKernel.Features.Banking.Reversals.Dtos;

/// <summary>Which reversal requests to list.</summary>
public sealed record BankingReversalsRequest
{
    public const int MaxPageSize = 100;

    /// <summary>Only requests still waiting for a decision.</summary>
    public bool PendingOnly { get; init; } = true;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}
