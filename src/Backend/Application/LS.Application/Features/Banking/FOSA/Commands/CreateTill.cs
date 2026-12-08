using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.FOSA.Commands;

public sealed record CreateTillCommand(CreateTillRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class CreateTillCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<CreateTillCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(CreateTillCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var name = command.Request.Name.Trim();

        if (await unitOfWork.TellerTillRepository.AnyAsync(x => x.TenantId == tenantId && x.TillName == name, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>($"A till named '{name}' already exists.");
        }

        var created = TellerTill.Create(name, command.Request.MaxLimit, actorProvider.ActorId);
        created.TenantId = tenantId;
        await unitOfWork.TellerTillRepository.CreateAsync(created, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Till created.", created.Id);
    }
}
