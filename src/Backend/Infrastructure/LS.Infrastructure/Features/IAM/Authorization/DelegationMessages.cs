namespace LS.Infrastructure.Features.IAM.Authorization;

/// <summary>User-facing refusals for access the actor may not delegate.</summary>
internal static class DelegationMessages
{
    public const string Roles =
        "You can assign only roles whose permissions you hold yourself. The System Administrator role can't be assigned or removed here.";

    public const string Permissions = "You can grant or remove only permissions you hold yourself.";

    public const string PlatformPermissions =
        "Platform permissions are granted to platform staff from the Control Panel, never to workspace users.";
}
