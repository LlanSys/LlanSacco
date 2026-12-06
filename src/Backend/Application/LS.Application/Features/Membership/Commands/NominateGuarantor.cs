using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Membership.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Membership.Commands;

public record NominateGuarantorCommand(NominateGuarantorRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal partial class NominateGuarantorCommandHandler(
    IMembershipUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    ICurrentMemberResolver currentMember,
    ILogger<NominateGuarantorCommandHandler> logger) : IRequestHandler<NominateGuarantorCommand, AppResponse<Guid>>
{
    private readonly IMembershipUnitOfWork _unitOfWork = unitOfWork;
    private readonly ICurrentTenantProvider _tenantProvider = tenantProvider;
    private readonly ILogger<NominateGuarantorCommandHandler> _logger = logger;
    private readonly ICurrentActorProvider _actorProvider = actorProvider;

    public async Task<AppResponse<Guid>> Handle(NominateGuarantorCommand request, CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            LogTenantMissing(_logger);
            return AppResponses.Failure<Guid>(AppError.Unexpected());
        }

        var memberId = request.Request.MemberId;
        var nominatedId = request.Request.NominatedGuarantorMemberId;

        if (memberId == nominatedId)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("A member cannot guarantee themselves."));
        }

        if (await currentMember.FindActiveMemberIdAsync(cancellationToken).ConfigureAwait(false) != memberId)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("You can only nominate a guarantor for your own membership."));
        }

        var nominated = await _unitOfWork.MemberRepository.FindByIdAsync(nominatedId, cancellationToken).ConfigureAwait(false);

        if (nominated == null)
        {
            return AppResponses.Failure<Guid>(AppError.NotFound("Nominated Guarantor not found."));
        }

        var createdBy = _actorProvider.ActorId;

        var guarantorRequest = GuarantorRequest.Create(
            tenantId,
            memberId,
            nominatedId,
            request.Request.AmountToGuarantee,
            createdBy);

        await _unitOfWork.GuarantorRequestRepository.CreateAsync(guarantorRequest, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        LogNominationCreated(_logger, memberId, nominatedId);

        return AppResponses.Success(guarantorRequest.Id);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "TenantId not resolved for NominateGuarantorCommand.")]
    private static partial void LogTenantMissing(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Guarantor request created for Member {MemberId} to nominate {NominatedId}")]
    private static partial void LogNominationCreated(ILogger logger, Guid memberId, Guid nominatedId);
}
