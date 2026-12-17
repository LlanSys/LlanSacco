using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Mappings;
using LS.Application.Features.IAM.ReferenceData;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Permissions.Commands;

public sealed record CreatePermissionCommand(CreatePermissionRequest Request, string UserId)
    : IRequest<AppResponse<PermissionResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> DirectInvalidationKeys => [];

    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("permissions")];
}

internal sealed class CreatePermissionCommandHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    IWorkspaceReferenceData referenceData,
    IWorkspaceAdministratorGrants administrators,
    ILogger<CreatePermissionCommandHandler> logger)
    : IRequestHandler<CreatePermissionCommand, AppResponse<PermissionResponse>>
{
    public async Task<AppResponse<PermissionResponse>> Handle(CreatePermissionCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var catalogError = await PermissionPartsValidation.ValidateAsync(referenceData, command.Request.Context, command.Request.Resource, command.Request.Action, cancellationToken)
                .ConfigureAwait(false);
            if (catalogError is not null)
            {
                return AppResponses.Failure<PermissionResponse>(catalogError);
            }

            var permission = Permission.Create(
                command.Request.DepartmentId,
                command.Request.Context,
                command.Request.Resource,
                command.Request.Action,
                command.Request.Description,
                command.UserId);

            // Built-in permissions are stored once for every workspace, so the catalogue knows keys this workspace cannot see.
            var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
            var duplicate = access.PermissionRegistered(permission.Key) || await unitOfWork.PermissionRepository
                .AnyAsync(existing => existing.Key == permission.Key, cancellationToken)
                .ConfigureAwait(false);

            if (duplicate)
            {
                return AppResponses.Conflict<PermissionResponse>($"Permission {permission.Key} already exists.");
            }

            await unitOfWork.PermissionRepository.CreateAsync(permission, cancellationToken).ConfigureAwait(false);
            await administrators.AddAsync(permission.Key, cancellationToken).ConfigureAwait(false);
            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;

            return saved
                ? AppResponses.Success("Permission created.", permission.ToPermissionResponse())
                : AppResponses.Failure<PermissionResponse>("Permission create failed.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(CreatePermissionCommandHandler), ex);
            throw;
        }
    }
}
