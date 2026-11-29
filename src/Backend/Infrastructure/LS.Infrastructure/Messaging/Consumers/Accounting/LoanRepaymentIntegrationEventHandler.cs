using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Domain.Features.Accounting.Contracts;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.Domain.Features.Accounting.Entities;
using LS.Application.Features.Loans.IntegrationEvents;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LS.Infrastructure.Messaging.Consumers.Accounting;

public class LoanRepaymentIntegrationEventHandler(
    IAccountingUnitOfWork unitOfWork,
    ILedgerService ledgerService,
    ILogger<LoanRepaymentIntegrationEventHandler> logger, BackgroundExecutionContext executionContext)
    : AccountingEventHandlerBase<LoanRepaymentIntegrationEvent>(unitOfWork, ledgerService, logger, executionContext)
{
    protected override string GetTransactionTypeCode(LoanRepaymentIntegrationEvent evt) => "LOAN_REPAYMENT";
    protected override string GetReferenceNumber(LoanRepaymentIntegrationEvent evt) => evt.ReceiptNumber;
    protected override string GetDescription(LoanRepaymentIntegrationEvent evt) => $"Loan Repayment for Application {evt.LoanApplicationId}";
    protected override Guid GetTenantId(LoanRepaymentIntegrationEvent evt) => evt.TenantId;
    protected override Guid GetSourceEventId(LoanRepaymentIntegrationEvent evt) => evt.EventId;

    protected override async Task<IEnumerable<CreateJournalEntryRequest>> CreateJournalEntriesAsync(LoanRepaymentIntegrationEvent evt, TransactionTypeGlMapping mapping)
    {
        var product = mapping.DebitSideSource == GlMappingSources.ProductAccount || mapping.CreditSideSource == GlMappingSources.ProductAccount
            ? await ResolveProductAccountsAsync(LedgerAccountSubjects.LoanProduct, evt.LoanProductId).ConfigureAwait(false)
            : null;
        var channel = await ResolvePaymentChannelAsync(evt.PaymentChannelGlAccountId).ConfigureAwait(false);
        var entries = new List<CreateJournalEntryRequest>();

        var debitAccountId = ResolveAccountId(mapping.DebitSideSource, mapping.DebitExplicitGlAccountId, channel, product?.ControlGlAccountId);
        entries.Add(new CreateJournalEntryRequest { AccountId = debitAccountId, Debit = evt.Amount, Credit = 0, Description = "Loan repayment received", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });

        var principalAccountId = ResolveAccountId(mapping.CreditSideSource, mapping.CreditExplicitGlAccountId, channel, product?.ControlGlAccountId);
        if (evt.PrincipalComponent > 0)
        {
            entries.Add(new CreateJournalEntryRequest { AccountId = principalAccountId, Debit = 0, Credit = evt.PrincipalComponent, Description = "Loan principal repaid", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });
        }

        if (evt.InterestComponent > 0)
        {
            // Interest is income, never a reduction of the loan control account.
            var interestAccountId = RequireAccount(product?.InterestGlAccountId, "The loan product interest income account is not mapped.");
            entries.Add(new CreateJournalEntryRequest { AccountId = interestAccountId, Debit = 0, Credit = evt.InterestComponent, Description = "Loan interest received", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });
        }

        if (evt.PenaltyComponent > 0)
        {
            var penaltyAccountId = ResolveAccountId(mapping.FeeSideSource, mapping.FeeExplicitGlAccountId, channel, product?.ControlGlAccountId);
            entries.Add(new CreateJournalEntryRequest { AccountId = penaltyAccountId, Debit = 0, Credit = evt.PenaltyComponent, Description = "Loan penalty received", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });
        }

        return entries;
    }

}
