using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Mappings;
using LS.Application.Features.IAM.ReferenceData;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Application.Features.IAM.Permissions.Commands;

public sealed record UpdatePermissionCommand(Guid Id, UpdatePermissionRequest Request, string UserId)
    : IRequest<AppResponse<PermissionResponse>>, ICacheInvalidatorRequest
{
    public IReadOnlyList<string> DirectInvalidationKeys => [CacheKeys.Entity("permissions", Id.ToString())];

    public IReadOnlyList<string> GroupVersionKeysToInvalidate => [CacheKeys.GroupVersion("permissions")];
}

internal sealed class UpdatePermissionCommandHandler(
    IIamUnitOfWork unitOfWork,
    IEffectiveModulePolicy policy,
    IWorkspaceReferenceData referenceData,
    IWorkspaceAdministratorGrants administrators,
    ILogger<UpdatePermissionCommandHandler> logger)
    : IRequestHandler<UpdatePermissionCommand, AppResponse<PermissionResponse>>
{
    public async Task<AppResponse<PermissionResponse>> Handle(UpdatePermissionCommand command, CancellationToken cancellationToken)
    {
        try
        {
            var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
            var permission = await unitOfWork.PermissionRepository.FindByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
            if (permission is null)
            {
                return WorkspacePermissions.IsBuiltIn(access, command.Id)
                    ? AppResponses.Failure<PermissionResponse>(AppError.Forbidden(PermissionMessages.BuiltIn))
                    : AppResponses.NotFound<PermissionResponse>("Permission not found.");
            }

            if (permission.ModuleKey is not null || PlatformPermissions.IsDefined(permission.Key))
            {
                return AppResponses.Failure<PermissionResponse>(AppError.Forbidden(PermissionMessages.BuiltIn));
            }

            var catalogError = await PermissionPartsValidation.ValidateAsync(referenceData, command.Request.Context, command.Request.Resource, command.Request.Action, cancellationToken)
                .ConfigureAwait(false);
            if (catalogError is not null)
            {
                return AppResponses.Failure<PermissionResponse>(catalogError);
            }

            var draft = Permission.Create(
                command.Request.DepartmentId,
                command.Request.Context,
                command.Request.Resource,
                command.Request.Action,
                command.Request.Description,
                command.UserId);

            var keyChanged = !string.Equals(draft.Key, permission.Key, StringComparison.OrdinalIgnoreCase);
            var duplicate = (keyChanged && access.PermissionRegistered(draft.Key)) || await unitOfWork.PermissionRepository
                .AnyAsync(existing => existing.Id != command.Id && existing.Key == draft.Key, cancellationToken)
                .ConfigureAwait(false);

            if (duplicate)
            {
                return AppResponses.Conflict<PermissionResponse>($"Permission {draft.Key} already exists.");
            }

            permission.Update(
                command.Request.DepartmentId,
                command.Request.Context,
                command.Request.Resource,
                command.Request.Action,
                command.Request.Description,
                command.Request.IsActive,
                command.UserId);

            await unitOfWork.PermissionRepository.UpdateAsync(permission, cancellationToken).ConfigureAwait(false);
            await administrators.AddAsync(permission.Key, cancellationToken).ConfigureAwait(false);
            var saved = await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false) > 0;

            return saved
                ? AppResponses.Success("Permission updated.", permission.ToPermissionResponse())
                : AppResponses.Failure<PermissionResponse>("Permission update failed.");
        }
        catch (Exception ex)
        {
            LogDefinitions.LogPipelineException(logger, nameof(UpdatePermissionCommandHandler), ex);
            throw;
        }
    }
}
