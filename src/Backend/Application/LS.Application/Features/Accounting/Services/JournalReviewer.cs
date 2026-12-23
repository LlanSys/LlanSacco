using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Accounting.Services;

/// <summary>
/// What the signed-in user may do with journals awaiting approval. The approval queue and the review commands both ask it,
/// so the queue never offers what a command would refuse.
/// </summary>
internal sealed class JournalReviewer
{
    internal const string ApprovePermission = "transactions.approve";
    internal const string SeniorPermission = "transactions.approve.senior";

    private readonly string _actorId;
    private readonly bool _isSenior;
    private readonly decimal? _ceiling;
    private readonly bool _isAtHeadOffice;
    private readonly IReadOnlySet<Guid> _branchIds;
    private readonly Dictionary<Guid, JournalApprovalPolicyVersion> _policies;
    private readonly JournalApprovalPolicyVersion _default;

    internal JournalReviewer(
        string actorId,
        bool isSenior,
        decimal? ceiling,
        bool isAtHeadOffice,
        IEnumerable<Guid> branchIds,
        IEnumerable<JournalApprovalPolicyVersion> policies)
    {
        _actorId = actorId;
        _isSenior = isSenior;
        _ceiling = ceiling;
        _isAtHeadOffice = isAtHeadOffice;
        _branchIds = branchIds.ToHashSet();
        _policies = policies.ToDictionary(policy => policy.Id);
        _default = JournalApprovalPolicyVersion.CreateDefault(Guid.Empty, default, actorId);
    }

    internal static async Task<JournalReviewer> LoadAsync(
        IAccountingUnitOfWork unitOfWork,
        IBranchDirectory branches,
        IActorPermissions permissions,
        string actorId,
        CancellationToken cancellationToken)
    {
        var isSenior = await permissions.HasPermissionAsync(actorId, SeniorPermission, cancellationToken).ConfigureAwait(false);
        var ceiling = await unitOfWork.ApproverCeilingRepository
            .FirstOrDefaultAsync(
                query => query.Where(c => c.UserId == actorId && c.RevokedAt == null).Select(c => (decimal?)c.MaxAmount),
                cancellationToken)
            .ConfigureAwait(false);

        var assigned = await branches.GetUserBranchesAsync(actorId, cancellationToken).ConfigureAwait(false);
        var policies = await unitOfWork.JournalApprovalPolicyRepository.ListVersionsAsync(cancellationToken).ConfigureAwait(false);

        return new JournalReviewer(
            actorId, isSenior, ceiling, assigned.Any(branch => branch.IsHeadOffice), assigned.Select(branch => branch.BranchId), policies);
    }

    /// <summary>Why this user can neither approve nor reject the journal, or null.</summary>
    internal AppError? FindReviewProblem(ReviewedJournal journal)
    {
        if (string.Equals(_actorId, journal.PreparedBy, StringComparison.OrdinalIgnoreCase))
        {
            return AppError.Forbidden("The journal requires an independent approver; the preparer cannot approve or reject it.");
        }

        if (!PolicyOf(journal).BranchScoped || _isAtHeadOffice)
        {
            return null;
        }

        return journal.Branches.Distinct().ToArray() is [{ } only]
            ? _branchIds.Contains(only) ? null : AppError.Forbidden("Only staff of the journal's branch or of the head office can approve or reject it.")
            : AppError.Forbidden("This journal is not for a single branch, so only staff of the head office can approve or reject it.");
    }

    /// <summary>Whether this user's approval is accepted, whether it counts as senior, and whether it is the last one needed.</summary>
    internal ApprovalDecision Decide(ReviewedJournal journal)
    {
        if (FindReviewProblem(journal) is { } problem)
        {
            return new(problem, false, false);
        }

        if (journal.Approvals.Any(approval => string.Equals(approval.ApproverId, _actorId, StringComparison.OrdinalIgnoreCase)))
        {
            return new(AppError.Forbidden("You have already approved this journal. It needs someone else."), false, false);
        }

        // A ceiling never reaches the top band, even one granted before the bands were lowered.
        var countsAsSenior = _isSenior || (journal.Amount <= _ceiling && journal.Amount <= PolicyOf(journal).CeilingLimit);
        var remaining = journal.RequiredApprovals - journal.Approvals.Count - 1;
        var seniorRemaining = journal.SeniorApprovalsNeeded - (countsAsSenior ? 1 : 0);

        return seniorRemaining > Math.Max(0, remaining)
            ? new(AppError.Forbidden("This journal now needs a senior approver."), false, false)
            : new(null, countsAsSenior, remaining <= 0);
    }

    // Journals older than the policy, or from before a new workspace had one, follow the starting policy's branch rule.
    private JournalApprovalPolicyVersion PolicyOf(ReviewedJournal journal) =>
        journal.PolicyVersionId is { } id && _policies.TryGetValue(id, out var policy) ? policy : _default;
}
