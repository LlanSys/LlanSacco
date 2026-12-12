using FluentValidation;
using Hangfire;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Contracts.Specifications;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.CheckOff.Commands.Batches;

public record PostCheckoffBatchCommand(Guid BatchId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class PostCheckoffBatchCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    IContextEventPublisher<ICheckOffUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider, ICurrentActorProvider actorProvider)
    : IRequestHandler<PostCheckoffBatchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(PostCheckoffBatchCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("A tenant is required."));
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            async () =>
            {
                var batch = await unitOfWork.CheckoffBatchRepository.FirstOrDefaultAsync(
                    b => b.TenantId == tenantId && b.Id == request.BatchId, cancellationToken);

                if (batch == null)
                {
                    return AppResponses.NotFound<bool>("Batch not found.");
                }

                if (batch.Status is CheckoffBatchStatus.Posting or CheckoffBatchStatus.Posted)
                {
                    return AppResponses.Success("Batch posting has already been accepted.", true);
                }

                if (batch.Status != CheckoffBatchStatus.Validated)
                {
                    return AppResponses.Failure<bool>($"Batch is in status '{batch.Status}', cannot post. Batch must be Validated.");
                }

                // The preparers are whoever uploaded the batch and whoever validated it (the last update before posting).
                if (string.Equals(batch.CreatedBy, actorProvider.ActorId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(batch.UpdatedBy, actorProvider.ActorId, StringComparison.OrdinalIgnoreCase))
                {
                    return AppResponses.Failure<bool>(AppError.Forbidden("The batch requires an independent officer to post it."));
                }

                batch.Status = CheckoffBatchStatus.Posting;
                await unitOfWork.CheckoffBatchRepository.UpdateAsync(batch, cancellationToken);
                await publisher.PublishAsync(new CheckoffPostingRequested(tenantId, batch.Id, actorProvider.ActorId), cancellationToken);
                return AppResponses.Success("Batch posting accepted.", true);
            },
            cancellationToken);
    }
}
