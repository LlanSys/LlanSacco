using LS.SharedKernel.Features.IAM.Menus;
using LS.UI.Rcl.Features.IAM.Users.Contracts.Interfaces;

namespace LS.UI.Blazor.Components.Security;

public static class PageAccessSessionExtensions
{
    /// <summary>True when the signed-in user can open the page, by the same rule as the page itself and its menu entry.</summary>
    public static bool CanOpen(this IAuthSession session, string route)
    {
        ArgumentNullException.ThrowIfNull(session);
        return PageAccess.Alternatives(route) is not { } alternatives || alternatives.Any(needed => needed.All(session.HasPermission));
    }
}
