using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Membership.Dtos;
using MediatR;

namespace LS.Application.Features.Membership.Commands;

/// <summary>Changes the tax on interest and dividends worked out from now on. Amounts already prepared stay as they are.</summary>
public sealed record SetMemberTaxResidencyCommand(Guid MemberId, SetMemberTaxResidencyRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class SetMemberTaxResidencyCommandHandler(
    IMembershipUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider timeProvider) : IRequestHandler<SetMemberTaxResidencyCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(SetMemberTaxResidencyCommand command, CancellationToken cancellationToken)
    {
        var member = await unitOfWork.MemberRepository.FindByIdAsync(command.MemberId, cancellationToken).ConfigureAwait(false);

        if (member is null)
        {
            return AppResponses.NotFound<bool>("Member not found.");
        }

        member.IsNonResident = command.Request.IsNonResident;
        member.UpdatedBy = actorProvider.ActorId;
        member.UpdatedAt = timeProvider.GetUtcNow();
        await unitOfWork.MemberRepository.UpdateAsync(member, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Tax residency saved.", true);
    }
}
