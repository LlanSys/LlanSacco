using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Reversals;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.Loans.Reversals;
using LS.SharedKernel.Features.Loans.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Loans.Reversals.Queries;

/// <summary>One page of the disbursements, repayments and guarantor recoveries, newest first, with what can be reversed.</summary>
public sealed record GetLoanTransactionsQuery(LoanTransactionsRequest Request)
    : IRequest<AppResponse<PagedResponse<LoanTransactionResponse, Guid>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Transactions are recorded all day, and a reversal must show at once.";
}

internal sealed class GetLoanTransactionsQueryHandler(
    ILoansUnitOfWork unitOfWork,
    IMemberDirectory members,
    IActorNames actors)
    : IRequestHandler<GetLoanTransactionsQuery, AppResponse<PagedResponse<LoanTransactionResponse, Guid>>>
{
    private const int MaxMembersSearched = 1000;

    public async Task<AppResponse<PagedResponse<LoanTransactionResponse, Guid>>> Handle(
        GetLoanTransactionsQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var matching = string.IsNullOrWhiteSpace(request.Search)
            ? []
            : await members.SearchAsync(request.Search, MaxMembersSearched, cancellationToken).ConfigureAwait(false);

        var filter = new LoanTransactionFilter(
            request.Kind is { Length: > 0 } kind ? kind.ToEnum<LoanTransactionKind>() : null,
            request.From is { } from ? KenyaTime.StartOf(from) : null,
            request.To is { } to ? KenyaTime.EndOf(to) : null,
            request.Search,
            matching);

        var (rows, total) = await unitOfWork.LoanReversalRepository
            .ListTransactionsAsync(filter, (request.Page - 1) * request.PageSize, request.PageSize, cancellationToken)
            .ConfigureAwait(false);

        Guid[] ids = [.. rows.Select(row => row.Id)];
        var pending = await unitOfWork.LoanReversalRepository
            .ListAsync(
                q => q.Where(r => ids.Contains(r.TransactionId)
                    && (r.Status == LoanReversalStatus.Pending || r.Status == LoanReversalStatus.WaitingForBanking))
                    .Select(r => r.TransactionId),
                cancellationToken)
            .ConfigureAwait(false);

        var memberNames = await members
            .GetDisplayNamesAsync([.. rows.Select(row => row.MemberId).Distinct()], cancellationToken)
            .ConfigureAwait(false);

        var actorNames = await actors.GetAsync(rows.Select(row => row.PostedBy).OfType<string>(), cancellationToken).ConfigureAwait(false);
        var pages = (total + request.PageSize - 1) / request.PageSize;

        return AppResponses.Success(new PagedResponse<LoanTransactionResponse, Guid>
        {
            Items =
            [
                .. rows.Select(row =>
                {
                    var status = row.ReversedAt is not null ? "Reversed" : pending.Contains(row.Id) ? "ReversalPending" : "Recorded";
                    return new LoanTransactionResponse(
                        row.Id,
                        row.Kind.ToString(),
                        LoanTransactionTitles.Of(row.Kind.ToString()),
                        memberNames.GetValueOrDefault(row.MemberId),
                        row.LoanNumber,
                        row.Amount,
                        row.Reference,
                        row.RecordedAt,
                        row.PostedBy is { } actor ? actorNames[actor] : null,
                        status,
                        status switch
                        {
                            "Reversed" => LoanReversalRules.AlreadyReversed,
                            "ReversalPending" => LoanReversalRules.AlreadyRequested,
                            _ => LoanReversalRules.WhyNever(row.Reference)
                        });
                })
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
