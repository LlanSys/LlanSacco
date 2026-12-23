using System;

namespace LS.SharedKernel.Features.Accounting.Dtos;

/// <summary>Which posted journals to list. Every filter left empty matches everything.</summary>
public sealed record JournalRegisterRequest
{
    public const int MaxPageSize = 100;

    /// <summary>The first day to include.</summary>
    public DateOnly? From { get; init; }

    /// <summary>The last day to include.</summary>
    public DateOnly? To { get; init; }

    /// <summary>Text in the reference or description.</summary>
    public string? Search { get; init; }

    public JournalRegisterKind? Kind { get; init; }

    /// <summary>Only journals with a line booked to this branch.</summary>
    public Guid? BranchId { get; init; }

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}
