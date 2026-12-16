namespace LS.Application.Features.Shared.Payments.Contracts.Interfaces;

/// <summary>
/// Puts a provider's payment report into the workspace it belongs to. Providers send no workspace selector, so on a
/// shared API host a report would otherwise run in the default workspace and its payment would not be found.
/// </summary>
public interface IWebhookWorkspace
{
    /// <summary>
    /// Runs the rest of the request in <paramref name="workspaceId"/>. Returns false, changing nothing, when that
    /// workspace is not served here or the request's host belongs to another one.
    /// </summary>
    Task<bool> EnterAsync(Guid workspaceId, CancellationToken cancellationToken = default);
}
