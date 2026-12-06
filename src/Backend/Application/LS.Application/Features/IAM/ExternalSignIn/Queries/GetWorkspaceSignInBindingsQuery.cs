using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.ExternalSignIn.Queries;

/// <summary>Platform staff view of another workspace's bindings and pending links.</summary>
public sealed record GetWorkspaceSignInBindingsQuery(Guid TenantId) : IRequest<AppResponse<SignInBindingsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Sign-in directory bindings are security state and must always be current.";
}
