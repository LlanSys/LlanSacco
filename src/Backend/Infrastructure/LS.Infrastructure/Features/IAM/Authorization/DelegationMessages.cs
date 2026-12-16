namespace LS.Infrastructure.Features.IAM.Authorization;

/// <summary>User-facing refusals for access the actor may not delegate.</summary>
internal static class DelegationMessages
{
    public const string Roles =
        "You can assign only roles whose permissions you hold yourself. Administrator roles can't be assigned or removed here.";

    public const string Permissions = "You can grant or remove only permissions you hold yourself.";

    public const string AdministratorRolePermissions =
        "An administrator role's permissions are set by the workspace's modules and can't be changed here.";

    public const string AdministratorRoleChange =
        "Administrator roles can't be renamed or deleted, and no other role can take their names.";

    public const string MemberRolePermissions =
        "The Member role is for members, not staff, so it can't hold permissions. Create a separate role for staff.";

    public const string MemberRoleChange =
        "The Member role can't be changed or deleted, and no other role can take its name, because portal access depends on it.";

    public const string PlatformPermissions =
        "Platform permissions are granted to platform staff from the Control Panel, never to workspace users.";
}
