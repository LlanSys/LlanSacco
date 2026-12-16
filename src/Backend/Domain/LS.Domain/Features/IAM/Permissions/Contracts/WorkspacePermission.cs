namespace LS.Domain.Features.IAM.Permissions.Contracts;

/// <summary>A permission as other contexts see it. <paramref name="ModuleKey"/> is null when the workspace added it itself.</summary>
public sealed record WorkspacePermission(string Key, string? ModuleKey, bool IsActive);
