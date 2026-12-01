using LS.Domain.Features.Cutover.Contracts;
using LS.Domain.Features.Cutover.Contracts.Repositories;
using LS.Persistence.Common;
using LS.Persistence.Features.Cutover.DataContext;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Persistence.Features.Cutover;

public class CutoverUnitOfWork(
    CutoverDBContext context,
    IOpeningBalanceBatchRepository openingBalanceBatchRepository,
    IOpeningBalanceRowRepository openingBalanceRowRepository,
    IPublisher publisher,
    ILogger<CutoverUnitOfWork> logger)
    : BaseUnitOfWork<CutoverDBContext>(context, publisher, logger), ICutoverUnitOfWork
{
    public IOpeningBalanceBatchRepository OpeningBalanceBatchRepository { get; } = openingBalanceBatchRepository;
    public IOpeningBalanceRowRepository OpeningBalanceRowRepository { get; } = openingBalanceRowRepository;
}
