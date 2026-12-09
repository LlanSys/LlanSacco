using System.Collections.ObjectModel;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Logging;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Shared.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.Banking.Deposits.Jobs;

public class ProcessDepositMaturitiesJob(
    IBankingUnitOfWork unitOfWork,
    ILogger<ProcessDepositMaturitiesJob> logger,
    ICurrentTenantProvider tenantProvider,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    IMemberDirectory members,
    TimeProvider? timeProvider = null)
{
    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            throw new LS.Domain.Shared.Exceptions.TenantNotResolvedException();
        }

        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken);
        var nonResidents = await members.GetNonResidentsAsync(tenantId, cancellationToken);
        var processed = 0;

        while (true)
        {
            var count = await unitOfWork.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    var accounts = await unitOfWork.DepositAccountRepository.ListAsync(
                        q => q.Where(a => a.TenantId == tenantId && a.IsActive
                            && a.MaturityDate <= now && a.AccruedInterest > 0)
                            .OrderBy(a => a.Id)
                            .Take(200),
                        cancellationToken);

                    var productIds = accounts.Select(a => a.DepositProductId).Distinct().ToArray();
                    var products = await unitOfWork.DepositProductRepository.ListAsync(
                        q => q.Where(p => p.TenantId == tenantId && productIds.Contains(p.Id)), cancellationToken);

                    var rates = products.ToDictionary(p => p.Id, p => p.InterestRate);
                    var earned = new Dictionary<Guid, decimal>();
                    var paid = new Dictionary<Guid, (decimal Interest, decimal Tax)>();

                    foreach (var account in accounts)
                    {
                        var productId = account.DepositProductId;
                        account.AccrueInterest(rates[productId], DateOnly.FromDateTime(now.UtcDateTime)); // days the daily job missed
                        earned[productId] = earned.GetValueOrDefault(productId) + account.TakeUnpostedInterest();
                        var interest = account.InterestInLedger;
                        account.AccruedInterest = 0;
                        account.InterestInLedger = 0;

                        if (interest == 0)
                        {
                            continue;
                        }

                        account.Balance += interest;
                        var taxRate = nonResidents.Contains(account.MemberId) ? settings.NonResidentInterestTaxRate : settings.InterestTaxRate;
                        var tax = Math.Round(interest * taxRate / 100m, 2);
                        var (interestSoFar, taxSoFar) = paid.GetValueOrDefault(productId);
                        paid[productId] = (interestSoFar + interest, taxSoFar + tax);
                        await unitOfWork.DepositTransactionRepository.CreateAsync(
                            DepositTransaction.Create(
                                account.Id,
                                DepositTransactionType.InterestAccrual,
                                interest,
                                account.Balance,
                                "Maturity Interest Capitalization",
                                ICurrentActorProvider.SystemActor),
                            cancellationToken);

                        if (tax > 0)
                        {
                            account.Balance -= tax;
                            await unitOfWork.DepositTransactionRepository.CreateAsync(
                                DepositTransaction.Create(
                                    account.Id,
                                    DepositTransactionType.WithholdingTax,
                                    tax,
                                    account.Balance,
                                    $"Withholding tax at {taxRate:0.##}%",
                                    ICurrentActorProvider.SystemActor),
                                cancellationToken);
                        }
                    }

                    foreach (var (productId, change) in earned.Where(e => e.Value != 0))
                    {
                        await publisher.PublishAsync(DepositJournals.InterestChanged(tenantId, productId, change, now), cancellationToken);
                    }

                    foreach (var (productId, (interest, tax)) in paid)
                    {
                        await publisher.PublishAsync(DepositJournals.InterestPaid(tenantId, productId, interest, tax, now), cancellationToken);
                    }

                    await unitOfWork.DepositAccountRepository.UpdateRangeAsync(new Collection<DepositAccount>(accounts), cancellationToken);
                    return accounts.Count;
                },
                cancellationToken: cancellationToken);

            processed += count;

            if (count < 200)
            {
                break;
            }
        }
        BankingInterestLogDefinitions.Completed(logger, "Deposit maturity", processed);
    }
}
