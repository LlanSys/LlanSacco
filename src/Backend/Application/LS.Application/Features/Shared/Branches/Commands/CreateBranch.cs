using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Mappings;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

// Branch lists are read fresh (uncached), so nothing needs invalidating.
public sealed record CreateBranchCommand(SaveBranchRequest Request)
    : IRequest<AppResponse<BranchResponse>>, INoCacheInvalidation;

internal sealed class CreateBranchCommandHandler(
    ISharedUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<CreateBranchCommand, AppResponse<BranchResponse>>
{
    public async Task<AppResponse<BranchResponse>> Handle(CreateBranchCommand request, CancellationToken cancellationToken)
    {
        var code = Branch.NormalizeCode(request.Request.Code);

        if (await unitOfWork.BranchRepository.AnyAsync(branch => branch.Code == code, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Conflict<BranchResponse>($"A branch with code '{code}' already exists.");
        }

        // The head office comes from workspace setup; a new branch is never the head office until made so.
        var branch = Branch.Create(tenantProvider.TenantId, code, request.Request.Name, isHeadOffice: false, actorProvider.ActorId);
        await unitOfWork.BranchRepository.CreateAsync(branch, cancellationToken).ConfigureAwait(false);

        try
        {
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<BranchResponse>($"A branch with code '{code}' already exists.");
        }

        return AppResponses.Success("Branch created.", branch.ToResponse());
    }
}
