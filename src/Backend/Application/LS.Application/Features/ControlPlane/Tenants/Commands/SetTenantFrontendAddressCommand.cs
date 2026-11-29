using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Commands;

/// <summary>Sets (or clears, with a null origin) the dedicated browser origin of a tenant's own UI.</summary>
public sealed record SetTenantFrontendAddressCommand(Guid TenantId, string? Origin) : IRequest<AppResponse<bool>>;
