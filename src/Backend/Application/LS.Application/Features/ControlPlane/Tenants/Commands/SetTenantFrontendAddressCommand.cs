using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.ControlPlane.Tenants.Commands;

/// <summary>Sets (or clears, with a null origin) the dedicated browser origin of a tenant's own UI.</summary>
// No cache invalidation: Tenant reads are not cached and tenant resolution reads the catalog on every request, so a new address applies immediately.
public sealed record SetTenantFrontendAddressCommand(Guid TenantId, string? Origin) : IRequest<AppResponse<bool>>, INoCacheInvalidation;
