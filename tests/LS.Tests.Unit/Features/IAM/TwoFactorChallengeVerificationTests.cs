using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Utilities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// The authenticator and emailed-code sign-in steps are second factors: without the challenge token that the password
/// or external sign-in step issued for the same user, they refuse before looking at the code.
/// </summary>
public sealed class TwoFactorChallengeVerificationTests : IAsyncDisposable
{
    private const string EmailCode = "135791";
    private static readonly Guid TenantId = Guid.CreateVersion7();
    private readonly IIamUnitOfWork _uow = Substitute.For<IIamUnitOfWork>();
    private readonly ISessionService _sessions = Substitute.For<ISessionService>();
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    public TwoFactorChallengeVerificationTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantProvider(TenantId),
            new FixedActorProvider("test-actor")));

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddDistributedMemoryCache();
        services.AddIdentityCore<AppUser>(DependencyInjection.ConfigureIdentityOptions)
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddSignInManager();

        services.Configure<JwtSettings>(settings =>
        {
            settings.Secret = "two-factor-challenge-test-signing-key-0123456789abcdef0123456789";
            settings.Issuer = "https://issuer.test";
            settings.Audience = "https://audience.test";
        });

        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<SignInChallengeFactory>();
        services.AddSingleton(_uow);
        services.AddSingleton(_sessions);
        services.AddSingleton(Substitute.For<IClaimsService>());
        services.AddSingleton(Substitute.For<IEncryptionService>());
        services.AddSingleton(Substitute.For<MediatR.IPublisher>());
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
        _scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = _scope.ServiceProvider };

        // The InMemory provider has no transactions: run each transactional callback once.
        _uow.ExecuteInTransactionWithRetryAsync(
            Arg.Any<Func<Task<AppResponse<VerifyOtpResponse>>>>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<Func<AppResponse<VerifyOtpResponse>, bool>?>())
            .Returns(call => call.Arg<Func<Task<AppResponse<VerifyOtpResponse>>>>()());
    }

    private UserManager<AppUser> Users => _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    private SignInChallengeFactory Challenges => _scope.ServiceProvider.GetRequiredService<SignInChallengeFactory>();

    public static TheoryData<string> RefusedChallenges => ["none", "garbage", "another-user", "stale-stamp"];

    [Theory]
    [MemberData(nameof(RefusedChallenges))]
    public async Task AuthenticatorSignInIsRefusedWithoutThisUsersChallenge(string challenge)
    {
        var user = await AddUserAsync("totp@example.test");
        var token = await ChallengeAsync(user, challenge);

        var response = await TotpHandler().Handle(
            new VerifyOtpCommand(new VerifyOtpRequest { UserId = user.Id, Code = "123456", ChallengeToken = token }),
            CancellationToken.None);

        Assert.False(response.IsSuccess);
        Assert.Equal(ErrorType.Unauthorized, response.Error?.Type);
        await _uow.AppUserTotpSecretRepository.DidNotReceiveWithAnyArgs().GetActiveSecretByUserIdAsync(default!);
        await _sessions.DidNotReceiveWithAnyArgs().StageSessionAsync(default!, default, default!, default!, default!, default);
    }

    [Fact]
    public async Task AuthenticatorSetupIsRefusedWithoutTheUsersOwnSession()
    {
        var user = await AddUserAsync("setup@example.test");
        _uow.TempTotpSecretRepository.GetValidTempSecretByUserIdAsync(user.Id)
            .Returns(TempTotpSecret.Create(user.Id, "encrypted", DateTimeOffset.UtcNow.AddMinutes(10), user.Id));

        // Signed in as someone else, and then not at all.
        var http = _scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!;
        http.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                    new Claim(ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()),
                    new Claim("tenant_id", TenantId.ToString()),
                    new Claim("session_id", Guid.CreateVersion7().ToString())
                ],
            "test"));

        foreach (var caller in new[] { http.User, new ClaimsPrincipal(new ClaimsIdentity()) })
        {
            http.User = caller;
            var response = await TotpHandler().Handle(
                new VerifyOtpCommand(new VerifyOtpRequest { UserId = user.Id, Code = "123456" }),
                CancellationToken.None);

            Assert.False(response.IsSuccess);
            Assert.Equal(ErrorType.Unauthorized, response.Error?.Type);
        }

        await _uow.AppUserTotpSecretRepository.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }

    [Theory]
    [MemberData(nameof(RefusedChallenges))]
    public async Task EmailedLoginCodeIsRefusedWithoutThisUsersChallengeAndIsNotSpent(string challenge)
    {
        var user = await AddUserAsync("email@example.test");
        var token = await ChallengeAsync(user, challenge);
        await StoreEmailCodeAsync(user, "Login");

        var response = await EmailHandler().Handle(
            new VerifyEmailOtpCommand(new VerifyEmailOtpRequest { UserId = user.Id, Code = EmailCode, Purpose = "Login", ChallengeToken = token }),
            CancellationToken.None);

        Assert.False(response.IsSuccess);
        Assert.Equal(ErrorType.Unauthorized, response.Error?.Type);
        Assert.NotNull(await Cache.GetStringAsync(CacheKeys.EmailOtp(user.Id)));
        Assert.Null(await Cache.GetStringAsync(CacheKeys.EmailOtpAttempts(user.Id)));
    }

    [Theory]
    [MemberData(nameof(RefusedChallenges))]
    public async Task ALoginCodeIsSentOnlyWithThisUsersChallenge(string challenge)
    {
        var user = await AddUserAsync("send@example.test");
        var token = await ChallengeAsync(user, challenge);

        var refused = await SendHandler().Handle(
            new SendEmailOtpCommand(new SendEmailOtpRequest { UserId = user.Id, Purpose = "Login", ChallengeToken = token }),
            CancellationToken.None);

        Assert.False(refused.IsSuccess);
        Assert.Equal(ErrorType.Unauthorized, refused.Error?.Type);
        Assert.Null(await Cache.GetStringAsync(CacheKeys.EmailOtp(user.Id)));

        var sent = await SendHandler().Handle(
            new SendEmailOtpCommand(new SendEmailOtpRequest
            {
                UserId = user.Id,
                Purpose = "Login",
                ChallengeToken = (await Challenges.CreateAsync(user, UserInfo(user))).Data!.Token
            }),
            CancellationToken.None);

        Assert.True(sent.IsSuccess, sent.Message);
        Assert.NotNull(await Cache.GetStringAsync(CacheKeys.EmailOtp(user.Id)));
    }

    [Theory]
    [InlineData("PasswordReset")]
    [InlineData("EmailConfirmation")]
    public async Task OtherCodesAreSentOnlyByTheServersOwnFlows(string purpose)
    {
        var user = await AddUserAsync($"{purpose}@example.test");

        var refused = await SendHandler().Handle(
            new SendEmailOtpCommand(new SendEmailOtpRequest { UserId = user.Id, Purpose = purpose }),
            CancellationToken.None);

        Assert.Equal(ErrorType.Forbidden, refused.Error?.Type);
        Assert.Null(await Cache.GetStringAsync(CacheKeys.EmailOtp(user.Id)));

        var sent = await SendHandler().Handle(
            new SendEmailOtpCommand(new SendEmailOtpRequest { UserId = user.Id, Purpose = purpose }, FromServerFlow: true),
            CancellationToken.None);

        Assert.True(sent.IsSuccess, sent.Message);
    }

    [Fact]
    public async Task EmailConfirmationCodesNeedNoSignInChallenge()
    {
        var user = await AddUserAsync("confirm@example.test");
        await StoreEmailCodeAsync(user, "EmailConfirmation");

        var response = await EmailHandler().Handle(
            new VerifyEmailOtpCommand(new VerifyEmailOtpRequest { UserId = user.Id, Code = EmailCode, Purpose = "EmailConfirmation" }),
            CancellationToken.None);

        Assert.True(response.IsSuccess, response.Message);
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    private IDistributedCache Cache => _scope.ServiceProvider.GetRequiredService<IDistributedCache>();

    private VerifyTotpCode TotpHandler() => ActivatorUtilities.CreateInstance<VerifyTotpCode>(_scope.ServiceProvider);

    private SendEmailOtp SendHandler() => ActivatorUtilities.CreateInstance<SendEmailOtp>(_scope.ServiceProvider);

    private VerifyEmailOtp EmailHandler() => ActivatorUtilities.CreateInstance<VerifyEmailOtp>(_scope.ServiceProvider);

    private async Task<string?> ChallengeAsync(AppUser user, string challenge)
    {
        switch (challenge)
        {
            case "none":
                return null;
            case "garbage":
                return "not-a-challenge";
            case "another-user":
                var other = await AddUserAsync($"other-{Guid.CreateVersion7():N}@example.test");
                return (await Challenges.CreateAsync(other, UserInfo(other))).Data!.Token;
            default:
                var token = (await Challenges.CreateAsync(user, UserInfo(user))).Data!.Token;
                Assert.True((await Users.UpdateSecurityStampAsync(user)).Succeeded);
                return token;
        }
    }

    private Task StoreEmailCodeAsync(AppUser user, string purpose)
    {
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes($"{user.Id}:{purpose}:{EmailCode}")));
        return Cache.SetStringAsync(CacheKeys.EmailOtp(user.Id), hash);
    }

    private async Task<AppUser> AddUserAsync(string email)
    {
        var user = AppUser.Create(TenantId, null, email, "Test", "User", email, "+254700000000", "test-actor");
        user.IsActive = true;
        user.EmailConfirmed = true;
        user.TwoFactorEnabled = true;
        Assert.True((await Users.CreateAsync(user, "Known-Password1!")).Succeeded);
        return user;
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

    private sealed class FixedTenantProvider(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
