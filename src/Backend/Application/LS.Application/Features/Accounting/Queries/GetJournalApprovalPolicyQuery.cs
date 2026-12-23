using System.Globalization;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>The journal approval policy with its history, the personal ceilings, and whether enough people can approve each band.</summary>
public sealed record GetJournalApprovalPolicyQuery : IRequest<AppResponse<JournalApprovalPolicyResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The page edits what it reads, and its warnings follow roles that change elsewhere.";
}

internal sealed class GetJournalApprovalPolicyQueryHandler(
    IAccountingUnitOfWork unitOfWork,
    IActorPermissions permissions,
    IActorNames actors,
    ICurrentActorProvider actorProvider,
    TimeProvider clock)
    : IRequestHandler<GetJournalApprovalPolicyQuery, AppResponse<JournalApprovalPolicyResponse>>
{
    public async Task<AppResponse<JournalApprovalPolicyResponse>> Handle(GetJournalApprovalPolicyQuery request, CancellationToken cancellationToken)
    {
        var saved = await unitOfWork.JournalApprovalPolicyRepository.ListVersionsAsync(cancellationToken).ConfigureAwait(false);
        var ceilings = await unitOfWork.ApproverCeilingRepository
            .ListAsync(query => query.OrderBy(c => c.RevokedAt != null).ThenByDescending(c => c.EffectiveFrom), cancellationToken)
            .ConfigureAwait(false);

        var approvers = await permissions
            .GetHoldersAsync([JournalReviewer.ApprovePermission, JournalReviewer.SeniorPermission], cancellationToken)
            .ConfigureAwait(false);

        var names = await actors
            .GetAsync(
                [
                    .. saved.Select(policy => policy.CreatedBy),
                    .. ceilings.SelectMany(c => new[] { c.UserId, c.CreatedBy, c.RevokedBy }),
                    .. approvers.Keys
                ],
                cancellationToken)
            .ConfigureAwait(false);

        // A new workspace shows the policy it is about to receive, which already applies.
        JournalApprovalPolicyVersion? starting = null;

        if (saved.Count == 0)
        {
            starting = JournalApprovalPolicyVersion.CreateDefault(Guid.Empty, clock.GetUtcNow(), ICurrentActorProvider.SystemActor);
            starting.Version = 0;
        }

        var current = starting ?? saved[0];
        var active = ceilings.Where(c => c.RevokedAt is null).ToDictionary(c => c.UserId, c => c.MaxAmount, StringComparer.OrdinalIgnoreCase);

        JournalApprovalPolicyVersionResponse Describe(JournalApprovalPolicyVersion policy) => new(
            policy.Version,
            policy.EffectiveFrom,
            policy.Reason,
            names.GetValueOrDefault(policy.CreatedBy, "System"),
            policy.BranchScoped,
            [.. Ordered(policy).Select(band => new JournalApprovalBandDto(band.UpTo, band.RequiredApprovals, band.RequiredSeniorApprovals))]);

        return AppResponses.Success(new JournalApprovalPolicyResponse(
            Describe(current),
            [.. saved.Select(Describe)],
            current.CeilingLimit,
            [
                .. ceilings.Select(c => new ApproverCeilingResponse(
                    c.Id, names[c.UserId], c.MaxAmount, c.Reason, names[c.CreatedBy], c.EffectiveFrom, c.RevokedBy is { } revoker ? names[revoker] : null, c.RevokedAt))
            ],
            [
                .. approvers
                    .Select(approver =>
                    {
                        var isSenior = approver.Value.Contains(JournalReviewer.SeniorPermission);
                        return new JournalApproverResponse(
                            approver.Key,
                            names[approver.Key],
                            isSenior,
                            !isSenior && !active.ContainsKey(approver.Key)
                                && !string.Equals(approver.Key, actorProvider.ActorId, StringComparison.OrdinalIgnoreCase));
                    })
                    .OrderBy(approver => approver.Name, StringComparer.OrdinalIgnoreCase)
            ],
            [.. FindWarnings(current, approvers, active)]));
    }

    private static IEnumerable<JournalApprovalBand> Ordered(JournalApprovalPolicyVersion policy) =>
        policy.Bands.OrderBy(band => band.UpTo ?? decimal.MaxValue);

    /// <summary>The bands whose journals would wait for ever, because too few people can approve them.</summary>
    internal static IEnumerable<string> FindWarnings(
        JournalApprovalPolicyVersion policy,
        IReadOnlyDictionary<string, IReadOnlySet<string>> approvers,
        IReadOnlyDictionary<string, decimal> ceilings)
    {
        decimal? above = null;

        foreach (var band in Ordered(policy))
        {
            // A ceiling helps a band only when it covers the whole of it.
            var senior = approvers.Count(approver => approver.Value.Contains(JournalReviewer.SeniorPermission)
                || (band.UpTo is { } limit && ceilings.TryGetValue(approver.Key, out var ceiling) && ceiling >= limit));

            var range = (above, band.UpTo) switch
            {
                (null, null) => "of any amount",
                (null, { } to) => $"up to {Money(to)}",
                ({ } from, null) => $"above {Money(from)}",
                ({ } from, { } to) => $"above {Money(from)} and up to {Money(to)}"
            };

            if (approvers.Count < band.RequiredApprovals)
            {
                yield return $"Journals {range} need {band.RequiredApprovals} approvals, but {People(approvers.Count)} can approve journals.";
            }

            if (senior < band.RequiredSeniorApprovals)
            {
                yield return $"Journals {range} need {band.RequiredSeniorApprovals} senior approvals, but {People(senior)} can give one for all of them.";
            }

            above = band.UpTo;
        }
    }

    private static string Money(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"KES {amount:#,##0.##}");

    private static string People(int count) => count switch
    {
        0 => "nobody",
        1 => "only 1 person",
        _ => string.Create(CultureInfo.InvariantCulture, $"only {count} people")
    };
}
