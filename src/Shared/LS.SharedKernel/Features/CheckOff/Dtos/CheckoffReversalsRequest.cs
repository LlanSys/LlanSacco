namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>Which reversal requests to list.</summary>
public sealed record CheckoffReversalsRequest
{
    public const int MaxPageSize = 100;

    /// <summary>Only requests that wait for a decision, are being carried out, or have lines to try again.</summary>
    public bool OpenOnly { get; init; } = true;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}
