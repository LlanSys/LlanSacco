namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>
/// What one posting subject adds up to outside the ledger. Positive is the normal side of the subject's control account. The
/// account is found as it is for a journal line: the mapped one, or <paramref name="StandardAccountCode"/>.
/// </summary>
public sealed record SubledgerBalance(string Subject, Guid SubjectId, string StandardAccountCode, string Name, decimal Amount);
