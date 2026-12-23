namespace LS.SharedKernel.Features.Loans.Reversals.Dtos;

/// <summary>Which transactions to list. Every filter left empty matches everything.</summary>
public sealed record LoanTransactionsRequest
{
    public const int MaxPageSize = 100;

    /// <summary>The first day to include.</summary>
    public DateOnly? From { get; init; }

    /// <summary>The last day to include.</summary>
    public DateOnly? To { get; init; }

    /// <summary>Text in the receipt or loan number, or in the member's name or number.</summary>
    public string? Search { get; init; }

    /// <summary>One kind of transaction, as <see cref="LoanTransactionResponse.Kind"/> gives it.</summary>
    public string? Kind { get; init; }

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}
