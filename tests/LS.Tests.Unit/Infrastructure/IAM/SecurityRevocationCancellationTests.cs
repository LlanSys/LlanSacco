using System.Linq.Expressions;
using System.Security.Claims;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Contracts.Repositories;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using RefreshTokenHandler = LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers.RefreshToken;
using StoredRefreshToken = LS.Domain.Features.IAM.Users.Entities.RefreshToken;

namespace LS.Tests.Unit.Infrastructure.IAM;

/// <summary>
/// Revoking tokens is security work that must finish once started. A client that disconnects (a cancelled request token)
/// must not leave a signed-out user's tokens valid or a replayed refresh token's family alive.
/// </summary>
public sealed class SecurityRevocationCancellationTests : IDisposable
{
    private const string UserId = "user-1";

    private readonly IIamUnitOfWork _unit = Substitute.For<IIamUnitOfWork>();
    private readonly ITokenRepository _tokens = Substitute.For<ITokenRepository>();
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();
    private readonly List<CancellationToken> _seen = [];
    private readonly CancellationTokenSource _clientDisconnected = new();

    public SecurityRevocationCancellationTests()
    {
        _unit.TokenRepository.Returns(_tokens);
        _unit.SessionRepository.Returns(_sessions);
        _unit.ExecuteInTransactionWithRetryAsync(Arg.Any<Func<Task<bool>>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<Func<bool, bool>?>())
            .Returns(call =>
            {
                _seen.Add(call.ArgAt<CancellationToken>(3));
                return call.Arg<Func<Task<bool>>>()();
            });
        _unit.CompleteAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            _seen.Add(call.Arg<CancellationToken>());
            return Task.FromResult(1);
        });
        _tokens.RevokeAllUserTokensAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Do<CancellationToken>(_seen.Add))
            .Returns(Task.CompletedTask);
        _clientDisconnected.Cancel();
    }

    [Fact]
    public async Task Logout_revokes_the_users_tokens_even_when_the_client_has_disconnected()
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext!.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId)], "test"));
        var handler = new Logout(new QuietSignInManager(http), http, _unit, Substitute.For<MediatR.IPublisher>(), NullLogger<Logout>.Instance);

        await handler.Handle(new LogoutCommand(), _clientDisconnected.Token);

        await _tokens.Received(1).RevokeAllUserTokensAsync(UserId, "User signed out", Arg.Any<string?>(), Arg.Any<CancellationToken>());
        Assert.NotEmpty(_seen);
        Assert.All(_seen, token => Assert.False(token.CanBeCanceled));
    }

    [Fact]
    public async Task Logout_reads_and_revokes_the_session_even_when_the_client_has_disconnected()
    {
        var sessionId = Guid.CreateVersion7();
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext!.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, UserId), new Claim("session_id", sessionId.ToString())], "test"));
        _sessions.FirstOrDefaultAsync(Arg.Any<Expression<Func<AppUserSession, bool>>>(), Arg.Do<CancellationToken>(_seen.Add))
            .Returns((AppUserSession?)null);
        var handler = new Logout(new QuietSignInManager(http), http, _unit, Substitute.For<MediatR.IPublisher>(), NullLogger<Logout>.Instance);

        await handler.Handle(new LogoutCommand(), _clientDisconnected.Token);

        Assert.NotEmpty(_seen);
        Assert.All(_seen, token => Assert.False(token.CanBeCanceled));
    }

    [Fact]
    public async Task A_replayed_refresh_token_revokes_every_token_even_when_the_client_has_disconnected()
    {
        var used = StoredRefreshToken.Create(UserId, "stored-token", DateTimeOffset.UtcNow.AddDays(1), UserId);
        used.MarkAsUsed();
        var handler = BuildRefreshHandler(used);

        var response = await handler.Handle(
            new RefreshTokenCommand(new RefreshTokenRequest("access", "stored-token")), _clientDisconnected.Token);

        Assert.Equal("Refresh token has already been used", response.Message);
        await _tokens.Received(1).RevokeAllUserTokensAsync(UserId, "Token reuse detected", Arg.Any<string?>(), Arg.Any<CancellationToken>());
        Assert.NotEmpty(_seen);
        Assert.All(_seen, token => Assert.False(token.CanBeCanceled));
    }

    [Fact]
    public async Task An_expired_refresh_token_is_revoked_even_when_the_client_has_disconnected()
    {
        var expired = StoredRefreshToken.Create(UserId, "stored-token", DateTimeOffset.UtcNow.AddDays(-1), UserId);
        var handler = BuildRefreshHandler(expired);

        var response = await handler.Handle(
            new RefreshTokenCommand(new RefreshTokenRequest("access", "stored-token")), _clientDisconnected.Token);

        Assert.Equal("Refresh token has expired", response.Message);
        await _tokens.Received(1).RevokeRefreshTokenAsync(expired, "Token expired");
        Assert.NotEmpty(_seen);
        Assert.All(_seen, token => Assert.False(token.CanBeCanceled));
    }

    private RefreshTokenHandler BuildRefreshHandler(StoredRefreshToken stored)
    {
        var users = Substitute.For<UserManager<AppUser>>(
            Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null);
        var user = AppUser.Create(Guid.Parse("0194f700-0000-7000-8000-0000000000c1"), null, "ada", "Ada", "Wanjiru", "ada@example.test", "0700000000", "seed");
        user.IsActive = true;
        users.FindByIdAsync(UserId).Returns(user);
        var jwt = Substitute.For<IJwtService>();
        jwt.GetPrincipalFromToken("access", false).Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", UserId), new Claim("session_id", Guid.NewGuid().ToString())], "test")));
        var sessions = Substitute.For<ISessionService>();
        sessions.IsSessionValidAsync(Arg.Any<string>(), UserId, Arg.Any<CancellationToken>()).Returns(AppResponses.Success("ok", true));
        _tokens.FirstOrDefaultAsync(Arg.Any<Expression<Func<StoredRefreshToken, bool>>>(), Arg.Do<CancellationToken>(token =>
        {
            if (_unitEntered) _seen.Add(token);
        })).Returns(stored);
        _unit.ExecuteInTransactionWithRetryAsync(Arg.Any<Func<Task<bool>>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<Func<bool, bool>?>())
            .Returns(call =>
            {
                _seen.Add(call.ArgAt<CancellationToken>(3));
                _unitEntered = true;
                return call.Arg<Func<Task<bool>>>()();
            });

        return new RefreshTokenHandler(users, _unit, jwt, Substitute.For<IClaimsService>(), sessions,
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, Options.Create(new JwtSettings()),
            NullLogger<RefreshTokenHandler>.Instance);
    }

    private bool _unitEntered;

    public void Dispose() => _clientDisconnected.Dispose();

    private sealed class QuietSignInManager(IHttpContextAccessor http)
        : SignInManager<AppUser>(
            Substitute.For<UserManager<AppUser>>(Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null),
            http, Substitute.For<IUserClaimsPrincipalFactory<AppUser>>(), Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<AppUser>>.Instance, Substitute.For<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>(),
            Substitute.For<IUserConfirmation<AppUser>>())
    {
        public override Task SignOutAsync() => Task.CompletedTask;
    }
}
