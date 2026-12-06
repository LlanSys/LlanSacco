using LS.Domain.Features.Dividends.Contracts;
using LS.Domain.Features.Dividends.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Dividends.Commands;

public record PostDividendDistributionsCommand(Guid DeclarationId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal class PostDividendDistributionsCommandHandler(
    IDividendsUnitOfWork uow) : IRequestHandler<PostDividendDistributionsCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(PostDividendDistributionsCommand request, CancellationToken cancellationToken)
    {
        var declaration = await uow.DividendDeclarationRepository.FindByIdAsync(request.DeclarationId, cancellationToken);
        
        if (declaration == null)
            return AppResponses.NotFound<bool>("Declaration not found.");

        if (declaration.Status != DividendStatus.Approved)
            return AppResponses.Failure<bool>($"Cannot post distributions for a declaration in {declaration.Status} status. Must be {DividendStatus.Approved}.");

        declaration.StartProcessing();
        
        await uow.DividendDeclarationRepository.UpdateAsync(declaration, cancellationToken);
        await uow.CompleteAsync(cancellationToken);

        // TODO: Enqueue Hangfire background job to process actual distributions
        // e.g. BackgroundJob.Enqueue<IDividendDistributionEngine>(x => x.PostDistributions(request.DeclarationId));

        return AppResponses.Success(true);
    }
}
