using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using LS.Api.Common.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace LS.Tests.Integration;

public sealed class StampProvisioningAuthenticationTests
{
    private const string Repository = "fixture/llansacco";
    private const string Subject = "repo:fixture/llansacco:environment:azure-prod";

    [Fact]
    public async Task Callback_requires_the_signed_audience_repository_environment_ref_and_workflow()
    {
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "fixture-key" };
        await using var app = await StartAsync(key, enabled: true);
        using var client = app.GetTestClient();

        await AssertStatus(client, null, HttpStatusCode.Unauthorized);
        await AssertStatus(client, Token(key), HttpStatusCode.OK);
        await AssertStatus(client, Token(key, "repository", "other/llansacco"), HttpStatusCode.Forbidden);
        await AssertStatus(client, Token(key, "repository_id", "99999"), HttpStatusCode.Forbidden);
        await AssertStatus(client, Token(key, "sub", "repo:fixture/llansacco:environment:other"), HttpStatusCode.Forbidden);
        await AssertStatus(client, Token(key, "ref", "refs/heads/unreviewed"), HttpStatusCode.Forbidden);
        await AssertStatus(client, Token(key, "workflow_ref", Repository + "/.github/workflows/other.yml@refs/heads/main"), HttpStatusCode.Forbidden);
        await AssertStatus(client, Token(key, "run_id", "0"), HttpStatusCode.Forbidden);
        await AssertStatus(client, Token(key, audience: "different-audience"), HttpStatusCode.Unauthorized);
        await AssertStatus(client, Token(key, issuer: "https://example.invalid"), HttpStatusCode.Unauthorized);
        await AssertStatus(client, Token(key, expired: true), HttpStatusCode.Unauthorized);
        await AssertStatus(client, Token(key)[..^8] + "tampered", HttpStatusCode.Unauthorized);

        using var otherRsa = RSA.Create(2048);
        await AssertStatus(client, Token(new RsaSecurityKey(otherRsa) { KeyId = "fixture-key" }), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Callback_is_forbidden_while_provisioning_authentication_is_disabled()
    {
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "fixture-key" };
        await using var app = await StartAsync(key, enabled: false);
        using var client = app.GetTestClient();

        await AssertStatus(client, Token(key), HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Enabling_provisioning_authentication_without_a_pinned_identity_fails_at_startup()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ControlPlane:Provisioning:Authentication:Enabled"] = "true",
            ["ControlPlane:Provisioning:Authentication:Repository"] = Repository
        }).Build();

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddStampProvisioningAuthentication(configuration));
    }

    private static async Task<WebApplication> StartAsync(SecurityKey key, bool enabled)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ControlPlane:Provisioning:Authentication:Enabled"] = enabled ? "true" : "false",
            ["ControlPlane:Provisioning:Authentication:Repository"] = Repository,
            ["ControlPlane:Provisioning:Authentication:RepositoryId"] = "12345",
            ["ControlPlane:Provisioning:Authentication:Subject"] = Subject
        });
        builder.Services.AddStampProvisioningAuthentication(builder.Configuration);
        builder.Services.PostConfigure<JwtBearerOptions>(StampProvisioningAuthentication.Scheme, options =>
        {
            var metadata = new OpenIdConnectConfiguration { Issuer = StampProvisioningAuthentication.Issuer };
            metadata.SigningKeys.Add(key);
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
        });

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapPost("/complete", () => Results.Ok()).RequireAuthorization(StampProvisioningAuthentication.Policy);
        await app.StartAsync();
        return app;
    }

    private static string Token(SecurityKey key, string? changedClaim = null, string? value = null,
        string? issuer = null, string? audience = null, bool expired = false)
    {
        var claims = new Dictionary<string, object>
        {
            ["repository"] = Repository,
            ["repository_id"] = "12345",
            ["sub"] = Subject,
            ["ref"] = "refs/heads/main",
            ["workflow_ref"] = Repository + "/.github/workflows/provision-isolated-stamp.yml@refs/heads/main",
            ["run_id"] = "123"
        };
        if (changedClaim is not null) { claims[changedClaim] = value!; }

        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? StampProvisioningAuthentication.Issuer,
            Audience = audience ?? "urn:llansacco:provisioning",
            Claims = claims,
            IssuedAt = now.AddMinutes(-10),
            NotBefore = now.AddMinutes(-10),
            Expires = expired ? now.AddMinutes(-5) : now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
        });
    }

    private static async Task AssertStatus(HttpClient client, string? token, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/complete");
        if (token is not null) { request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }
        using var response = await client.SendAsync(request);
        Assert.Equal(expected, response.StatusCode);
    }
}
