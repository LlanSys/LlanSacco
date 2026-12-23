using LS.Domain.Features.Banking.FOSA.Contracts.Repositories;
using LS.Domain.Features.Banking.Dividends.Contracts.Repositories;
using LS.Domain.Features.Banking.Deposits.Contracts.Repositories;
using LS.Domain.Features.Banking.Reversals.Contracts.Repositories;
using LS.Domain.Features.Banking.Savings.Contracts.Repositories;
using LS.Domain.Features.Banking.Settings.Contracts.Repositories;
using LS.Domain.Features.Banking.Shares.Contracts.Repositories;
using LS.Domain.Shared.Contracts;
using LS.Domain.Features.Banking.GuarantorReservations.Contracts.Repositories;


namespace LS.Domain.Features.Banking.Contracts;

public interface IBankingUnitOfWork : ITransactionalUnitOfWork
{
    IGuarantorReservationRepository GuarantorReservationRepository { get; }
    IGuarantorReservationReceiptRepository GuarantorReservationReceiptRepository { get; }
    IShareProductRepository ShareProductRepository { get; }
    IShareAccountRepository ShareAccountRepository { get; }
    IShareTransactionRepository ShareTransactionRepository { get; }

    ISavingsProductRepository SavingsProductRepository { get; }
    ISavingsAccountRepository SavingsAccountRepository { get; }
    ISavingsTransactionRepository SavingsTransactionRepository { get; }
    ISavingsInterestAccrualRepository SavingsInterestAccrualRepository { get; }
    ISavingsInterestRunRepository SavingsInterestRunRepository { get; }
    ISavingsInterestAllocationRepository SavingsInterestAllocationRepository { get; }

    IDividendRunRepository DividendRunRepository { get; }
    IDividendAllocationRepository DividendAllocationRepository { get; }
    IReserveTransferRepository ReserveTransferRepository { get; }

    IDepositProductRepository DepositProductRepository { get; }
    IDepositAccountRepository DepositAccountRepository { get; }
    IDepositTransactionRepository DepositTransactionRepository { get; }

    IFosaAccountRepository FosaAccountRepository { get; }
    ITellerTillRepository TellerTillRepository { get; }
    IVaultRepository VaultRepository { get; }
    ITillBalancingRecordRepository TillBalancingRecordRepository { get; }
    IFosaTransactionRepository FosaTransactionRepository { get; }
    IVaultTransferRepository VaultTransferRepository { get; }
    ICashMovementRepository CashMovementRepository { get; }

    IBankingSettingsRepository BankingSettingsRepository { get; }
    IBankingReversalRepository BankingReversalRepository { get; }
}
