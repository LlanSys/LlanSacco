using System.Security.Claims;
using LS.UI.Rcl.Features.IAM.Users.Contracts.Interfaces;
using Microsoft.AspNetCore.Components.Authorization;

namespace LS.UI.Blazor.Components.Security;

/// <summary>
/// Bridges <see cref="IAuthSession"/> into the native Blazor
/// <see cref="AuthenticationStateProvider"/> so that <c>&lt;AuthorizeRouteView&gt;</c>,
/// <c>[Authorize]</c>, and <c>&lt;AuthorizeView&gt;</c> work against the existing
/// session-backed identity without duplicating token handling.
/// </summary>
internal sealed class CustomAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private static readonly AuthenticationState AnonymousState =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly IAuthSession _authSession;

    public CustomAuthenticationStateProvider(IAuthSession authSession)
    {
        _authSession = authSession;
        // Without this, pages keep the identity from when the app opened: after signing in, the first protected page
        // still sees an anonymous user and bounces through sign-in to the dashboard.
        authSession.AuthenticationChanged += NotifyAuthenticationStateChanged;
    }

    public void Dispose() => _authSession.AuthenticationChanged -= NotifyAuthenticationStateChanged;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_authSession.IsInitialized)
        {
            await _authSession.InitializeAsync().ConfigureAwait(false);
        }

        if (!_authSession.IsAuthenticated || _authSession.CurrentUser is null)
        {
            return AnonymousState;
        }

        var user = _authSession.CurrentUser;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.AppUserId),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.GivenName, user.FirstName),
            new(ClaimTypes.Surname, user.LastName),
            new("mfa_enrolled", user.TwoFactorEnabled ? "true" : "false"),
        };

        if (!string.IsNullOrWhiteSpace(user.SessionId))
        {
            claims.Add(new Claim("session_id", user.SessionId));
        }

        foreach (var role in user.Roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        if (user.Permissions is not null)
        {
            foreach (var permission in user.Permissions)
            {
                claims.Add(new Claim("permission", permission));
            }
        }

        foreach (var module in user.EnabledModules ?? [])
        {
            claims.Add(new Claim(RequireModuleAccessAttribute.ClaimType, module));
        }

        var identity = new ClaimsIdentity(claims, authenticationType: "LlanSacco.Session");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    /// <summary>
    /// Call after sign-in, sign-out, or session refresh to push the updated
    /// identity into the Blazor authorization system.
    /// </summary>
    public void NotifyAuthenticationStateChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
