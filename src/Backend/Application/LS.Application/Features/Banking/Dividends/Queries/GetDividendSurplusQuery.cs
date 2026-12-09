using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Queries;

/// <summary>What a year's dividend can come from.</summary>
public sealed record GetDividendSurplusQuery(int Year) : IRequest<AppResponse<DividendSurplusResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The surplus must be current when a dividend is approved.";
}

internal sealed class GetDividendSurplusQueryHandler(IBankingUnitOfWork unitOfWork, ILedgerSurplus ledgerSurplus, ILedgerLocks ledgerLocks)
    : IRequestHandler<GetDividendSurplusQuery, AppResponse<DividendSurplusResponse>>
{
    public async Task<AppResponse<DividendSurplusResponse>> Handle(GetDividendSurplusQuery query, CancellationToken cancellationToken)
    {
        if (query.Year is < 2000 or > 2100)
        {
            return AppResponses.Failure<DividendSurplusResponse>(AppError.BusinessRule("Choose a year from 2000 to 2100."));
        }

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var year = new FinancialYear(query.Year, settings.FinancialYearEndMonth);
        var surplus = await ledgerSurplus.GetAsync(year, cancellationToken).ConfigureAwait(false);
        var lockedThrough = await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(new DividendSurplusResponse(surplus.ForYear, Math.Max(0, surplus.Undistributed), lockedThrough >= year.End));
    }
}
