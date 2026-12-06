using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.IAM.ExternalSignIn.Commands;

/// <summary>
/// Platform staff release of another workspace's binding, to settle a dispute. Audited with the operator and a
/// written reason. Binding state is never read through a cached query.
/// </summary>
public sealed record ReleaseSignInBindingCommand(Guid TenantId, Guid BindingId, string Reason)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;
