using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Shared.Branches;

/// <summary>
/// Gives a workspace with no branches its head office. A workspace that already has branches is left alone, so a SACCO's
/// own branch list is never changed.
/// </summary>
public sealed class BranchesSetup(
    ISharedUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IWorkspaceSetup
{
    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (await unitOfWork.BranchRepository.AnyAsync(branch => branch.TenantId == tenantId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        await unitOfWork.BranchRepository.CreateAsync(
            Branch.Create(tenantId, Branch.HeadOfficeCode, Branch.HeadOfficeName, isHeadOffice: true, actorProvider.ActorId),
            cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            // Another run created the head office first; the workspace already has what it needs.
        }
    }
}
