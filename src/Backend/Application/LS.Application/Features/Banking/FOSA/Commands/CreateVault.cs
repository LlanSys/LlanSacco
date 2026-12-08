using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.FOSA.Commands;

public sealed record CreateVaultCommand(CreateVaultRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class CreateVaultCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<CreateVaultCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(CreateVaultCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var name = command.Request.Name.Trim();

        if (await unitOfWork.VaultRepository.AnyAsync(x => x.TenantId == tenantId && x.Name == name, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>($"A vault named '{name}' already exists.");
        }

        var created = Vault.Create(name, actorProvider.ActorId);
        created.TenantId = tenantId;
        await unitOfWork.VaultRepository.CreateAsync(created, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Vault created.", created.Id);
    }
}
