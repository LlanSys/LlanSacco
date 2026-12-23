using LS.Domain.Features.Accounting.Contracts.Repositories;
using LS.Domain.Features.Accounting.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Accounting.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Persistence.Features.Accounting.Repositories;

public sealed class JournalApprovalPolicyRepository(AccountingDBContext context)
    : Repository<JournalApprovalPolicyVersion>(context), IJournalApprovalPolicyRepository
{
    private readonly AccountingDBContext _context = context;

    private IQueryable<JournalApprovalPolicyVersion> NewestFirst =>
        _context.Set<JournalApprovalPolicyVersion>().AsNoTracking().Include(policy => policy.Bands).OrderByDescending(policy => policy.Version);

    public Task<JournalApprovalPolicyVersion?> GetCurrentAsync(CancellationToken cancellationToken) =>
        NewestFirst.FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<JournalApprovalPolicyVersion>> ListVersionsAsync(CancellationToken cancellationToken) =>
        await NewestFirst.ToListAsync(cancellationToken).ConfigureAwait(false);
}
