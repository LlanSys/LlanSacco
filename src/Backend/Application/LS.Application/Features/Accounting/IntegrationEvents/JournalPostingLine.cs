namespace LS.Application.Features.Accounting.IntegrationEvents;

/// <summary>
/// One journal line. The account is the control account mapped to <paramref name="Subject"/> and
/// <paramref name="SubjectId"/> (empty for a tenant-wide subject), or <paramref name="StandardAccountCode"/> in the
/// tenant's chart when nothing is mapped.
/// </summary>
public sealed record JournalPostingLine(
    string Subject,
    Guid SubjectId,
    string StandardAccountCode,
    decimal Debit,
    decimal Credit,
    string Description);
