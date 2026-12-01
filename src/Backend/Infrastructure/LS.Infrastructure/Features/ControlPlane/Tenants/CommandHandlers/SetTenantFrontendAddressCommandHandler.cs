using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants;
using MediatR;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;

internal sealed class SetTenantFrontendAddressCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    IOptions<OrgSettings> orgSettings,
    ICurrentActorProvider actorProvider) : IRequestHandler<SetTenantFrontendAddressCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(SetTenantFrontendAddressCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        string? origin = null;
        if (!string.IsNullOrWhiteSpace(request.Origin) && !FrontendOrigin.TryNormalize(request.Origin, out origin))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule(
                "Enter an https origin with no path, for example https://sacco.example.com (http is allowed only for localhost)."));
        }

        // A shared UI cannot also be one tenant's dedicated address.
        if (origin is not null && orgSettings.Value.CentralFrontendOrigins.Any(shared =>
                FrontendOrigin.TryNormalize(shared, out var canonical) && string.Equals(canonical, origin, StringComparison.Ordinal)))
        {
            return AppResponses.Failure<bool>(AppError.Conflict("That address is a shared application address."));
        }

        var tenant = await unitOfWork.TenantRepository.FindByIdAsync(request.TenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
        {
            return AppResponses.NotFound<bool>("Tenant not found.");
        }

        if (origin is not null && await unitOfWork.TenantRepository.AnyAsync(
                other => other.Id != tenant.Id && other.DedicatedFrontendOrigin == origin, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(AppError.Conflict("Another tenant already uses that address."));
        }

        tenant.DedicatedFrontendOrigin = origin;
        tenant.UpdatedAt = DateTimeOffset.UtcNow;
        tenant.UpdatedBy = actorProvider.ActorId;
        await unitOfWork.TenantRepository.UpdateAsync(tenant, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(true);
    }
}
