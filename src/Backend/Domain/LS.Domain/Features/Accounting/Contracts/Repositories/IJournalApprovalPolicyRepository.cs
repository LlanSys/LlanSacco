using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Accounting.Contracts.Repositories;

public interface IJournalApprovalPolicyRepository : IRepository<JournalApprovalPolicyVersion>
{
    /// <summary>The newest version with its bands, or null in a workspace that has not been given one yet.</summary>
    Task<JournalApprovalPolicyVersion?> GetCurrentAsync(CancellationToken cancellationToken);

    /// <summary>Every version with its bands, newest first.</summary>
    Task<IReadOnlyList<JournalApprovalPolicyVersion>> ListVersionsAsync(CancellationToken cancellationToken);
}
