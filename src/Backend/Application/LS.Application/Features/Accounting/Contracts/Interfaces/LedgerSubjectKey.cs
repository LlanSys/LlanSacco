namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>Finds the account mapped to a posting subject, or the standard account when none is mapped.</summary>
public sealed record LedgerSubjectKey(string Subject, Guid SubjectId, string StandardAccountCode);
