using LS.Domain.Features.Banking.FOSA.Contracts.Repositories;
using LS.Domain.Features.Banking.Dividends.Contracts.Repositories;
using LS.Domain.Features.Banking.Deposits.Contracts.Repositories;
using LS.Domain.Features.Banking.Reversals.Contracts.Repositories;
using LS.Domain.Features.Banking.Savings.Contracts.Repositories;
using LS.Domain.Features.Banking.Settings.Contracts.Repositories;
using LS.Domain.Features.Banking.Shares.Contracts.Repositories;
using LS.Domain.Features.Banking.Contracts;
using LS.Persistence.Common;
using LS.Persistence.Features.Banking.DataContext;
using MediatR;
using LS.Domain.Features.Banking.GuarantorReservations.Contracts.Repositories;
using Microsoft.Extensions.Logging;

namespace LS.Persistence.Features.Banking;

internal sealed class BankingUnitOfWork(
    BankingDBContext context,
    IGuarantorReservationRepository guarantorReservationRepository,
    IGuarantorReservationReceiptRepository guarantorReservationReceiptRepository,
    IVaultTransferRepository vaultTransferRepository,
    IShareProductRepository shareProductRepository,
    IShareAccountRepository shareAccountRepository,
    IShareTransactionRepository shareTransactionRepository,
    ISavingsProductRepository savingsProductRepository,
    ISavingsAccountRepository savingsAccountRepository,
    ISavingsTransactionRepository savingsTransactionRepository,
    ISavingsInterestAccrualRepository savingsInterestAccrualRepository,
    ISavingsInterestRunRepository savingsInterestRunRepository,
    ISavingsInterestAllocationRepository savingsInterestAllocationRepository,
    IDividendRunRepository dividendRunRepository,
    IDividendAllocationRepository dividendAllocationRepository,
    IReserveTransferRepository reserveTransferRepository,
    IDepositProductRepository depositProductRepository,
    IDepositAccountRepository depositAccountRepository,
    IDepositTransactionRepository depositTransactionRepository,
    IFosaAccountRepository fosaAccountRepository,
    IFosaTransactionRepository fosaTransactionRepository,
    ITellerTillRepository tellerTillRepository,
    ITillBalancingRecordRepository tillBalancingRecordRepository,
    IVaultRepository vaultRepository,
    ICashMovementRepository cashMovementRepository,
    IBankingSettingsRepository bankingSettingsRepository,
    IBankingReversalRepository bankingReversalRepository,
    IPublisher publisher,
    ILogger<BankingUnitOfWork> logger
) : BaseUnitOfWork<BankingDBContext>(context, publisher, logger), IBankingUnitOfWork
{
    public IGuarantorReservationRepository GuarantorReservationRepository { get; } = guarantorReservationRepository;
    public IGuarantorReservationReceiptRepository GuarantorReservationReceiptRepository { get; } = guarantorReservationReceiptRepository;
    public IVaultTransferRepository VaultTransferRepository { get; } = vaultTransferRepository;

    public IShareProductRepository ShareProductRepository { get; } = shareProductRepository;
    public IShareAccountRepository ShareAccountRepository { get; } = shareAccountRepository;
    public IShareTransactionRepository ShareTransactionRepository { get; } = shareTransactionRepository;

    public ISavingsProductRepository SavingsProductRepository { get; } = savingsProductRepository;
    public ISavingsAccountRepository SavingsAccountRepository { get; } = savingsAccountRepository;
    public ISavingsTransactionRepository SavingsTransactionRepository { get; } = savingsTransactionRepository;
    public ISavingsInterestAccrualRepository SavingsInterestAccrualRepository { get; } = savingsInterestAccrualRepository;
    public ISavingsInterestRunRepository SavingsInterestRunRepository { get; } = savingsInterestRunRepository;
    public ISavingsInterestAllocationRepository SavingsInterestAllocationRepository { get; } = savingsInterestAllocationRepository;
    public IDividendRunRepository DividendRunRepository { get; } = dividendRunRepository;
    public IDividendAllocationRepository DividendAllocationRepository { get; } = dividendAllocationRepository;
    public IReserveTransferRepository ReserveTransferRepository { get; } = reserveTransferRepository;

    public IDepositProductRepository DepositProductRepository { get; } = depositProductRepository;
    public IDepositAccountRepository DepositAccountRepository { get; } = depositAccountRepository;
    public IDepositTransactionRepository DepositTransactionRepository { get; } = depositTransactionRepository;

    public IFosaAccountRepository FosaAccountRepository { get; } = fosaAccountRepository;
    public ITellerTillRepository TellerTillRepository { get; } = tellerTillRepository;
    public IVaultRepository VaultRepository { get; } = vaultRepository;
    public ICashMovementRepository CashMovementRepository { get; } = cashMovementRepository;
    public IBankingSettingsRepository BankingSettingsRepository { get; } = bankingSettingsRepository;
    public IBankingReversalRepository BankingReversalRepository { get; } = bankingReversalRepository;
    public ITillBalancingRecordRepository TillBalancingRecordRepository { get; } = tillBalancingRecordRepository;
    public IFosaTransactionRepository FosaTransactionRepository { get; } = fosaTransactionRepository;
}
