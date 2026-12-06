using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.ControlPlane.Tenants.Commands;

/// <summary>
/// Reports the result of one isolated-stamp provisioning attempt. Only the attempt the tenant is currently
/// waiting on can be completed; a stale, unknown or expired attempt is rejected.
/// </summary>
public record CompleteTenantProvisioningCommand(
    Guid TenantId,
    string DatabaseConnectionString,
    string ApplicationInsightsKey,
    Guid? OperationId = null,
    bool Succeeded = true,
    string? DatabaseProvider = null,
    string? ClientOrigin = null) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed partial class CompleteTenantProvisioningCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    IEncryptionService encryption,
    TimeProvider clock,
    ILogger<CompleteTenantProvisioningCommandHandler> logger)
    : IRequestHandler<CompleteTenantProvisioningCommand, AppResponse<bool>>
{
    /// <summary>LlanSacco runs on PostgreSQL only.</summary>
    public const string SupportedDatabaseProvider = "PostgreSql";

    public async Task<AppResponse<bool>> Handle(
        CompleteTenantProvisioningCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tenant = await unitOfWork.TenantRepository.FindByIdAsync(request.TenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null || request.OperationId is null || tenant.ProvisioningOperationId != request.OperationId)
        {
            LogAttemptUnavailable(logger, request.TenantId);
            return AppResponses.Conflict<bool>("This provisioning attempt is unavailable.");
        }

        if (!request.Succeeded)
        {
            if (tenant.Status == TenantStatus.Provisioning)
            {
                tenant.MarkAsProvisioningFailed();
                tenant.UpdatedAt = clock.GetUtcNow();
                await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
                LogFailed(logger, tenant.Id, request.OperationId.Value);
            }

            return AppResponses.Success(true);
        }

        if (!TryNormalizeClientOrigin(request.ClientOrigin, out var clientOrigin))
        {
            return AppResponses.Failure<bool>("The workspace client origin is invalid.");
        }

        var stamp = await unitOfWork.DeploymentStampRepository.FindByIdAsync(
            tenant.DeploymentStampId, cancellationToken).ConfigureAwait(false);
        if (stamp?.IsolationTier != IsolationTier.Isolated
            || string.IsNullOrWhiteSpace(request.DatabaseConnectionString)
            || (request.DatabaseProvider is not null
                && !string.Equals(request.DatabaseProvider, SupportedDatabaseProvider, StringComparison.OrdinalIgnoreCase)))
        {
            return AppResponses.Failure<bool>("The provisioning result does not match this workspace's deployment stamp.");
        }

        if (tenant.Status == TenantStatus.Active)
        {
            // A retried report of the same successful attempt is idempotent; a different destination is not.
            return tenant.DatabaseConnectionString is not null
                && string.Equals(encryption.Decrypt(tenant.DatabaseConnectionString), request.DatabaseConnectionString, StringComparison.Ordinal)
                && string.Equals(tenant.ClientOrigin, clientOrigin, StringComparison.OrdinalIgnoreCase)
                ? AppResponses.Success(true)
                : AppResponses.Conflict<bool>("This provisioning attempt has already completed with a different destination.");
        }

        var now = clock.GetUtcNow();
        if (tenant.Status != TenantStatus.Provisioning || tenant.IsProvisioningExpired(now))
        {
            return AppResponses.Conflict<bool>("This provisioning attempt is no longer active.");
        }

        tenant.DatabaseConnectionString = encryption.Encrypt(request.DatabaseConnectionString);
        tenant.DatabaseProvider = SupportedDatabaseProvider;
        tenant.ClientOrigin = clientOrigin;
        tenant.MarkAsActive();
        tenant.UpdatedAt = now;
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        LogCompleted(logger, tenant.Id, request.OperationId.Value);
        return AppResponses.Success(true);
    }

    /// <summary>Accepts only an absolute HTTPS origin (no path, query, fragment or credentials).</summary>
    internal static bool TryNormalizeClientOrigin(string? value, out string origin)
    {
        origin = string.Empty;
        if (string.IsNullOrWhiteSpace(value) || value.Length > 2048
            || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        origin = uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected a provisioning result for tenant {TenantId}: the attempt is unavailable.")]
    private static partial void LogAttemptUnavailable(ILogger logger, Guid tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Provisioning attempt {OperationId} for tenant {TenantId} reported failure.")]
    private static partial void LogFailed(ILogger logger, Guid tenantId, Guid operationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Completed tenant {TenantId} provisioning attempt {OperationId}.")]
    private static partial void LogCompleted(ILogger logger, Guid tenantId, Guid operationId);
}
