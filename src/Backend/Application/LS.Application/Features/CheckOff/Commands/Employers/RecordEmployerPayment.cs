using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.CheckOff.Ledger;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Employers;

/// <summary>Records money an employer paid over, which lowers what it owes. The payment and its journal request commit together.</summary>
public sealed record RecordEmployerPaymentCommand(Guid EmployerId, EmployerPaymentRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RecordEmployerPaymentCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    IContextEventPublisher<ICheckOffUnitOfWork> publisher,
    ILedgerLocks ledgerLocks,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<RecordEmployerPaymentCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RecordEmployerPaymentCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var employer = await unitOfWork.EmployerRepository
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.Id == command.EmployerId, cancellationToken)
            .ConfigureAwait(false);

        if (employer is null)
        {
            return AppResponses.NotFound<Guid>("Employer not found.");
        }

        var request = command.Request;
        var now = clock.GetUtcNow();

        if (request.PaidOn > DateOnly.FromDateTime(now.ToKenyaTime().DateTime))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("The payment date cannot be in the future."));
        }

        if (await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is { } lockedThrough && request.PaidOn <= lockedThrough)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("That financial year is locked. Use a date in the open year."));
        }

        var reference = request.Reference.Trim();
        var alreadyRecorded = $"Payment {reference} from {employer.Name} is already recorded.";

        if (await unitOfWork.EmployerPaymentRepository
            .AnyAsync(p => p.TenantId == tenantId && p.EmployerId == employer.Id && p.Reference == reference && p.ReversedAt == null, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>(alreadyRecorded);
        }

        var payment = new EmployerPayment
        {
            TenantId = tenantId,
            EmployerId = employer.Id,
            Amount = request.Amount,
            PaidOn = request.PaidOn,
            Reference = reference,
            CreatedBy = actorProvider.ActorId
        };

        // Noon in Kenya falls on the payment date in every report, whichever time zone it uses.
        var noon = new DateTimeOffset(request.PaidOn.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(3)).ToUniversalTime();

        try
        {
            await unitOfWork.EmployerPaymentRepository.CreateAsync(payment, cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(EmployerJournals.Paid(employer, payment, noon < now ? noon : now), cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(alreadyRecorded);
        }

        return AppResponses.Success("Payment recorded.", payment.Id);
    }
}
