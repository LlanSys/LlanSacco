using System.Linq.Expressions;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Contracts.Repositories;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;

namespace LS.Tests.Unit.Infrastructure.IAM;

/// <summary>
/// Passkey sign-in resolves the typed "Username or email" to the same account as password sign-in, gives one answer for
/// every refusal, and spends its challenge whatever the outcome.
/// </summary>
public sealed class PasskeySignInLookupTests
{
    private const string Refused = "Invalid login attempt.";

    private const string Spent = "Login options have expired or do not exist.";
    private const string Unreadable = "Invalid assertion response. Request new login options.";

    [Theory]
    [InlineData("amani.wanjiru")]
    [InlineData("AMANI.Wanjiru")]
    [InlineData("amani@jamii.example")]
    [InlineData("Amani@JAMII.Example")]
    [InlineData("  amani@jamii.example ")]
    public async Task User_name_or_email_in_any_case_finds_the_account(string typed)
    {
        using var fixture = new Fixture();
        var (user, passkey) = await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");

        var signIn = await fixture.SignInAsync(typed, passkey);

        // The account and its passkey were found, so the handler got as far as the signature, which fails here.
        Assert.Equal(Refused, signIn.Message);
        Assert.Equal(user.Id, fixture.SignatureCheckedFor);
    }

    [Fact]
    public async Task An_unknown_account_gets_the_generic_refusal()
    {
        using var fixture = new Fixture();
        var (_, passkey) = await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");

        fixture.AssertRefused(await fixture.SignInAsync("nobody@jamii.example", passkey));
    }

    [Fact]
    public async Task An_unregistered_passkey_gets_the_same_refusal_whoever_is_named()
    {
        using var fixture = new Fixture();
        await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");

        foreach (var typed in new[] { null, "amani.wanjiru", "nobody@jamii.example" })
        {
            fixture.AssertRefused(await fixture.SignInAsync(typed, [9, 9, 9]));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("amani.wanjiru")]
    public async Task An_account_that_may_not_sign_in_is_refused_before_the_signature_check(string? typed)
    {
        foreach (var change in new Action<AppUser>[] { user => user.EmailConfirmed = false, user => user.IsActive = false })
        {
            using var fixture = new Fixture();
            var (user, passkey) = await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");
            change(user);
            await fixture.SaveAsync();

            fixture.AssertRefused(await fixture.SignInAsync(typed, passkey));
        }
    }

    [Fact]
    public async Task A_failed_sign_in_spends_its_challenge()
    {
        using var fixture = new Fixture();
        var (_, passkey) = await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");
        var challenge = fixture.IssueChallenge();

        Assert.Equal(Refused, (await fixture.SignInAsync("nobody", passkey, challenge)).Message);
        Assert.Equal(Spent, (await fixture.SignInAsync("amani.wanjiru", passkey, challenge)).Message);
        Assert.Null(fixture.SignatureCheckedFor);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"id\":7}")]
    [InlineData("{\"id\":null}")]
    [InlineData("{\"id\":\"\"}")]
    [InlineData("{\"id\":\"not base64!\"}")]
    public async Task An_unreadable_answer_is_refused_and_spends_its_challenge(string json)
    {
        using var fixture = new Fixture();
        var (_, passkey) = await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");
        var challenge = fixture.IssueChallenge();
        using var answer = JsonDocument.Parse(json);

        var unreadable = await fixture.SendAsync("amani.wanjiru", challenge, answer.RootElement);

        Assert.False(unreadable.IsSuccess);
        Assert.Equal(Unreadable, unreadable.Message);
        Assert.Equal(Spent, (await fixture.SignInAsync("amani.wanjiru", passkey, challenge)).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_user_name_match_wins_over_another_accounts_email(bool namedAccountFirst)
    {
        // Both orders, because an either-or query returns whichever row the database reaches first.
        using var fixture = new Fixture();
        var firstAdded = await (namedAccountFirst ? AddNamedAsync() : AddEmailedAsync());
        var secondAdded = await (namedAccountFirst ? AddEmailedAsync() : AddNamedAsync());
        var (named, emailed) = namedAccountFirst ? (firstAdded, secondAdded) : (secondAdded, firstAdded);

        var otherPasskey = await fixture.SignInAsync("baraka@jamii.example", emailed.Passkey);

        Assert.Equal(Refused, otherPasskey.Message);
        Assert.Null(fixture.SignatureCheckedFor);

        var ownPasskey = await fixture.SignInAsync("baraka@jamii.example", named.Passkey);

        Assert.Equal(Refused, ownPasskey.Message);
        Assert.Equal(named.User.Id, fixture.SignatureCheckedFor);

        Task<(AppUser User, byte[] Passkey)> AddNamedAsync()
        {
            return fixture.AddUserWithPasskeyAsync("baraka@jamii.example", "first@jamii.example");
        }

        Task<(AppUser User, byte[] Passkey)> AddEmailedAsync()
        {
            return fixture.AddUserWithPasskeyAsync("baraka.otieno", "baraka@jamii.example");
        }
    }

    [Fact]
    public async Task An_email_shared_by_two_accounts_matches_neither()
    {
        // The database keeps emails unique within a workspace; this store drops that index to prove the handlers
        // refuse rather than pick one if two visible accounts ever share an email.
        using var fixture = new Fixture(allowDuplicateEmails: true);
        var first = await fixture.AddUserWithPasskeyAsync("first.user", "shared@jamii.example");
        var second = await fixture.AddUserWithPasskeyAsync("second.user", "shared@jamii.example");

        fixture.AssertRefused(await fixture.SignInAsync("shared@jamii.example", first.Passkey));
        fixture.AssertRefused(await fixture.SignInAsync("shared@jamii.example", second.Passkey));
    }

    [Fact]
    public async Task A_failed_passkey_check_logs_the_account_id_and_not_the_typed_text()
    {
        using var fixture = new Fixture();
        var (user, passkey) = await fixture.AddUserWithPasskeyAsync("amani.wanjiru", "amani@jamii.example");
        fixture.FailSignatureCheckWith(new InvalidOperationException("The signature is not valid."));

        await fixture.SignInAsync("Amani@jamii.example", passkey);

        var entry = Assert.Single(fixture.LogEntries);
        Assert.Contains(user.Id, entry, StringComparison.Ordinal);
        Assert.DoesNotContain("amani@jamii.example", entry, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("amani.wanjiru", entry, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly SignInLookupStore _store;
        private readonly IPasskeyService _passkeys = Substitute.For<IPasskeyService>();
        private readonly CapturingLogger _logger = new();
        private readonly HashSet<string> _challenges = new(StringComparer.Ordinal);
        private readonly LoginWithPasskey _login;

        public Fixture(bool allowDuplicateEmails = false)
        {
            _store = new SignInLookupStore(allowDuplicateEmails);
            var unitOfWork = Substitute.For<IIamUnitOfWork>();
            unitOfWork.ExecuteInTransactionWithRetryAsync(
                Arg.Any<Func<Task<AppResponse<LoginResponse>>>>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<Func<AppResponse<LoginResponse>, bool>?>())
                .Returns(call => call.Arg<Func<Task<AppResponse<LoginResponse>>>>()());

            var credentials = Substitute.For<IFido2CredentialRepository>();
            credentials.FindByCondition(Arg.Any<Expression<Func<Fido2Credential, bool>>>())
                .Returns(call => _store.Context.Fido2Credentials.AsNoTracking()
                    .Where(call.Arg<Expression<Func<Fido2Credential, bool>>>()));

            unitOfWork.Fido2CredentialRepository.Returns(credentials);
            var challenges = Substitute.For<IPasskeyChallengeRepository>();
            challenges.ConsumeAsync(Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(call => _challenges.Remove(call.Arg<string>()) ? "{}" : null);

            unitOfWork.PasskeyChallengeRepository.Returns(challenges);

            _passkeys.MakeAssertionAsync(
                Arg.Do<AppUser>(user => SignatureCheckedFor = user.Id),
                Arg.Any<JsonElement>(),
                Arg.Any<JsonElement>(),
                Arg.Any<byte[]>(),
                Arg.Any<uint>(),
                Arg.Any<CancellationToken>())
                .Returns((uint?)null);

            _login = new LoginWithPasskey(
                _store.Users,
                new HttpContextAccessor(),
                Substitute.For<IJwtService>(),
                Substitute.For<IClaimsService>(),
                Substitute.For<IServiceManager>(),
                unitOfWork,
                _passkeys,
                TimeProvider.System,
                Options.Create(new JwtSettings()),
                _logger);
        }

        public string? SignatureCheckedFor
        {
            get; private set;
        }

        public IReadOnlyList<string> LogEntries => _logger.Entries;

        public async Task<(AppUser User, byte[] Passkey)> AddUserWithPasskeyAsync(string userName, string email)
        {
            var user = await _store.AddUserAsync(userName, email, "SignInTest!234");
            var credentialId = Guid.CreateVersion7().ToByteArray();
            _store.Context.Fido2Credentials.Add(new Fido2Credential
            {
                UserId = user.Id,
                TenantId = user.TenantId,
                CredentialId = credentialId,
                UserHandle = Encoding.UTF8.GetBytes(user.Id),
                PublicKey = [1, 2, 3],
                CredType = "public-key",
                RegDate = DateTimeOffset.UnixEpoch,
                CreatedBy = user.Id
            });

            await SaveAsync();
            return (user, credentialId);
        }

        public Task<int> SaveAsync() => _store.Context.SaveChangesAsync();

        public void FailSignatureCheckWith(Exception exception)
        {
            _passkeys.MakeAssertionAsync(
                Arg.Any<AppUser>(),
                Arg.Any<JsonElement>(),
                Arg.Any<JsonElement>(),
                Arg.Any<byte[]>(),
                Arg.Any<uint>(),
                Arg.Any<CancellationToken>())
                .ThrowsAsync(exception);
        }

        public Guid IssueChallenge()
        {
            var correlationId = Guid.CreateVersion7();
            _challenges.Add($"PasskeyAssertion:{correlationId:D}");
            return correlationId;
        }

        public async Task<AppResponse<LoginResponse>> SignInAsync(string? typed, byte[] passkey, Guid? challenge = null)
        {
            var assertion = JsonSerializer.SerializeToElement(new
            {
                id = WebEncoders.Base64UrlEncode(passkey)
            });

            return await SendAsync(typed, challenge ?? IssueChallenge(), assertion);
        }

        public Task<AppResponse<LoginResponse>> SendAsync(string? typed, Guid challenge, JsonElement assertion)
        {
            // Start from nothing tracked, as a request does, so the handler must load what it needs.
            _store.Context.ChangeTracker.Clear();
            return _login.Handle(new LoginWithPasskeyCommand(typed, challenge, assertion), CancellationToken.None);
        }

        public void AssertRefused(AppResponse<LoginResponse> signIn)
        {
            Assert.False(signIn.IsSuccess);
            Assert.Equal(Refused, signIn.Message);
            Assert.Null(SignatureCheckedFor);
        }

        public void Dispose() => _store.Dispose();
    }

    private sealed class CapturingLogger : ILogger<LoginWithPasskey>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add($"{formatter(state, exception)} {exception}");
    }
}
