using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Contracts.Repositories;
using LS.Persistence.Common;
using LS.Persistence.Features.Accounting.DataContext;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Persistence.Features.Accounting;

public class AccountingUnitOfWork(AccountingDBContext context,
    IAccountRepository accountRepository,
    IJournalRepository journalRepository,
    IJournalApprovalRepository journalApprovalRepository,
    IJournalApprovalPolicyRepository journalApprovalPolicyRepository,
    IApproverCeilingRepository approverCeilingRepository,
    ILedgerAccountMappingRepository ledgerAccountMappingRepository,
    ILedgerLockRepository ledgerLockRepository,
    IAccountingIntegrationErrorRepository accountingIntegrationErrorRepository,
    IPublisher publisher,
    ILogger<AccountingUnitOfWork> logger) : BaseUnitOfWork<AccountingDBContext>(context, publisher, logger), IAccountingUnitOfWork
{
    public IAccountRepository AccountRepository { get; } = accountRepository;
    public IJournalRepository JournalRepository { get; } = journalRepository;
    public IJournalApprovalRepository JournalApprovalRepository { get; } = journalApprovalRepository;
    public IJournalApprovalPolicyRepository JournalApprovalPolicyRepository { get; } = journalApprovalPolicyRepository;
    public IApproverCeilingRepository ApproverCeilingRepository { get; } = approverCeilingRepository;
    public ILedgerAccountMappingRepository LedgerAccountMappingRepository { get; } = ledgerAccountMappingRepository;
    public ILedgerLockRepository LedgerLockRepository { get; } = ledgerLockRepository;
    public IAccountingIntegrationErrorRepository AccountingIntegrationErrorRepository { get; } = accountingIntegrationErrorRepository;
}
