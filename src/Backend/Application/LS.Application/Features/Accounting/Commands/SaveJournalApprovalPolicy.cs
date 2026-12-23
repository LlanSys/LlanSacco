using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// Adds the next version of the journal approval policy. It applies at once to journals submitted from then on; journals
/// already submitted keep the rules they were submitted under.
/// </summary>
public sealed record SaveJournalApprovalPolicyCommand(SaveJournalApprovalPolicyRequest Request) : IRequest<AppResponse<int>>, INoCacheInvalidation;

internal sealed class SaveJournalApprovalPolicyCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<SaveJournalApprovalPolicyCommand, AppResponse<int>>
{
    private const string ChangedMeanwhile = "Someone else changed the approval policy. Reload it and try again.";

    public async Task<AppResponse<int>> Handle(SaveJournalApprovalPolicyCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var current = await unitOfWork.JournalApprovalPolicyRepository.GetCurrentAsync(cancellationToken).ConfigureAwait(false);

        if (request.BasedOnVersion != (current?.Version ?? 0))
        {
            return AppResponses.Conflict<int>(ChangedMeanwhile);
        }

        var version = JournalApprovalPolicyVersion.Create(
            tenantProvider.TenantId,
            request.BasedOnVersion + 1,
            clock.GetUtcNow(),
            request.Reason.Trim(),
            request.BranchScoped,
            [.. request.Bands.Select(band => (band.UpTo, band.RequiredApprovals, band.RequiredSeniorApprovals))],
            actorProvider.ActorId);

        try
        {
            await unitOfWork.JournalApprovalPolicyRepository.CreateAsync(version, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<int>(ChangedMeanwhile);
        }

        return AppResponses.Success("Approval policy saved.", version.Version);
    }
}
