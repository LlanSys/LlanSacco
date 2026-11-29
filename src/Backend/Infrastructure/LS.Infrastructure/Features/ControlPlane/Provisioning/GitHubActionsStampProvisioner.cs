using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using LS.Infrastructure.Logging;

namespace LS.Infrastructure.Features.ControlPlane.Provisioning;

public class GitHubActionsStampProvisioner(HttpClient httpClient, IConfiguration configuration, ILogger<GitHubActionsStampProvisioner> logger) : IStampProvisioner
{
    public async Task ProvisionIsolatedStampAsync(
        Guid tenantId,
        Guid operationId,
        Guid stampId,
        string resourceGroup,
        CancellationToken cancellationToken = default)
    {
        var githubToken = configuration["ControlPlane:GitHub:Pat"];
        var repoOwner = configuration["ControlPlane:GitHub:RepoOwner"];
        var repoName = configuration["ControlPlane:GitHub:RepoName"];

        if (string.IsNullOrEmpty(githubToken) || string.IsNullOrEmpty(repoOwner) || string.IsNullOrEmpty(repoName))
        {
            ControlPlaneLogDefinitions.LogGitHubActionCredentialsNotConfigured(logger);
            throw new InvalidOperationException("Stamp provisioning is not configured: set the GitHub repository and token.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.github.com/repos/{repoOwner}/{repoName}/actions/workflows/provision-isolated-stamp.yml/dispatches");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", githubToken);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("LlanSacco", "1.0"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.v3+json"));

        var payload = new
        {
            // The callback identity is pinned to this ref; see StampProvisioningAuthenticationSettings.Ref.
            @ref = configuration["ControlPlane:GitHub:Ref"] is { Length: > 0 } gitRef ? gitRef : "main",
            inputs = new
            {
                tenant_id = tenantId.ToString(),
                operation_id = operationId.ToString(),
                stamp_id = stampId.ToString(),
                resource_group = resourceGroup
            }
        };

        request.Content = JsonContent.Create(payload);

        var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            ControlPlaneLogDefinitions.LogGitHubActionTriggerFailed(logger, response.StatusCode, error);
            throw new InvalidOperationException(
                $"Stamp provisioning workflow dispatch failed with HTTP {(int)response.StatusCode}. " +
                "Check GitHub Actions credentials and workflow configuration.");
        }

        ControlPlaneLogDefinitions.LogGitHubActionTriggerSuccess(logger, stampId.ToString());
    }
}
