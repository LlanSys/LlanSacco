using LS.SharedKernel.Features.IAM.Users;

namespace LS.Infrastructure.Configuration;

public sealed class MfaSettings
{
    public const string SectionName = "SecuritySettings:Mfa";

    public bool Enabled { get; init; } = true;

    public bool EnforceEnrollment { get; init; } = true;

    public string[] RequiredRoles { get; init; } = [RoleAccessRules.BootstrapRole];

    /// <summary>Workspace administrators always need MFA; <see cref="RequiredRoles"/> adds other roles.</summary>
    public bool AppliesTo(IEnumerable<string> roles)
    {
        return Enabled && EnforceEnrollment && roles.Any(role =>
            string.Equals(role, RoleAccessRules.TenantAdministratorRole, StringComparison.OrdinalIgnoreCase)
            || RequiredRoles.Contains(role, StringComparer.OrdinalIgnoreCase));
    }
}
