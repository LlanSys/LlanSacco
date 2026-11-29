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

public class LoanDisbursedIntegrationEventHandler(
    IAccountingUnitOfWork unitOfWork,
    ILedgerService ledgerService,
    ILogger<LoanDisbursedIntegrationEventHandler> logger, BackgroundExecutionContext executionContext)
    : AccountingEventHandlerBase<LoanDisbursedIntegrationEvent>(unitOfWork, ledgerService, logger, executionContext)
{
    protected override string GetTransactionTypeCode(LoanDisbursedIntegrationEvent evt) => "LOAN_DISBURSEMENT";
    protected override string GetReferenceNumber(LoanDisbursedIntegrationEvent evt) => evt.LoanNumber;
    protected override string GetDescription(LoanDisbursedIntegrationEvent evt) => $"Loan Disbursement for Application {evt.LoanApplicationId}";
    protected override Guid GetTenantId(LoanDisbursedIntegrationEvent evt) => evt.TenantId;
    protected override Guid GetSourceEventId(LoanDisbursedIntegrationEvent evt) => evt.EventId;

    protected override async Task<IEnumerable<CreateJournalEntryRequest>> CreateJournalEntriesAsync(LoanDisbursedIntegrationEvent evt, TransactionTypeGlMapping mapping)
    {
        var product = mapping.DebitSideSource == GlMappingSources.ProductAccount || mapping.CreditSideSource == GlMappingSources.ProductAccount
            ? await ResolveProductAccountsAsync(LedgerAccountSubjects.LoanProduct, evt.LoanProductId).ConfigureAwait(false)
            : null;
        var channel = await ResolvePaymentChannelAsync(evt.PaymentChannelGlAccountId).ConfigureAwait(false);
        var entries = new List<CreateJournalEntryRequest>();

        var debitAccountId = ResolveAccountId(mapping.DebitSideSource, mapping.DebitExplicitGlAccountId, channel, product?.ControlGlAccountId);
        entries.Add(new CreateJournalEntryRequest { AccountId = debitAccountId, Debit = evt.Amount, Credit = 0, Description = "Loan principal disbursed", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });

        var creditAccountId = ResolveAccountId(mapping.CreditSideSource, mapping.CreditExplicitGlAccountId, channel, product?.ControlGlAccountId);
        entries.Add(new CreateJournalEntryRequest { AccountId = creditAccountId, Debit = 0, Credit = evt.Amount - evt.FeeComponent, Description = "Loan proceeds paid out", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });

        if (evt.FeeComponent > 0)
        {
            // A fee deducted from the proceeds is income; principal still reflects the full amount lent.
            var feeAccountId = ResolveAccountId(mapping.FeeSideSource, mapping.FeeExplicitGlAccountId, channel, product?.ControlGlAccountId);
            entries.Add(new CreateJournalEntryRequest { AccountId = feeAccountId, Debit = 0, Credit = evt.FeeComponent, Description = "Loan fee deducted at disbursement", BranchId = evt.BranchId, CostCenterId = evt.CostCenterId });
        }

        return entries;
    }

}
