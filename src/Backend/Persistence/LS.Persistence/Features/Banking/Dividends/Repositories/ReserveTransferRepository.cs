using LS.Domain.Features.Banking.Dividends.Contracts.Repositories;
using LS.Domain.Features.Banking.Dividends.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Banking.DataContext;

namespace LS.Persistence.Features.Banking.Dividends.Repositories;

internal sealed class ReserveTransferRepository(BankingDBContext context)
    : Repository<ReserveTransfer>(context), IReserveTransferRepository;
