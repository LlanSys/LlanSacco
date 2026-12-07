namespace LS.Application.Contracts.Interfaces.Common;

/// <summary>
/// Gives the current workspace the starting data a feature needs. Runs repeatedly for every active workspace, in that
/// workspace's own scope, so it must leave existing data alone.
/// </summary>
public interface IWorkspaceSetup
{
    Task EnsureAsync(CancellationToken cancellationToken);
}
