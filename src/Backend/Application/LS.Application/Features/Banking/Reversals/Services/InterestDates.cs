using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Banking.Reversals.Services;

/// <summary>
/// The date a reversal counts from. It is the original's own, so that the two together earn nothing. Once interest or a
/// dividend has been worked out for that year or a later one, it is today, because those amounts are already settled.
/// </summary>
internal sealed class InterestDates(IBankingUnitOfWork unitOfWork)
{
    public async Task<DateTimeOffset> ForSavingsAsync(
        Guid savingsProductId, DateTimeOffset original, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var year = await YearOfAsync(original, cancellationToken).ConfigureAwait(false);
        var isSettled = await unitOfWork.SavingsInterestRunRepository
            .AnyAsync(
                run => run.SavingsProductId == savingsProductId && run.Year >= year && run.Status != SavingsInterestRunStatus.Cancelled,
                cancellationToken)
            .ConfigureAwait(false);

        return isSettled ? now : original;
    }

    public async Task<DateTimeOffset> ForSharesAsync(DateTimeOffset original, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var year = await YearOfAsync(original, cancellationToken).ConfigureAwait(false);
        var isSettled = await unitOfWork.DividendRunRepository
            .AnyAsync(run => run.Year >= year && run.Status != DividendRunStatus.Cancelled, cancellationToken)
            .ConfigureAwait(false);

        return isSettled ? now : original;
    }

    private async Task<int> YearOfAsync(DateTimeOffset moment, CancellationToken cancellationToken)
    {
        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return FinancialYear.Containing(KenyaTime.DateOf(moment), settings.FinancialYearEndMonth).Year;
    }
}
