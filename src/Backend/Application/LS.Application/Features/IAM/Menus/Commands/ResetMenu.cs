using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.Menus.Commands;

/// <summary>Puts a built-in menu back to the way its module provides it.</summary>
public sealed record ResetMenuCommand(Guid Id, string UserId) : IRequest<AppResponse<MenuResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("menus")];
}

internal sealed class ResetMenuCommandHandler(IEffectiveNavigation navigation) : IRequestHandler<ResetMenuCommand, AppResponse<MenuResponse>>
{
    public Task<AppResponse<MenuResponse>> Handle(ResetMenuCommand command, CancellationToken cancellationToken)
        => navigation.ResetAsync(command.Id, command.UserId, cancellationToken);
}
