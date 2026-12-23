using LS.Domain.Features.Accounting.Entities;

namespace LS.Application.Features.Accounting.Services;

/// <summary>What decides who may review a journal awaiting approval.</summary>
/// <param name="Amount">The total of its debits.</param>
/// <param name="Branches">The branch of each line; null for a line without one.</param>
internal sealed record ReviewedJournal(
    string PreparedBy,
    decimal Amount,
    Guid? PolicyVersionId,
    int RequiredApprovals,
    int RequiredSeniorApprovals,
    IReadOnlyCollection<Guid?> Branches,
    IReadOnlyCollection<JournalApproval> Approvals)
{
    /// <param name="journal">Read with its lines and approvals.</param>
    public static ReviewedJournal From(Journal journal) => new(
        journal.CreatedBy,
        journal.Lines.Sum(line => line.Debit),
        journal.ApprovalPolicyVersionId,
        journal.RequiredApprovals ?? 1,
        journal.RequiredSeniorApprovals ?? 0,
        [.. journal.Lines.Select(line => line.BranchId)],
        [.. journal.Approvals]);

    /// <summary>How many more senior approvals it needs.</summary>
    public int SeniorApprovalsNeeded => Math.Max(0, RequiredSeniorApprovals - Approvals.Count(approval => approval.CountedAsSenior));
}
