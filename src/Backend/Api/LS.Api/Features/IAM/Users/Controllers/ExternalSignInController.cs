using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Asp.Versioning;
using LS.Api.Common.Controllers;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.Application.Features.IAM.ExternalSignIn.Contracts.Interfaces;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace LS.Api.Features.IAM.Users.Controllers;

/// <summary>
/// Microsoft and Google sign-in. The workspace is resolved before the provider challenge and carried in the protected
/// OIDC state; the callback runs in that workspace and returns only to <c>/iam/sso-callback</c> on that workspace's own
/// UI address or an approved shared UI. An external identity is keyed by <c>SHA256(issuer + "\n" + sub)</c> and reaches
/// an account only through its activation link (with a proven email) or through Connect from account security, never by
/// matching an email. Ported from StarterTemplate.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/iam/auth/sso")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class ExternalSignInController(
    ISender sender,
    IAuthenticationSchemeProvider schemes,
    IControlPlaneUnitOfWork controlPlane,
    BackgroundExecutionContext workspace,
    IPasswordResetLinkInspector activationLinks,
    IExternalIdentityConnection connections,
    IOptions<ExternalSignInSettings> configuration,
    IOptions<OrgSettings> hostSettings,
    IOptions<EntraIdSettings> entraId,
    IDataProtectionProvider dataProtection,
    ISignInDirectoryPolicy directories) : BaseController
{
    internal const string CallbackPath = "/iam/sso-callback";
    internal const string TenantItem = "ls_tenant";
    internal const string ReturnItem = "ls_return";
    internal const string ProviderItem = "ls_provider";
    internal const string InvitationEmailItem = "ls_invitation_email";
    internal const string InvitationTokenItem = "ls_invitation_token";
    internal const string ConnectionItem = "ls_connection";
    internal const string BindingItem = "ls_binding";
    internal const string ExpectedDirectoryItem = "ls_expected_directory";

    [HttpGet("providers")]
    [AllowAnonymous]
    public async Task<IActionResult> Providers()
    {
        var enabled = (await schemes.GetAllSchemesAsync().ConfigureAwait(false))
            .Where(scheme => IsProvider(scheme.Name))
            .Select(scheme => new SsoProviderResponse(scheme.Name, DisplayName(scheme.Name)))
            .ToArray();

        return HandleResponse(AppResponses.Success<IReadOnlyList<SsoProviderResponse>>(enabled));
    }

    [HttpGet("login")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    public Task<IActionResult> SsoLogin(
        [FromQuery] Guid tenantId,
        [FromQuery] string returnUrl,
        [FromQuery] string provider,
        CancellationToken cancellationToken) => StartAsync(tenantId, returnUrl, provider, null, null, null, cancellationToken);

    /// <summary>Accepts an activation link with Microsoft or Google instead of setting a password.</summary>
    [HttpPost("accept")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    public Task<IActionResult> AcceptWithProvider(
        [FromForm] Guid tenantId,
        [FromForm] string returnUrl,
        [FromForm] string provider,
        [FromForm] string email,
        [FromForm] string token,
        CancellationToken cancellationToken) => StartAsync(tenantId, returnUrl, provider, email, token, null, cancellationToken);

    [HttpPost("connect")]
    [Authorize]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<IActionResult> PrepareConnection(ConnectExternalIdentityRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await IsEnabledAsync(request.Provider).ConfigureAwait(false))
        {
            return HandleResponse(AppResponses.Failure<string>(AppError.BusinessRule("This provider is unavailable.")));
        }

        return HandleResponse(await connections.StartAsync(request, cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("connect/start")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    public Task<IActionResult> StartConnection(
        [FromForm] Guid tenantId,
        [FromForm] string returnUrl,
        [FromForm] string provider,
        [FromForm] string ticket,
        CancellationToken cancellationToken) => StartAsync(tenantId, returnUrl, provider, null, null, ticket, cancellationToken);

    [HttpGet("callback")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginPolicy")]
    public async Task<IActionResult> SsoCallback(CancellationToken cancellationToken)
    {
        var external = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme).ConfigureAwait(false);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme).ConfigureAwait(false);

        if (!external.Succeeded || external.Principal is null || external.Properties is null)
        {
            return BadRequest("External sign-in could not be verified.");
        }

        var items = external.Properties.Items;
        string? ReadState(string key) => items.TryGetValue(key, out var value) ? value : null;

        if (ReadState(BindingItem) is { } bindingTicket)
        {
            if (!Guid.TryParse(ReadState(TenantItem), out var bindingTenant) || ReadState(ProviderItem) is not { } bindingProvider
                || !await IsWorkspaceActiveAsync(bindingTenant, cancellationToken).ConfigureAwait(false)
                || !await IsEnabledAsync(bindingProvider).ConfigureAwait(false))
            {
                return BadRequest("External sign-in could not be verified for this workspace.");
            }

            return await CompleteBindingAsync(
                bindingTenant,
                bindingProvider,
                bindingTicket,
                external.Principal,
                ReadState(ExpectedDirectoryItem),
                cancellationToken)
                .ConfigureAwait(false);
        }

        if (!Guid.TryParse(ReadState(TenantItem), out var tenantId)
            || (await ValidateReturnUrlAsync(ReadState(ReturnItem), tenantId, cancellationToken).ConfigureAwait(false)) is not { } returnUrl
            || !await IsWorkspaceActiveAsync(tenantId, cancellationToken).ConfigureAwait(false)
            || ReadState(ProviderItem) is not { } provider
            || !await IsEnabledAsync(provider).ConfigureAwait(false))
        {
            return BadRequest("External sign-in could not be verified for this workspace.");
        }

        workspace.Initialize(tenantId, ICurrentActorProvider.SystemActor);

        if (ProviderKey(external.Principal) is not { } providerKey)
        {
            return Redirect(QueryHelpers.AddQueryString(returnUrl, "error", "identity"));
        }

        // Once enforced, a token must come from a directory bound to this workspace. A first administrator accepting
        // an activation link before any binding exists is protected by the proven-email rule instead.
        if (configuration.Value.RequireDirectoryBinding
            && !await IsDirectoryAllowedAsync(
                provider,
                external.Principal,
                ReadState(InvitationEmailItem) is not null,
                cancellationToken)
                .ConfigureAwait(false))
        {
            return Redirect(QueryHelpers.AddQueryString(returnUrl, "error", "identity"));
        }

        if (ReadState(ConnectionItem) is { } ticket)
        {
            var linked = await connections.ConnectAsync(ticket, provider, providerKey, cancellationToken).ConfigureAwait(false);
            return Redirect(linked.IsSuccess
                ? QueryHelpers.AddQueryString(returnUrl, "connected", "1")
                : QueryHelpers.AddQueryString(returnUrl, "error", "connection"));
        }

        var result = await sender.Send(
            new ProcessSsoLoginCommand(
                provider,
                providerKey,
                ReadState(InvitationEmailItem),
                ReadState(InvitationTokenItem),
                ExternalEmailProof.VerifiedEmail(provider, external.Principal)),
            cancellationToken)
            .ConfigureAwait(false);

        return Redirect(result.IsSuccess && result.Data is not null
            ? QueryHelpers.AddQueryString(returnUrl, "code", result.Data)
            : QueryHelpers.AddQueryString(returnUrl, "error", ReadState(InvitationEmailItem) is null ? "identity" : "invitation"));
    }

    /// <summary>The stable key of an external identity: the validated issuer and the provider's subject, hashed.</summary>
    internal static string? ProviderKey(ClaimsPrincipal principal)
    {
        var issuer = principal.FindFirstValue(ExternalSignInClaims.ValidatedIssuer);
        var subject = principal.FindFirstValue("sub");

        return string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject)
            ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{issuer}\n{subject}")));
    }

    private async Task<IActionResult> StartAsync(
        Guid tenantId,
        string returnUrl,
        string provider,
        string? invitationEmail,
        string? invitationToken,
        string? ticket,
        CancellationToken cancellationToken)
    {
        if ((await ValidateReturnUrlAsync(returnUrl, tenantId, cancellationToken).ConfigureAwait(false)) is not { } destination
            || !await IsEnabledAsync(provider).ConfigureAwait(false)
            || !await IsWorkspaceActiveAsync(tenantId, cancellationToken).ConfigureAwait(false))
        {
            return BadRequest("External sign-in is unavailable for this workspace.");
        }

        workspace.Initialize(tenantId, ICurrentActorProvider.SystemActor);

        if (invitationEmail is not null && (string.IsNullOrWhiteSpace(invitationToken)
            || !await activationLinks.IsUsableAsync(invitationEmail, invitationToken, cancellationToken).ConfigureAwait(false)))
        {
            return BadRequest("The invitation is unavailable.");
        }

        var callback = Url.Action(nameof(SsoCallback), values: new { version = "1" });

        if (string.IsNullOrWhiteSpace(callback))
        {
            return BadRequest("External sign-in is unavailable.");
        }

        var properties = new AuthenticationProperties { RedirectUri = callback };
        properties.Items[TenantItem] = tenantId.ToString();
        properties.Items[ReturnItem] = destination;
        properties.Items[ProviderItem] = provider;

        if (invitationEmail is not null)
        {
            properties.Items[InvitationEmailItem] = invitationEmail;
            properties.Items[InvitationTokenItem] = invitationToken;
        }

        if (!string.IsNullOrEmpty(ticket))
        {
            properties.Items[ConnectionItem] = ticket;
        }

        return Challenge(properties, provider);
    }

    /// <summary>
    /// Accepts only <c>/iam/sso-callback</c> on the workspace's own UI address, or on an approved shared UI when the
    /// address belongs to no workspace. Anything else would leak the exchange code.
    /// </summary>
    private async Task<string?> ValidateReturnUrlAsync(string? candidate, Guid tenantId, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || uri.AbsolutePath != CallbackPath
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
            || !FrontendOrigin.TryNormalize(uri.GetLeftPart(UriPartial.Authority), out var origin))
        {
            return null;
        }

        var registered = await controlPlane.TenantRepository.ListAsync(
            query => query
                .Where(tenant => tenant.DedicatedFrontendOrigin == origin)
                .Take(2),
            cancellationToken)
            .ConfigureAwait(false);

        if (registered.Count > 0)
        {
            return registered.Count == 1 && registered[0].Id == tenantId && registered[0].Status == TenantStatus.Active
                ? uri.AbsoluteUri
                : null;
        }

        return configuration.Value.ClientOrigins.Any(allowed => FrontendOrigin.TryNormalize(allowed, out var canonical)
            && string.Equals(canonical, origin, StringComparison.Ordinal)) ? uri.AbsoluteUri : null;
    }

    private Task<bool> IsWorkspaceActiveAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var stampId = hostSettings.Value.DeploymentStampId;
        return controlPlane.TenantRepository.AnyAsync(
            tenant => tenant.Id == tenantId && tenant.Status == TenantStatus.Active
                && (!stampId.HasValue || tenant.DeploymentStampId == stampId),
            cancellationToken);
    }

    private async Task<bool> IsEnabledAsync(string? provider) => provider is not null && IsProvider(provider) && await schemes.GetSchemeAsync(provider).ConfigureAwait(false) is not null;

    private static bool IsProvider(string name) => name is "EntraId" or "Google";

    private static string DisplayName(string scheme) => scheme == "Google" ? "Google" : "Microsoft";
}
