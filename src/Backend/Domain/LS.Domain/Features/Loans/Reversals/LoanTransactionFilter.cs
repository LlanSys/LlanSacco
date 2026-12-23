using LS.Domain.Features.Loans.Reversals.Enums;

namespace LS.Domain.Features.Loans.Reversals;

/// <summary>Which transactions to list. Anything left empty matches everything.</summary>
/// <param name="Text">Text in the receipt or loan number.</param>
/// <param name="MemberIds">With <paramref name="Text"/>: these members' transactions match too.</param>
public sealed record LoanTransactionFilter(
    LoanTransactionKind? Kind,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Text,
    IReadOnlyCollection<Guid> MemberIds);
