using System.ComponentModel.DataAnnotations;

namespace LS.Infrastructure.Configuration;

public sealed class DevelopmentSeedSettings
{
    public const string SectionName = "DevelopmentSeed";

    public bool Enabled { get; init; }

    [Required]
    public string AdminUserName { get; init; } = "sysadmin@llansacco.local";

    [Required]
    [EmailAddress]
    public string AdminEmail { get; init; } = "sysadmin@llansacco.local";

    [Required]
    public string AdminPassword { get; init; } = "Admin@12345";

    public bool ResetExistingAdminPassword { get; init; }

    public Guid TenantId { get; init; } = new("0194f700-0000-7000-8000-000000000001");
}
