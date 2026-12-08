using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Logging;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Exceptions;
using LS.Domain.Shared.ValueObjects;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.Banking.Savings.Jobs;

/// <summary>
/// Records each finished day's estimated interest cost per product, including any days missed since the last run. Members are
/// paid yearly, through a <see cref="SavingsInterestRun"/>.
/// </summary>
public class CalculateSavingsInterestJob(
    IBankingUnitOfWork unitOfWork,
    ILogger<CalculateSavingsInterestJob> logger,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider,
    TimeProvider? timeProvider = null)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            throw new TenantNotResolvedException();
        }

        var yesterday = SavingsInterestMath.KenyaDate((timeProvider ?? TimeProvider.System).GetUtcNow()).AddDays(-1);
        var products = await unitOfWork.SavingsProductRepository.ListAsync(
            q => q.Where(p => p.TenantId == tenantId && p.IsActive && p.InterestRate > 0),
            cancellationToken)
            .ConfigureAwait(false);

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var recorded = 0;

        foreach (var product in products)
        {
            var last = await unitOfWork.SavingsInterestAccrualRepository.FirstOrDefaultAsync(
                q => q.Where(a => a.TenantId == tenantId && a.SavingsProductId == product.Id)
                    .OrderByDescending(a => a.AccruedOn)
                    .Select(a => (DateOnly?)a.AccruedOn),
                cancellationToken)
                .ConfigureAwait(false);

            // An approved year already has its exact interest, so a late estimate would count twice.
            var settledYears = await unitOfWork.SavingsInterestRunRepository.ListAsync(
                q => q.Where(r => r.TenantId == tenantId && r.SavingsProductId == product.Id
                    && (r.Status == SavingsInterestRunStatus.Approved || r.Status == SavingsInterestRunStatus.Paid))
                    .Select(r => r.Year),
                cancellationToken)
                .ConfigureAwait(false);

            for (var date = last?.AddDays(1) ?? yesterday; date <= yesterday; date = date.AddDays(1))
            {
                var year = FinancialYear.Containing(date, settings.FinancialYearEndMonth);

                if (!settledYears.Contains(year.Year))
                {
                    await RecordAsync(tenantId, product, date, year.Days, cancellationToken).ConfigureAwait(false);
                    recorded++;
                }
            }
        }

        BankingInterestLogDefinitions.Completed(logger, "Savings accrual", recorded);
    }

    private Task<bool> RecordAsync(Guid tenantId, SavingsProduct product, DateOnly date, int daysInYear, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var balance = await unitOfWork.SavingsTransactionRepository
                    .GetProductBalanceAsync(product.Id, SavingsInterestMath.EndOfDay(date), cancellationToken)
                    .ConfigureAwait(false);

                var accrual = new SavingsInterestAccrual
                {
                    TenantId = tenantId,
                    SavingsProductId = product.Id,
                    AccruedOn = date,
                    ClosingBalance = balance,
                    Rate = product.InterestRate,
                    Amount = Math.Max(0, SavingsInterestMath.Daily(balance, product.InterestRate, daysInYear)),
                    CreatedBy = ICurrentActorProvider.SystemActor
                };

                await unitOfWork.SavingsInterestAccrualRepository.CreateAsync(accrual, cancellationToken).ConfigureAwait(false);

                if (accrual.Amount > 0)
                {
                    await publisher.PublishAsync(SavingsJournals.InterestAccrued(tenantId, product, accrual), cancellationToken)
                        .ConfigureAwait(false);
                }

                return true;
            },
            cancellationToken: cancellationToken);
}
