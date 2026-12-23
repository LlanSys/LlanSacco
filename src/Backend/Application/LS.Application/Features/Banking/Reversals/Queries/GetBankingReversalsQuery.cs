using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Queries;

/// <summary>Reversal requests, newest first. An approver sees everyone's; anyone else sees their own.</summary>
public sealed record GetBankingReversalsQuery(BankingReversalsRequest Request)
    : IRequest<AppResponse<PagedResponse<BankingReversalResponse, Guid>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "A decision must show at once.";
}

internal sealed class GetBankingReversalsQueryHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IActorPermissions permissions,
    IMemberDirectory members,
    IActorNames actors)
    : IRequestHandler<GetBankingReversalsQuery, AppResponse<PagedResponse<BankingReversalResponse, Guid>>>
{
    private const string ApprovePermission = "banking-transactions.reverse.approve";

    public async Task<AppResponse<PagedResponse<BankingReversalResponse, Guid>>> Handle(
        GetBankingReversalsQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var actor = actorProvider.ActorId;
        var canDecide = await permissions.HasPermissionAsync(actor, ApprovePermission, cancellationToken).ConfigureAwait(false);

        IQueryable<BankingReversal> Matching(IQueryable<BankingReversal> reversals) => reversals.Where(r =>
            (canDecide || r.CreatedBy == actor) && (!request.PendingOnly || r.Status == BankingReversalStatus.Pending));

        var total = await unitOfWork.BankingReversalRepository.CountAsync(Matching, cancellationToken).ConfigureAwait(false);
        var rows = await unitOfWork.BankingReversalRepository
            .ListAsync(
                q => Matching(q)
                    .OrderByDescending(r => r.CreatedAt)
                    .ThenByDescending(r => r.Id)
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize),
                cancellationToken)
            .ConfigureAwait(false);

        var memberNames = await members
            .GetDisplayNamesAsync([.. rows.Select(row => row.MemberId).OfType<Guid>()], cancellationToken)
            .ConfigureAwait(false);

        var actorNames = await actors
            .GetAsync(rows.SelectMany(row => new[] { row.CreatedBy, row.PostedBy, row.DecidedBy }).OfType<string>(), cancellationToken)
            .ConfigureAwait(false);

        var pages = (total + request.PageSize - 1) / request.PageSize;
        return AppResponses.Success(new PagedResponse<BankingReversalResponse, Guid>
        {
            Items =
            [
                .. rows.Select(row => new BankingReversalResponse(
                    row.Id,
                    BankingTransactionKinds.Title(row.Kind),
                    row.MemberId is { } member ? memberNames.GetValueOrDefault(member) : null,
                    row.Amount,
                    row.JournalReference,
                    row.TransactionAt,
                    actorNames[row.PostedBy],
                    row.Reason,
                    actorNames[row.CreatedBy],
                    row.CreatedAt,
                    row.Status.ToString(),
                    row.DecidedBy is { } decider ? actorNames[decider] : null,
                    row.DecidedAt,
                    row.DecisionReason,
                    row.Kind is BankingTransactionKind.CounterDeposit or BankingTransactionKind.CounterWithdrawal,
                    row.TellerTillId,
                    canDecide ? ReversalReview.FindProblem(row, actor)?.Message : "You do not have permission to decide reversals.",
                    row.Status == BankingReversalStatus.Pending && row.IsRequestedBy(actor)))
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
