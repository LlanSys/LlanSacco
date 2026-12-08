using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;

namespace LS.Application.Features.Banking.Ledger;

public sealed class BankingFinancialCalendar(IBankingUnitOfWork unitOfWork) : IFinancialCalendar
{
    public async Task<int> GetYearEndMonthAsync(CancellationToken cancellationToken) =>
        (await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false)).FinancialYearEndMonth;
}
