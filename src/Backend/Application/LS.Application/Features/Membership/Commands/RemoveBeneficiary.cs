using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Membership.Commands;

public record RemoveBeneficiaryCommand(Guid MemberId, Guid BeneficiaryId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal class RemoveBeneficiaryCommandHandler(
    IMembershipUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider) : IRequestHandler<RemoveBeneficiaryCommand, AppResponse<bool>>
{
    private readonly IMembershipUnitOfWork _unitOfWork = unitOfWork;
    private readonly ICurrentActorProvider _actorProvider = actorProvider;

    public async Task<AppResponse<bool>> Handle(RemoveBeneficiaryCommand request, CancellationToken cancellationToken)
    {
        var beneficiary = await _unitOfWork.BeneficiaryRepository.FindByIdAsync(request.BeneficiaryId, cancellationToken);

        if (beneficiary == null || beneficiary.MemberId != request.MemberId)
        {
            return AppResponses.Failure<bool>(AppError.NotFound("Beneficiary not found."));
        }

        beneficiary.MarkAsDeleted(_actorProvider.ActorId);
        await _unitOfWork.BeneficiaryRepository.UpdateAsync(beneficiary, cancellationToken);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return AppResponses.Success(true);
    }
}
