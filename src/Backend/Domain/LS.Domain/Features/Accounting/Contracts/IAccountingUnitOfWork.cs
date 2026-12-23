using LS.Domain.Features.Accounting.Contracts.Repositories;
using LS.Domain.Shared.Contracts;

namespace LS.Domain.Features.Accounting.Contracts;

public interface IAccountingUnitOfWork : ITransactionalUnitOfWork
{
    IAccountRepository AccountRepository { get; }
    IJournalRepository JournalRepository { get; }
    IJournalApprovalRepository JournalApprovalRepository { get; }
    IJournalApprovalPolicyRepository JournalApprovalPolicyRepository { get; }
    IApproverCeilingRepository ApproverCeilingRepository { get; }
    ILedgerAccountMappingRepository LedgerAccountMappingRepository { get; }
    ILedgerLockRepository LedgerLockRepository { get; }
    IAccountingIntegrationErrorRepository AccountingIntegrationErrorRepository { get; }
}
