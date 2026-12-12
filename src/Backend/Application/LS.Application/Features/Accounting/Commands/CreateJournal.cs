using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;
using System;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>
/// A journal entered by staff. It is saved awaiting approval and reaches the books only when another user approves it
/// (<see cref="ApproveJournalCommand"/>). System postings go straight to <see cref="ILedgerService.PostJournalAsync"/>.
/// </summary>
public record CreateJournalCommand(CreateJournalRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal class CreateJournalCommandHandler(ILedgerService ledgerService, ICurrentActorProvider actorProvider)
    : IRequestHandler<CreateJournalCommand, AppResponse<Guid>>
{
    public Task<AppResponse<Guid>> Handle(CreateJournalCommand request, CancellationToken cancellationToken)
        => ledgerService.SubmitJournalAsync(
            request.Request.ReferenceNumber,
            request.Request.Description,
            request.Request.TransactionDate,
            request.Request.Entries,
            actorProvider.ActorId,
            request.Request.SupersedesJournalId,
            cancellationToken);
}
