using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.ExternalSignIn.Queries;

/// <summary>Bindings and pending binding links of the current workspace.</summary>
public sealed record GetSignInBindingsQuery : IRequest<AppResponse<SignInBindingsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Sign-in directory bindings are security state and must always be current.";
}
