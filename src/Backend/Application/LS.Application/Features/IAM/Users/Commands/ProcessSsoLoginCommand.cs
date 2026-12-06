using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Authenticates an external user and can provision an account. The admin user list and current-user reads bypass caching.
public sealed record ProcessSsoLoginCommand(
    string Email,
    string FirstName,
    string LastName,
    string Provider,
    string ProviderKey) : IRequest<AppResponse<string>>, INoCacheInvalidation;
