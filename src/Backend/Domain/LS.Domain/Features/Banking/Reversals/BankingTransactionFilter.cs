using LS.Domain.Features.Banking.Reversals.Enums;

namespace LS.Domain.Features.Banking.Reversals;

/// <summary>Which transactions to list. Anything left empty matches everything.</summary>
/// <param name="Text">Text in the reference.</param>
/// <param name="MemberIds">With <paramref name="Text"/>: these members' transactions match too.</param>
public sealed record BankingTransactionFilter(
    BankingTransactionKind? Kind,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Text,
    IReadOnlyCollection<Guid> MemberIds);
