using LS.Domain.Features.Cutover.Contracts.Repositories;
using LS.Domain.Features.Cutover.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Cutover.DataContext;

namespace LS.Persistence.Features.Cutover.Repositories;

public class OpeningBalanceBatchRepository(CutoverDBContext context) : Repository<OpeningBalanceBatch>(context), IOpeningBalanceBatchRepository;
