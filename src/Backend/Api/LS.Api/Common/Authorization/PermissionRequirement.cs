using Microsoft.AspNetCore.Authorization;

namespace LS.Api.Common.Authorization;

internal sealed class PermissionRequirement(params string[] permissions) : IAuthorizationRequirement
{
    /// <summary>Any one of these is enough.</summary>
    public IReadOnlyList<string> Permissions { get; } = permissions.Length == 0 || permissions.Any(string.IsNullOrWhiteSpace)
        ? throw new ArgumentException("Permission is required.", nameof(permissions))
        : [.. permissions.Select(static permission => permission.Trim())];
}
