using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Settings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Settings.Queries;

public sealed record GetBankingSettingsQuery : IRequest<AppResponse<BankingSettingsDto>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The tax rate and financial year must be current when interest is worked out.";
}

internal sealed class GetBankingSettingsQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetBankingSettingsQuery, AppResponse<BankingSettingsDto>>
{
    public async Task<AppResponse<BankingSettingsDto>> Handle(GetBankingSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(new BankingSettingsDto(settings.InterestTaxRate, settings.FinancialYearEndMonth));
    }
}
