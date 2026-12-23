namespace LS.Api.Common.Authorization;

internal static class PermissionAuthorizationConstants
{
    internal const string ClaimType = "permission";
    internal const string PolicyPrefix = "Permission:";

    /// <summary>Between permissions of which any one is enough. Permission keys never contain it.</summary>
    internal const char Separator = '|';

    internal static string BuildPolicyName(params string[] permissions)
    {
        ArgumentOutOfRangeException.ThrowIfZero(permissions.Length);

        foreach (var permission in permissions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        }

        return $"{PolicyPrefix}{string.Join(Separator, permissions.Select(static permission => permission.Trim()))}";
    }
}
