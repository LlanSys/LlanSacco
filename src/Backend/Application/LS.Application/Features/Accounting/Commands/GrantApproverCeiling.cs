using System.Globalization;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>Lets a standard approver count as senior for journals up to an amount below the top band. Nobody grants one to themselves.</summary>
public sealed record GrantApproverCeilingCommand(GrantApproverCeilingRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class GrantApproverCeilingCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    IActorPermissions permissions,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<GrantApproverCeilingCommand, AppResponse<Guid>>
{
    private const string AlreadyHasOne = "This person already has a ceiling. Revoke it before granting another.";

    public async Task<AppResponse<Guid>> Handle(GrantApproverCeilingCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var userId = request.UserId.Trim();

        if (string.Equals(userId, actorProvider.ActorId, StringComparison.OrdinalIgnoreCase))
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("You cannot grant yourself a ceiling."));
        }

        if (await permissions.HasPermissionAsync(userId, JournalReviewer.SeniorPermission, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("This person is already a senior approver, so a ceiling would change nothing."));
        }

        if (!await permissions.HasPermissionAsync(userId, JournalReviewer.ApprovePermission, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("This person cannot approve journals, so they cannot have a ceiling."));
        }

        var now = clock.GetUtcNow();
        var policy = await unitOfWork.JournalApprovalPolicyRepository.GetCurrentAsync(cancellationToken).ConfigureAwait(false)
            ?? JournalApprovalPolicyVersion.CreateDefault(tenantProvider.TenantId, now, actorProvider.ActorId);

        if (policy.CeilingLimit is not { } limit)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("The policy has a single band, and ceilings never count in the top band."));
        }

        if (request.MaxAmount > limit)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule(
                string.Create(CultureInfo.InvariantCulture, $"A ceiling can be at most KES {limit:N2}, because it never counts in the top band.")));
        }

        if (await unitOfWork.ApproverCeilingRepository
            .AnyAsync(ceiling => ceiling.UserId == userId && ceiling.RevokedAt == null, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(AlreadyHasOne);
        }

        var granted = new ApproverCeiling
        {
            TenantId = tenantProvider.TenantId,
            UserId = userId,
            MaxAmount = request.MaxAmount,
            Reason = request.Reason.Trim(),
            EffectiveFrom = now,
            CreatedBy = actorProvider.ActorId
        };

        try
        {
            await unitOfWork.ApproverCeilingRepository.CreateAsync(granted, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(AlreadyHasOne);
        }

        return AppResponses.Success("Ceiling granted.", granted.Id);
    }
}
