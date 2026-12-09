using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Settings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Settings.Queries;

public sealed record GetBankingSettingsQuery : IRequest<AppResponse<BankingSettingsDto>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The tax rates and financial year must be current when interest and dividends are worked out.";
}

internal sealed class GetBankingSettingsQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetBankingSettingsQuery, AppResponse<BankingSettingsDto>>
{
    public async Task<AppResponse<BankingSettingsDto>> Handle(GetBankingSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(new BankingSettingsDto(settings.InterestTaxRate, settings.FinancialYearEndMonth, settings.DividendTaxRate)
        {
            NonResidentInterestTaxRate = settings.NonResidentInterestTaxRate,
            NonResidentDividendTaxRate = settings.NonResidentDividendTaxRate,
            ReserveTransferRate = settings.ReserveTransferRate,
            MinimumCoreCapital = settings.MinimumCoreCapital,
            MinimumCoreToAssets = settings.MinimumCoreToAssets,
            MinimumCoreToDeposits = settings.MinimumCoreToDeposits,
            MinimumInstitutionalToAssets = settings.MinimumInstitutionalToAssets,
            MinimumInstitutionalToCore = settings.MinimumInstitutionalToCore,
            CapitalDeductions = settings.CapitalDeductions
        });
    }
}
