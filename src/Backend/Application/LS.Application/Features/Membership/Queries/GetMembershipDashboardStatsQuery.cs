using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.Membership.Contracts.Repositories;
using LS.Domain.Features.Membership.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Membership.Dtos;
using MediatR;

namespace LS.Application.Features.Membership.Queries;

public record GetMembershipDashboardStatsQuery() : IRequest<AppResponse<MembershipDashboardStatsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Membership totals reflect committed onboarding and approval state.";
}

internal class GetMembershipDashboardStatsQueryHandler(IMemberRepository memberRepository, TimeProvider clock)
    : IRequestHandler<GetMembershipDashboardStatsQuery, AppResponse<MembershipDashboardStatsResponse>>
{
    public async Task<AppResponse<MembershipDashboardStatsResponse>> Handle(GetMembershipDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        var statuses = await memberRepository.ListAsync(
            q => q.GroupBy(m => m.Status).Select(g => new { Status = g.Key, Count = g.Count() }),
            cancellationToken)
            .ConfigureAwait(false);

        var months = new DashboardMonths(clock.GetUtcNow(), 6);
        var start = months.Start;

        // An applicant counts as a new member only once approved.
        var joined = await memberRepository.ListAsync(
            q => q.Where(m => m.JoinedAt >= start && m.Status != MemberStatus.PendingApproval && m.Status != MemberStatus.Rejected)
                .Select(m => m.JoinedAt),
            cancellationToken)
            .ConfigureAwait(false);

        var newByMonth = months.Total(joined.Select(date => (date, 1m)));

        return AppResponses.Success(new MembershipDashboardStatsResponse(
            TotalMembers: statuses.Sum(s => s.Count),
            PendingApprovals: statuses.Where(s => s.Status == MemberStatus.PendingApproval).Sum(s => s.Count),
            ActiveMembers: statuses.Where(s => s.Status == MemberStatus.Active).Sum(s => s.Count),
            NewMembersThisMonth: (int)newByMonth[^1].Value,
            NewMembersByMonth: newByMonth,
            MembersByStatus: [.. statuses.OrderBy(s => s.Status).Select(s => new DashboardPointResponse(s.Status.ToString(), s.Count))]));
    }
}
