using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.CheckOff.Ledger;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>Asks for a payment recorded by mistake to be reversed. The employer owes the amount again once someone else approves it.</summary>
public sealed record RequestEmployerPaymentReversalCommand(Guid PaymentId, string Reason) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RequestEmployerPaymentReversalCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    IPostedJournals postedJournals,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<RequestEmployerPaymentReversalCommand, AppResponse<Guid>>
{
    private const string AlreadyRequested = "A reversal of this payment is already waiting for approval.";

    public async Task<AppResponse<Guid>> Handle(RequestEmployerPaymentReversalCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var payment = await unitOfWork.EmployerPaymentRepository
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Id == command.PaymentId, cancellationToken)
            .ConfigureAwait(false);

        if (payment is null)
        {
            return AppResponses.NotFound<Guid>("Payment not found.");
        }

        if (await EmployerJournals.FindReversalProblemAsync(payment, postedJournals, cancellationToken).ConfigureAwait(false) is { } problem)
        {
            return AppResponses.Failure<Guid>(problem);
        }

        if (await unitOfWork.CheckoffReversalRepository
            .AnyAsync(r => r.TenantId == tenantId && r.EmployerPaymentId == payment.Id && r.Status == CheckoffReversalStatus.Pending, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(AlreadyRequested);
        }

        var reversal = new CheckoffReversal
        {
            TenantId = tenantId,
            EmployerId = payment.EmployerId,
            EmployerPaymentId = payment.Id,
            Amount = payment.Amount,
            Reason = command.Reason.Trim(),
            CreatedBy = actorProvider.ActorId
        };

        try
        {
            await unitOfWork.CheckoffReversalRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(AlreadyRequested);
        }

        return AppResponses.Success("Reversal requested. Someone else must approve it.", reversal.Id);
    }
}
