using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.ControlPlane.Tenants.Commands;

/// <summary>
/// Invites (or re-invites) a tenant's administrator: an account in that tenant with its own System Administrator
/// role and a one-time set-password link addressed to the tenant's own UI.
/// </summary>
// No cache invalidation: Writes identity accounts and roles in the target tenant; identity and authority reads are not cached and are re-read on every request.
public sealed record InviteTenantAdministratorCommand(Guid TenantId, string Email, string FirstName, string LastName)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;
