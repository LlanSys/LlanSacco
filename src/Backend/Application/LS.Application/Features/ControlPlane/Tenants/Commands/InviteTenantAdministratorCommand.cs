using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.ControlPlane.Tenants.Commands;

/// <summary>
/// Invites (or re-invites) a tenant's administrator: an account in that tenant with its own System Administrator
/// role and a one-time set-password link addressed to the tenant's own UI.
/// </summary>
public sealed record InviteTenantAdministratorCommand(Guid TenantId, string Email, string FirstName, string LastName)
    : IRequest<AppResponse<bool>>;
