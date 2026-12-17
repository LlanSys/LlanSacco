using LS.SharedKernel.Features.IAM.Menus;
using Microsoft.AspNetCore.Authorization;

namespace LS.UI.Blazor.Components.Security;

/// <summary>Opens the page only to users who can load its data, by the rule <see cref="PageAccess"/> has for its route.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequirePageAccessAttribute(string route) : AuthorizeAttribute(PageAccess.Policy(route))
{
    public string Route { get; } = route;
}
