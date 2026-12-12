using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Journals entered by staff that wait for approval, oldest first.</summary>
public sealed record GetPendingJournalsQuery : IRequest<AppResponse<IReadOnlyList<PendingJournalResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The approval queue changes with every submission, approval and rejection.";
}

internal sealed class GetPendingJournalsQueryHandler(IAccountingUnitOfWork unitOfWork, ICurrentActorProvider actorProvider)
    : IRequestHandler<GetPendingJournalsQuery, AppResponse<IReadOnlyList<PendingJournalResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<PendingJournalResponse>>> Handle(
        GetPendingJournalsQuery request,
        CancellationToken cancellationToken)
    {
        var actor = actorProvider.ActorId;
        var journals = await unitOfWork.JournalRepository.ListAsync(
            q => q.Where(j => j.Status == JournalStatus.PendingApproval)
                .OrderBy(j => j.CreatedAt)
                .ThenBy(j => j.Id)
                .Select(j => new PendingJournalResponse(
                    j.Id,
                    j.ReferenceNumber,
                    j.Description,
                    j.TransactionDate,
                    j.Lines.Sum(l => l.Debit),
                    j.CreatedBy,
                    j.CreatedAt,
                    false,
                    j.Lines
                        .OrderByDescending(l => l.Debit)
                        .ThenBy(l => l.Account.AccountCode)
                        .Select(l => new PendingJournalLineResponse(
                            l.Account.AccountCode,
                            l.Account.AccountName,
                            l.Description,
                            l.Debit,
                            l.Credit))
                        .ToList())),
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success<IReadOnlyList<PendingJournalResponse>>(
        [
            .. journals.Select(j => j with
                {
                    PreparedByYou = string.Equals(j.PreparedBy, actor, StringComparison.OrdinalIgnoreCase)
                })
        ]);
    }
}
