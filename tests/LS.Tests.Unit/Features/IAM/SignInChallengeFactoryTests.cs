using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// The two-factor challenge token proves the first sign-in factor. It is good for one user in one workspace, for five
/// minutes, and only until the user's security stamp changes.
/// </summary>
public sealed class SignInChallengeFactoryTests
{
    private static readonly JwtSettings Settings = new()
    {
        Secret = "challenge-factory-test-signing-key-0123456789abcdef0123456789abcdef",
        Issuer = "https://issuer.test",
        Audience = "https://audience.test",
        ClockSkew = 0
    };

    private readonly JwtService _jwt = new(Options.Create(Settings), NullLogger<JwtService>.Instance);
    private readonly SignInChallengeFactory _factory;

    public SignInChallengeFactoryTests()
    {
        _factory = new SignInChallengeFactory(_jwt, TimeProvider.System, NullLogger<SignInChallengeFactory>.Instance);
    }

    [Fact]
    public async Task AFreshChallengeIsValidForItsUserAndCarriesNoSession()
    {
        var user = NewUser();

        var response = await _factory.CreateAsync(user, UserInfo(user));

        Assert.True(response.IsSuccess, response.Message);
        var challenge = response.Data!;
        Assert.True(challenge.Requires2FA);
        Assert.False(challenge.IsAuthenticated);
        Assert.Empty(challenge.RefreshToken);
        Assert.Null(challenge.SessionId);
        Assert.True(_factory.Validate(user, challenge.Token));
    }

    [Fact]
    public async Task AChallengeIsRefusedForAnotherUser()
    {
        var user = NewUser();
        var token = await IssueAsync(user);

        Assert.False(_factory.Validate(NewUser(), token));
    }

    [Fact]
    public async Task AChallengeIsRefusedInAnotherWorkspace()
    {
        var user = NewUser();
        var token = await IssueAsync(user);
        user.TenantId = Guid.CreateVersion7();

        Assert.False(_factory.Validate(user, token));
    }

    [Fact]
    public async Task AChallengeIsRefusedOnceTheSecurityStampChanges()
    {
        var user = NewUser();
        var token = await IssueAsync(user);
        user.SecurityStamp = Guid.CreateVersion7().ToString();

        Assert.False(_factory.Validate(user, token));
    }

    [Fact]
    public void AnExpiredChallengeIsRefused()
    {
        var user = NewUser();
        var now = DateTime.UtcNow;
        var expired = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            Settings.Issuer,
            JwtService.ChallengeAudience(Settings),
            ChallengeClaims(user),
            notBefore: now.AddMinutes(-10),
            expires: now.AddMinutes(-5),
            signingCredentials: new SigningCredentials(Settings.GetSymmetricSecurityKey(), SecurityAlgorithms.HmacSha256)));

        Assert.False(_factory.Validate(user, expired));
    }

    [Fact]
    public async Task ATamperedChallengeIsRefused()
    {
        var user = NewUser();
        var token = await IssueAsync(user);
        var signatureStart = token.LastIndexOf('.') + 1;
        var flipped = token[signatureStart] == 'A' ? 'B' : 'A';

        Assert.False(_factory.Validate(user, string.Concat(token.AsSpan(0, signatureStart), flipped.ToString(), token.AsSpan(signatureStart + 1))));
    }

    [Fact]
    public async Task AnAccessTokenIsNotAChallenge()
    {
        var user = NewUser();
        var accessToken = await _jwt.CreateTokenAsync(
        [
            new(ClaimTypes.NameIdentifier, user.Id),
            new("tenant_id", user.TenantId.ToString()),
            new("session_id", Guid.CreateVersion7().ToString())
        ]);

        Assert.False(_factory.Validate(user, accessToken));
    }

    [Fact]
    public async Task AChallengeIsNeverAcceptedAsAnAccessToken()
    {
        var token = await IssueAsync(NewUser());
        var bearer = new JwtBearerOptions();
        DependencyInjection.ConfigureJwtBearer(bearer, Settings);

        Assert.Throws<SecurityTokenInvalidAudienceException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(token, bearer.TokenValidationParameters, out _));

        Assert.Throws<SecurityTokenInvalidAudienceException>(() => _jwt.GetPrincipalFromToken(token, validateLifetime: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("a.b.c")]
    public void AMissingOrMalformedChallengeIsRefused(string? token) => Assert.False(_factory.Validate(NewUser(), token));

    [Fact]
    public void AnOversizedChallengeIsRefusedUnread() => Assert.False(_factory.Validate(NewUser(), new string('a', SignInChallengeFactory.MaxTokenLength + 1)));

    private async Task<string> IssueAsync(AppUser user) => (await _factory.CreateAsync(user, UserInfo(user))).Data!.Token;

    private static List<Claim> ChallengeClaims(AppUser user) =>
    [
        new(ClaimTypes.NameIdentifier, user.Id),
        new("tenant_id", user.TenantId.ToString()),
        new(SignInChallengeFactory.TempAuthClaim, "true"),
        new(SignInChallengeFactory.CredentialStampClaim, SingleUseCredential.Hash(user.SecurityStamp!))
    ];

    private static AppUser NewUser()
    {
        var email = $"{Guid.CreateVersion7():N}@example.test";
        return AppUser.Create(Guid.CreateVersion7(), null, email, "Test", "User", email, "+254700000000", "test-actor");
    }

    private static AppUserResponse UserInfo(AppUser user) => new(
        user.Id,
        user.UserName!,
        user.FirstName,
        user.LastName,
        "Test User",
        user.PhoneNumber,
        user.NationalId,
        user.Email!,
        "Unspecified",
        null,
        true,
        true,
        false,
        user.CreatedAt,
        null,
        [],
        user.TenantId,
        null,
        null);
}
