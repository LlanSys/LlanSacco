using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Queries;

/// <summary>What a year's dividend can come from, and how the SACCO's capital would stand after it.</summary>
public sealed record GetDividendSurplusQuery(int Year, decimal Dividend = 0) : IRequest<AppResponse<DividendSurplusResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The surplus must be current when a dividend is approved.";
}

internal sealed class GetDividendSurplusQueryHandler(IBankingUnitOfWork unitOfWork, DividendRules dividendRules, ILedgerLocks ledgerLocks)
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
        var requirements = await dividendRules.GetAsync(year, settings, Math.Max(0, query.Dividend), cancellationToken).ConfigureAwait(false);
        var lockedThrough = await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(new DividendSurplusResponse(
            requirements.Surplus.ForYear,
            requirements.LeftToShare,
            lockedThrough >= year.End,
            requirements.ReserveRequired,
            requirements.ReserveRecorded,
            requirements.IsReserveSetAside,
            [.. requirements.Capital.Select(c => new CapitalCheckResponse(c.Name, c.Actual, c.Minimum, c.IsPercentage, c.IsMet))]));
    }
}
