using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;

namespace LS.Application.Features.IAM.Permissions.Mappings;

public static class PermissionMapping
{
    public static PermissionResponse ToPermissionResponse(this Permission permission)
    {
        ArgumentNullException.ThrowIfNull(permission);

        return new PermissionResponse(
            permission.Id,
            permission.DepartmentId,
            permission.Key,
            permission.Context,
            permission.Resource,
            permission.Action,
            permission.Description,
            permission.IsActive,
            permission.ModuleKey);
    }

    /// <summary>A built-in permission from the module catalogue, in the shape of a stored one.</summary>
    public static PermissionResponse ToPermissionResponse(this ModuleCatalogueEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var separator = SeparatorOf(entry.Key);
        var resource = separator > 0 ? entry.Key[..separator] : entry.Key;
        var action = separator > 0 ? entry.Key[(separator + 1)..] : entry.Key;

        return new PermissionResponse(entry.Id, null, entry.Key, Context(entry.ModuleKey, resource), resource, action, entry.Title, entry.IsActive, entry.ModuleKey);
    }

    // Keys are "resource.action", and a resource may itself contain dots, as in "hr.payroll.run". Approving and reversing
    // are actions that can be qualified, as in "transactions.approve.senior".
    private static int SeparatorOf(string key)
    {
        var last = key.LastIndexOf('.');
        var previous = last > 0 ? key.LastIndexOf('.', last - 1) : -1;
        return previous > 0 && key[(previous + 1)..last] is "approve" or "reverse" ? previous : last;
    }

    // The catalogue does not store contexts. ModuleSeedTests_PostgreSql checks these against the stored permissions.
    private static string Context(string moduleKey, string resource) => (moduleKey, resource) switch
    {
        (_, "menus") => "Platform",
        (_, "dividends") => "Dividends",
        ("core" or "payments", _) => "Shared",
        ("iam", _) => "IAM",
        ("hr", _) => "HR",
        ("checkoff", _) => "CheckOff",
        _ => string.Concat(char.ToUpperInvariant(moduleKey[0]).ToString(), moduleKey.AsSpan(1))
    };
}
