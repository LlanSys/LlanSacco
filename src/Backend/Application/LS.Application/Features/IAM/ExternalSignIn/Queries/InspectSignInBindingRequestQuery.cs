using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.IAM.ExternalSignIn.Queries;

/// <summary>Checks a binding link in the current workspace without consuming it, and returns its provider.</summary>
public sealed record InspectSignInBindingRequestQuery(string Ticket) : IRequest<AppResponse<string>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "A binding link's state changes when it is used or revoked.";
}
