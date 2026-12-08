using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

public sealed record GetFinancialYearsQuery : IRequest<AppResponse<FinancialYearsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Whether a year can be locked depends on work finishing in the background.";
}

internal sealed class GetFinancialYearsQueryHandler(IAccountingUnitOfWork unitOfWork, LedgerLocks locks)
    : IRequestHandler<GetFinancialYearsQuery, AppResponse<FinancialYearsResponse>>
{
    public async Task<AppResponse<FinancialYearsResponse>> Handle(GetFinancialYearsQuery request, CancellationToken cancellationToken)
    {
        var open = new List<OpenFinancialYearResponse>();

        foreach (var year in await locks.GetOpenYearsAsync(cancellationToken).ConfigureAwait(false))
        {
            var problems = await locks.FindProblemsAsync(year, cancellationToken).ConfigureAwait(false);
            open.Add(new(
                year.Year,
                year.End,
                [.. problems.Where(p => p.Blocks).Select(p => p.Message)],
                [.. problems.Where(p => !p.Blocks).Select(p => p.Message)]));
        }

        var newestLocked = await locks.GetNewestLockedYearAsync(cancellationToken).ConfigureAwait(false);
        var history = await unitOfWork.LedgerLockRepository.ListAsync(
            q => q.OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.Id)
                .Select(l => new FinancialYearChangeResponse(l.Year, l.IsReopening, l.Reason, l.CreatedAt)),
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(new FinancialYearsResponse(newestLocked?.End, newestLocked?.Year, open, history));
    }
}
