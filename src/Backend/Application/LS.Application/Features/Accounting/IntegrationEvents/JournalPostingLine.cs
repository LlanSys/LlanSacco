namespace LS.Application.Features.Accounting.IntegrationEvents;

/// <summary>
/// One journal line. The account is <paramref name="AccountId"/> when the sender chose one. Otherwise it is the control account
/// mapped to <paramref name="Subject"/> and <paramref name="SubjectId"/> (empty for a tenant-wide subject), or
/// <paramref name="StandardAccountCode"/> in the tenant's chart when nothing is mapped. A line with no standard account fails
/// until Finance maps it. A line with <paramref name="UsesInterestAccount"/> set uses the mapping's interest account instead of
/// its control account.
/// </summary>
public sealed record JournalPostingLine(
    string Subject,
    Guid SubjectId,
    string? StandardAccountCode,
    decimal Debit,
    decimal Credit,
    string Description,
    bool UsesInterestAccount = false,
    Guid? AccountId = null,
    Guid? BranchId = null,
    Guid? CostCenterId = null);
