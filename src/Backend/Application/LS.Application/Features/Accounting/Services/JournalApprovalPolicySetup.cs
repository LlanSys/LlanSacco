using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.Services;

/// <summary>Gives a workspace without a journal approval policy the starting one. A workspace that has one is left alone.</summary>
public sealed class JournalApprovalPolicySetup(
    IAccountingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IWorkspaceSetup
{
    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (await unitOfWork.JournalApprovalPolicyRepository.AnyAsync(policy => policy.TenantId == tenantId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        await unitOfWork.JournalApprovalPolicyRepository
            .CreateAsync(JournalApprovalPolicyVersion.CreateDefault(tenantId, clock.GetUtcNow(), actorProvider.ActorId), cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            // Another run, or someone saving a policy, was first; the workspace already has what it needs.
        }
    }
}
