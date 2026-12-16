using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text;

namespace LS.Application.Features.IAM.Users.Contracts.Dtos;

public sealed record UserIdentityContext
{
    public string AppUserId { get; init; } = string.Empty;
    public Guid TenantId { get; init; }
    public Guid? EmployeeId { get; init; }
    public Guid? MemberId { get; init; }
    public bool IsEmployee => EmployeeId.HasValue;
    public bool IsMember => MemberId.HasValue;
    public bool IsDualRole => IsEmployee && IsMember;
    public string ActiveContext { get; init; } = string.Empty; // "Employee" | "Member"

    // Convenience — used by Blazor components for AuthorizeView policies
    public bool IsInContext(string context) =>
        ActiveContext.Equals(context, StringComparison.OrdinalIgnoreCase);

    // Used during onboarding: "can this NationalId be linked as employee?"
    public bool CanLinkAsEmployee => !IsEmployee;
    public bool CanLinkAsMember => !IsMember;

    public static UserIdentityContext FromClaims(ClaimsPrincipal principal) => new()
    {
        AppUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
        TenantId = Guid.TryParse(principal.FindFirstValue("tenant_id"), out var tid) ? tid : Guid.Empty,
        EmployeeId = Guid.TryParse(principal.FindFirstValue("employee_id"), out var eid) ? eid : null,
        MemberId = Guid.TryParse(principal.FindFirstValue("member_id"), out var mid) ? mid : null,
        ActiveContext = principal.FindFirstValue("active_context") ?? string.Empty
    };
}
