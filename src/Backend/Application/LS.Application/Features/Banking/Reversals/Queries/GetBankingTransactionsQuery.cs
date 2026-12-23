using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Queries;

/// <summary>One page of everything Banking has recorded, newest first, with what can be reversed.</summary>
public sealed record GetBankingTransactionsQuery(BankingTransactionsRequest Request)
    : IRequest<AppResponse<PagedResponse<BankingTransactionResponse, Guid>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Transactions are recorded all day, and a reversal must show at once.";
}

internal sealed class GetBankingTransactionsQueryHandler(
    IBankingUnitOfWork unitOfWork,
    IMemberDirectory members,
    IActorNames actors)
    : IRequestHandler<GetBankingTransactionsQuery, AppResponse<PagedResponse<BankingTransactionResponse, Guid>>>
{
    private const int MaxMembersSearched = 1000;

    public async Task<AppResponse<PagedResponse<BankingTransactionResponse, Guid>>> Handle(
        GetBankingTransactionsQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request;
        var matching = string.IsNullOrWhiteSpace(request.Search)
            ? []
            : await members.SearchAsync(request.Search, MaxMembersSearched, cancellationToken).ConfigureAwait(false);

        var filter = new BankingTransactionFilter(
            request.Kind is { Length: > 0 } kind ? kind.ToEnum<BankingTransactionKind>() : null,
            request.From is { } from ? KenyaTime.StartOf(from) : null,
            request.To is { } to ? KenyaTime.EndOf(to) : null,
            request.Search,
            matching);

        var (rows, total) = await unitOfWork.BankingReversalRepository
            .ListTransactionsAsync(filter, (request.Page - 1) * request.PageSize, request.PageSize, cancellationToken)
            .ConfigureAwait(false);

        Guid[] ids = [.. rows.Select(row => row.Id)];
        var pending = await unitOfWork.BankingReversalRepository
            .ListAsync(
                q => q.Where(r => ids.Contains(r.TransactionId) && r.Status == BankingReversalStatus.Pending).Select(r => r.TransactionId),
                cancellationToken)
            .ConfigureAwait(false);

        var memberNames = await members
            .GetDisplayNamesAsync([.. rows.Select(row => row.MemberId).OfType<Guid>()], cancellationToken)
            .ConfigureAwait(false);

        var actorNames = await actors.GetAsync(rows.Select(row => row.PostedBy), cancellationToken).ConfigureAwait(false);
        var pages = (total + request.PageSize - 1) / request.PageSize;

        return AppResponses.Success(new PagedResponse<BankingTransactionResponse, Guid>
        {
            Items =
            [
                .. rows.Select(row =>
                {
                    var status = row.ReversedAt is not null ? "Reversed" : pending.Contains(row.Id) ? "ReversalPending" : "Recorded";
                    return new BankingTransactionResponse(
                        row.Id,
                        row.Kind.ToString(),
                        BankingTransactionKinds.Title(row.Kind),
                        row.MemberId is { } member ? memberNames.GetValueOrDefault(member) : null,
                        row.Account,
                        row.Amount,
                        row.Reference,
                        row.RecordedAt,
                        actorNames[row.PostedBy],
                        status,
                        status switch
                        {
                            "Reversed" => BankingTransactionKinds.AlreadyReversed,
                            "ReversalPending" => "Its reversal is waiting for approval.",
                            _ => BankingTransactionKinds.WhyNever(row.Kind, row.Reference)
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
