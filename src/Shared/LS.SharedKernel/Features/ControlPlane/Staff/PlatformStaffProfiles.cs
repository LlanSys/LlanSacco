namespace LS.SharedKernel.Features.ControlPlane.Staff;

/// <summary>Standard platform staff profiles (StarterTemplate parity, limited to LlanSacco's platform features).</summary>
public static class PlatformStaffProfiles
{
    public static IReadOnlyList<PlatformStaffProfileResponse> All { get; } =
    [
        new("administrator", "Platform Administrator", "Administer platform staff and every platform operation.",
            PlatformPermissions.All.Order(StringComparer.Ordinal).ToArray()),
        new("onboarding", "Onboarding Officer", "Register SACCOs, set their UI address and invite their first administrator.",
            [PlatformPermissions.ViewTenants, PlatformPermissions.CreateTenants, PlatformPermissions.EditTenants,
             PlatformPermissions.ManageTenantAdministrators, PlatformPermissions.ViewStamps, PlatformPermissions.ViewModules]),
        new("kyc-reviewer", "KYC Reviewer", "Review SACCOs and approve their KYC.",
            [PlatformPermissions.ViewTenants, PlatformPermissions.ApproveKyc]),
        new("support", "Support Operator", "Start and end audited support sessions.",
            [PlatformPermissions.ViewTenants, PlatformPermissions.ViewAudit, PlatformPermissions.ManageSupport]),
        new("lifecycle", "Lifecycle Operator", "Activate, suspend and migrate SACCOs and manage their modules.",
            [PlatformPermissions.ViewTenants, PlatformPermissions.ManageTenantLifecycle, PlatformPermissions.ManageTenantModules,
             PlatformPermissions.MigrateTenants, PlatformPermissions.ViewStamps, PlatformPermissions.ViewModules]),
        new("auditor", "Read-Only Auditor", "Read platform records without changing them.",
            [PlatformPermissions.ViewTenants, PlatformPermissions.ViewStamps, PlatformPermissions.ViewAudit, PlatformPermissions.ViewPlatformStaff,
             PlatformPermissions.ViewModules]),
    ];
}
