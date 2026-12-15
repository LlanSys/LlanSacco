using LS.Domain.Features.Shared.Branches.Contracts.Repositories;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Shared.DataContext;

namespace LS.Persistence.Features.Shared.Branches.Repositories;

public sealed class BranchRepository(SharedDBContext dbContext) : Repository<Branch>(dbContext), IBranchRepository
{
}
