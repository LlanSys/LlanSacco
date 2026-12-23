using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// Submits a reversal of a posted journal that staff entered. Like any journal it waits for someone other than the person
/// who submitted it, and the original stays posted.
/// </summary>
public sealed record ReverseJournalCommand(Guid JournalId, ReverseJournalRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class ReverseJournalCommandHandler(
    ILedgerService ledgerService,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<ReverseJournalCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(ReverseJournalCommand command, CancellationToken cancellationToken)
    {
        var date = command.Request.TransactionDate ?? KenyaTime.DateOf(clock.GetUtcNow());

        try
        {
            return await ledgerService.SubmitReversalAsync(
                command.JournalId,
                command.Request.ReferenceNumber.Trim(),
                new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                command.Request.Reason.Trim(),
                actorProvider.ActorId,
                cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>("Someone else reversed this journal or used this reference first. Refresh and check.");
        }
    }
}
