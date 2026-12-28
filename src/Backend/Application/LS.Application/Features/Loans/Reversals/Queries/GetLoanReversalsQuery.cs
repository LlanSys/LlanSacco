using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Loans.Reversals;
using LS.SharedKernel.Features.Loans.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Queries;

/// <summary>Reversal requests, newest first. An approver sees everyone's; anyone else sees their own.</summary>
public sealed record GetLoanReversalsQuery(LoanReversalsRequest Request)
    : IRequest<AppResponse<PagedResponse<LoanReversalResponse, Guid>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "A decision must show at once.";
}

internal sealed class GetLoanReversalsQueryHandler(
    ILoansUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IActorPermissions permissions,
    IMemberDirectory members,
    IActorNames actors)
    : IRequestHandler<GetLoanReversalsQuery, AppResponse<PagedResponse<LoanReversalResponse, Guid>>>
{
    private const string ApprovePermission = "loans-transactions.reverse.approve";

    public async Task<AppResponse<PagedResponse<LoanReversalResponse, Guid>>> Handle(
        GetLoanReversalsQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var actor = actorProvider.ActorId;
        var canDecide = await permissions.HasPermissionAsync(actor, ApprovePermission, cancellationToken).ConfigureAwait(false);

        IQueryable<LoanReversal> Matching(IQueryable<LoanReversal> reversals) => reversals.Where(r =>
            (canDecide || r.CreatedBy == actor)
            && (!request.PendingOnly || r.Status == LoanReversalStatus.Pending || r.Status == LoanReversalStatus.WaitingForBanking));

        var total = await unitOfWork.LoanReversalRepository.CountAsync(Matching, cancellationToken).ConfigureAwait(false);
        var rows = await unitOfWork.LoanReversalRepository
            .ListAsync(
                q => Matching(q)
                    .OrderByDescending(r => r.CreatedAt)
                    .ThenByDescending(r => r.Id)
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize),
                cancellationToken)
            .ConfigureAwait(false);

        var memberNames = await members
            .GetDisplayNamesAsync([.. rows.Select(row => row.MemberId).Distinct()], cancellationToken)
            .ConfigureAwait(false);

        var actorNames = await actors
            .GetAsync(rows.SelectMany(row => new[] { row.RequestedBy, row.PostedBy, row.DecidedBy }).OfType<string>(), cancellationToken)
            .ConfigureAwait(false);

        var pages = (total + request.PageSize - 1) / request.PageSize;
        return AppResponses.Success(new PagedResponse<LoanReversalResponse, Guid>
        {
            Items =
            [
                .. rows.Select(row => new LoanReversalResponse(
                    row.Id,
                    row.Kind.ToString(),
                    LoanTransactionTitles.Of(row.Kind.ToString()),
                    memberNames.GetValueOrDefault(row.MemberId),
                    row.Amount,
                    row.JournalReference,
                    row.TransactionAt,
                    actorNames[row.PostedBy],
                    row.Reason,
                    actorNames[row.RequestedBy],
                    row.CreatedAt,
                    row.Status.ToString(),
                    row.DecidedBy is { } decider ? actorNames[decider] : null,
                    row.DecidedAt,
                    row.DecisionReason,
                    row.GuaranteeShortfall,
                    canDecide
                        ? LoanReversalRules.WhyCannotDecide(row, actor)?.Message
                        : "You do not have permission to decide reversals.",
                    row.Status == LoanReversalStatus.Pending && row.IsRequestedBy(actor)))
            ],
            TotalRecords = total,
            TotalPages = pages,
            CurrentPage = request.Page,
            PageSize = request.PageSize,
            HasNextPage = request.Page < pages,
            IsFirstPage = request.Page == 1
        });
    }
}
