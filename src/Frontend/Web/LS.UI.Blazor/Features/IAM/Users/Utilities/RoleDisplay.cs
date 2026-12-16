using LS.SharedKernel.Features.IAM.Users;

namespace LS.UI.Blazor.Features.IAM.Users.Utilities;

internal static class RoleDisplay
{
    /// <summary>The role members get with portal access. The API refuses to change it or give it permissions.</summary>
    public const string MemberRole = "Member";

    private static readonly Dictionary<string, int> RolePriority = new(StringComparer.OrdinalIgnoreCase)
    {
        [RoleAccessRules.BootstrapRole] = 0,
        [RoleAccessRules.TenantAdministratorRole] = 5,
        ["Administrator"] = 10,
        ["IAM Administrator"] = 20,
        ["Security Administrator"] = 30,
        ["HR Administrator"] = 40,
        ["Banking Administrator"] = 50,
        ["Manager"] = 100,
        ["Supervisor"] = 110,
        ["Employee"] = 900,
        [MemberRole] = 1000
    };

    public static bool IsMemberRole(string? role) => string.Equals(role?.Trim(), MemberRole, StringComparison.OrdinalIgnoreCase);

    public static string SelectPrimaryRole(IEnumerable<string>? roles, string fallback = "Signed in")
    {
        if (roles is null)
        {
            return fallback;
        }

        var candidates = roles
            .Where(static role => !string.IsNullOrWhiteSpace(role))
            .Select(static role => role.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (candidates.Length == 0)
        {
            return fallback;
        }

        return candidates
            .OrderBy(static role => RolePriority.TryGetValue(role, out var priority) ? priority : 500)
            .ThenBy(static role => role, StringComparer.OrdinalIgnoreCase)
            .First();
    }
}
