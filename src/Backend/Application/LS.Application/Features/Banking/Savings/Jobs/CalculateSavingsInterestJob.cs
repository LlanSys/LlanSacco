using LS.Application.Contracts.Interfaces.Common;
using System.Collections.ObjectModel;
using LS.Application.Features.Banking.Logging;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Features.Banking.Savings.Events;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.Banking.Savings.Jobs;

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
            throw new LS.Domain.Shared.Exceptions.TenantNotResolvedException();
        }

        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var accrualDate = DateOnly.FromDateTime(now.UtcDateTime);
        var processed = 0;

        while (true)
        {
            var count = await unitOfWork.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    var products = await unitOfWork.SavingsProductRepository.ListAsync(q => q.Where(p => p.TenantId == tenantId && p.IsActive && p.InterestRate > 0), cancellationToken);
                    var productIds = products.Select(p => p.Id).ToArray();
                    var byId = products.ToDictionary(p => p.Id);
                    var accounts = await unitOfWork.SavingsAccountRepository.ListAsync(
                    q => q.Where(a => a.TenantId == tenantId && a.IsActive
                            && productIds.Contains(a.SavingsProductId) && (a.LastInterestAccruedOn == null || a.LastInterestAccruedOn < accrualDate))
                        .OrderBy(a => a.Id)
                        .Take(200),
                    cancellationToken);

                    var interestByProduct = new Dictionary<Guid, decimal>();

                    foreach (var account in accounts)
                    {
                        var product = byId[account.SavingsProductId];
                        var availableBalance = account.GetAvailableBalance(product.MinimumBalance);
                        var interest = Math.Round(Math.Max(0, availableBalance) * (product.InterestRate / 100m) / 365m, 2);
                        account.LastInterestAccruedOn = accrualDate;

                        if (interest <= 0)
                        {
                            continue;
                        }

                        account.Balance += interest;
                        interestByProduct[product.Id] = interestByProduct.GetValueOrDefault(product.Id) + interest;
                        var transaction = SavingsTransaction.Create(
                        account.Id,
                        SavingsTransactionType.Interest,
                        interest,
                            $"Daily interest for {accrualDate:yyyy-MM-dd}",
                        $"INT:{account.Id:N}:{accrualDate:yyyyMMdd}",
                        ICurrentActorProvider.SystemActor);

                        await unitOfWork.SavingsTransactionRepository.CreateAsync(transaction, cancellationToken);
                        await publisher.PublishAsync(new SavingsInterestAppliedIntegrationEvent(account.MemberId, account.Id, product.Id, interest) { TenantId = tenantId, TransactionId = transaction.Id, OccurredAt = transaction.CreatedAt }, cancellationToken);
                    }

                    foreach (var (productId, total) in interestByProduct)
                    {
                        await publisher.PublishAsync(
                            SavingsJournals.Interest(tenantId, byId[productId], Guid.CreateVersion7(), accrualDate, total, now),
                            cancellationToken);
                    }
                    await unitOfWork.SavingsAccountRepository.UpdateRangeAsync(new Collection<SavingsAccount>(accounts), cancellationToken);
                    return accounts.Count;
                },
                cancellationToken: cancellationToken);

            processed += count;

            if (count < 200)
            {
                break;
            }
        }
        BankingInterestLogDefinitions.Completed(logger, "Savings accrual", processed);
    }
}
