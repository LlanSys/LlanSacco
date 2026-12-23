extern alias Blazor;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Blazor::LS.UI.Blazor.Configuration;
using Blazor::LS.UI.Blazor.Features.IAM.Users.Implementations;
using Blazor::LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Implementations;
using Blazor::LS.UI.Blazor.Features.Shared.Payments.Contracts.Implementations;
using LS.Application.Features.Shared.Payments.CommandHandlers;
using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations;
using LS.Persistence.Common;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Dtos.Utilities;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using LS.Tests.Integration.TestFixtures;
using LS.UI.Rcl.Features.IAM.Users.Contracts.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>
/// One submission of the payments page sends at most one prompt to the customer's phone, whichever connection drops, and
/// its answer says what really happened. The real web client, handler, gateway and HTTP retry settings run over a fake
/// M-Pesa.
/// </summary>
public sealed class PaymentInitiationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IDisposable
{
    private const string Key = "demo-submission";
    private const string ProviderError = """{"requestId":"demo-request","errorCode":"400.002.02","errorMessage":"Bad Request - Invalid PhoneNumber 254700000000"}""";

    private readonly WorkspaceId _workspace = new();
    private readonly FakeMpesa _mpesa = new();
    private readonly LogRecorder _logs = new();

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"payment_initiation_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task An_answer_lost_on_the_way_to_the_page_does_not_send_a_second_prompt()
    {
        await CreateDatabaseAsync();
        using var api = new ApiConnection(request => InitiateAsync(request)) { AnswersToLose = 1 };
        using var http = new HttpClient(api) { BaseAddress = new Uri("https://api.example.test") };

        var response = await Page(http).CreateCheckoutAsync(Request());

        Assert.True(response.IsSuccess);
        Assert.Equal(2, api.Requests.Count);
        Assert.Equal(1, _mpesa.Prompts);
        Assert.Single(await AllAsync());
    }

    [Fact]
    public async Task When_every_answer_is_lost_the_page_does_not_claim_that_nothing_was_sent()
    {
        await CreateDatabaseAsync();
        using var api = new ApiConnection(request => InitiateAsync(request)) { AnswersToLose = int.MaxValue };
        using var http = new HttpClient(api) { BaseAddress = new Uri("https://api.example.test") };

        var response = await Page(http).CreateCheckoutAsync(Request());

        Assert.False(response.IsSuccess);
        Assert.Contains("Check the payment history", response.Message, StringComparison.Ordinal);
        Assert.Equal(1, _mpesa.Prompts);
    }

    [Fact]
    public async Task Each_submission_has_its_own_key()
    {
        await CreateDatabaseAsync();
        using var api = new ApiConnection(request => InitiateAsync(request));
        using var http = new HttpClient(api) { BaseAddress = new Uri("https://api.example.test") };
        var page = Page(http);

        await page.CreateCheckoutAsync(Request());
        await page.CreateCheckoutAsync(Request());

        Assert.All(api.Requests, request => Assert.False(string.IsNullOrWhiteSpace(request.IdempotencyKey)));
        Assert.Equal(2, api.Requests.Select(request => request.IdempotencyKey).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(2, _mpesa.Prompts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task A_prompt_is_never_sent_to_mpesa_again_automatically(HttpStatusCode? failure)
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => failure is null
            ? throw new HttpRequestException("Demo: the connection dropped.")
            : Task.FromResult(new HttpResponseMessage(failure.Value));

        var response = await InitiateAsync(Request(Key));

        Assert.False(response.IsSuccess);
        Assert.Equal(1, _mpesa.Prompts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task A_prompt_that_mpesa_may_have_sent_is_not_reported_as_refused(HttpStatusCode? failure)
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => failure is null
            ? throw new HttpRequestException("Demo: the connection dropped.")
            : Task.FromResult(new HttpResponseMessage(failure.Value));

        var response = await InitiateAsync(Request(Key));

        Assert.Contains("may still receive a prompt", response.Error!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(HttpStatusCode.GatewayTimeout, ProviderError)]
    [InlineData(HttpStatusCode.RequestTimeout, "")]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public async Task A_payment_mpesa_may_have_started_is_saved_as_unconfirmed(HttpStatusCode? status, string? body)
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => status is null
            ? throw new HttpRequestException("Demo: the connection dropped.")
            : Task.FromResult(new HttpResponseMessage(status.Value) { Content = new StringContent(body!) });

        var response = await InitiateAsync(Request(Key));
        var replay = await InitiateAsync(Request(Key));

        Assert.Equal(ErrorCodes.PaymentUnconfirmed, response.Error!.Code);
        Assert.Equal(ErrorType.Conflict, response.Error.Type);
        Assert.Equal(ErrorType.Conflict, replay.Error!.Type);
        var stored = Assert.Single(await AllAsync());
        Assert.Equal(PaymentStatus.Unconfirmed, stored.Status);
        Assert.Contains("may still receive a prompt", stored.StatusMessage, StringComparison.Ordinal);
        Assert.Equal(1, _mpesa.Prompts);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_payment_mpesa_refused_is_saved_as_failed(HttpStatusCode status)
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(ProviderError) });

        Assert.Equal(ErrorType.BusinessRule, (await InitiateAsync(Request(Key))).Error!.Type);

        Assert.Equal(PaymentStatus.Failed, Assert.Single(await AllAsync()).Status);
    }

    [Fact]
    public async Task A_caller_who_disconnects_during_the_prompt_can_still_learn_its_result()
    {
        await CreateDatabaseAsync();
        using var caller = new CancellationTokenSource();
        _mpesa.Answer = async cancellationToken =>
        {
            await caller.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return FakeMpesa.Accepted();
        };

        await InitiateAsync(Request(Key), cancellationToken: caller.Token);
        var replay = await InitiateAsync(Request(Key));

        Assert.True(replay.IsSuccess);
        Assert.Equal((await AllAsync()).Single().ProviderReference, replay.Data!.PaymentReference);
        Assert.Equal(1, _mpesa.Prompts);
    }

    [Fact]
    public async Task Two_copies_of_one_submission_arriving_together_send_one_prompt()
    {
        await CreateDatabaseAsync();
        var race = new CompetingSave(async () => Assert.True((await InitiateAsync(Request(Key))).IsSuccess));

        var response = await InitiateAsync(Request(Key), race);

        Assert.True(race.Ran);
        Assert.True(response.IsSuccess);
        Assert.Equal(1, _mpesa.Prompts);
        Assert.Single(await AllAsync());
    }

    [Fact]
    public async Task A_replay_of_a_refused_payment_is_not_reported_as_started()
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => Task.FromResult(FakeMpesa.Refused());
        Assert.False((await InitiateAsync(Request(Key))).IsSuccess);

        var replay = await InitiateAsync(Request(Key));

        Assert.False(replay.IsSuccess);
        Assert.Equal(ErrorType.BusinessRule, replay.Error!.Type);
        Assert.Equal(1, _mpesa.Prompts);
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated, true)]
    [InlineData(PaymentStatus.Success, true)]
    [InlineData(PaymentStatus.Failed, false)]
    [InlineData(PaymentStatus.Cancelled, false)]
    public async Task A_replay_is_answered_from_what_became_of_the_payment(PaymentStatus status, bool started)
    {
        await CreateDatabaseAsync();
        Assert.True((await InitiateAsync(Request(Key))).IsSuccess);

        await using (var db = Open())
        {
            (await db.PaymentRecords.SingleAsync()).UpdateStatus(status);
            await db.SaveChangesAsync();
        }

        var replay = await InitiateAsync(Request(Key));

        Assert.Equal(started, replay.IsSuccess);
        Assert.Equal(1, _mpesa.Prompts);
    }

    [Fact]
    public async Task A_replay_of_a_payment_without_a_provider_answer_is_unconfirmed_and_sends_nothing()
    {
        await CreateDatabaseAsync();

        await using (var db = Open())
        {
            var request = Request(Key);
            db.PaymentRecords.Add(new PaymentRecord(
                Guid.CreateVersion7(), new(request.Amount, request.Currency), request.Description, "BTDEMO1", "Mpesa", Key)
            {
                CreatedBy = "demo"
            });

            await db.SaveChangesAsync();
        }

        var replay = await InitiateAsync(Request(Key));

        Assert.False(replay.IsSuccess);
        Assert.Equal(ErrorType.Conflict, replay.Error!.Type);
        Assert.Equal(0, _mpesa.Prompts);
    }

    [Fact]
    public async Task What_mpesa_says_about_a_refusal_is_not_shown_stored_or_logged()
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => Task.FromResult(FakeMpesa.Refused());
        var messages = new List<string?>();

        messages.Add((await InitiateAsync(Request(Key))).Error!.Message);
        messages.Add((await AllAsync()).Single().StatusMessage);

        await using (var services = Services())
        {
            var mpesa = services.GetRequiredService<MpesaPaymentGateway>();
            messages.Add((await mpesa.RegisterUrlsAsync()).Error!.Message);
            messages.Add((await mpesa.SimulatePaymentAsync(10m, "254700000000", "DEMO")).Error!.Message);
        }

        foreach (var text in messages.Concat(_logs.Lines))
        {
            Assert.NotNull(text);
            Assert.DoesNotContain("errorMessage", text, StringComparison.Ordinal);
            Assert.DoesNotContain("254700000000", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Invalid PhoneNumber", text, StringComparison.Ordinal);
        }

        Assert.All(messages, message => Assert.DoesNotContain("400.002.02", message, StringComparison.Ordinal));
        Assert.Equal(3, _logs.Lines.Count(line => line.Contains("400.002.02", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("<html>254700000000</html>")]
    [InlineData("""{"errorCode":"call 254700000000 now"}""")]
    [InlineData("""{"errorCode":254700000000}""")]
    [InlineData("[]")]
    [InlineData("")]
    public async Task An_error_code_is_logged_only_when_it_looks_like_one(string body)
    {
        await CreateDatabaseAsync();
        _mpesa.Answer = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(body) });

        Assert.False((await InitiateAsync(Request(Key))).IsSuccess);

        Assert.DoesNotContain(_logs.Lines, line => line.Contains("254700000000", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_history_filters_of_the_page_reach_the_api()
    {
        using var api = new HistoryApi();
        using var http = new HttpClient(api) { BaseAddress = new Uri("https://api.example.test") };

        await Page(http).GetHistoryAsync(new PaymentHistoryFilterRequest
        {
            PageSize = 50,
            Status = nameof(PaymentStatus.Unconfirmed),
            SearchTerm = "BT&1"
        });

        Assert.Equal("?pageSize=50&searchTerm=BT%261&status=Unconfirmed", api.Query);
    }

    public void Dispose() => _logs.Dispose();

    private static PaymentInitiationRequest Request(string? key = null) => new(
        150m, "KES", "Demo payment", "https://app.example.test/payments/success", "254700000000", "Mpesa", key);

    private static PaymentCheckoutService Page(HttpClient http)
    {
        var settings = Options.Create(new BackendApiSettings { TransientRetryDelayMilliseconds = 50 });
        var tokens = Substitute.For<ITokenStorage>();
        tokens.GetAsync().Returns(("demo", null, null));
        var client = new BackendApiClient(
            http,
            tokens,
            new FrontendTenantContext(),
            settings,
            NullLogger<BackendApiClient>.Instance);

        return new PaymentCheckoutService(client, settings);
    }

    private async Task<AppResponse<PaymentInitiationResponse>> InitiateAsync(
        PaymentInitiationRequest request, IInterceptor? race = null, CancellationToken cancellationToken = default)
    {
        await using var services = Services(race);
        return await ActivatorUtilities.CreateInstance<InitiatePaymentCommandHandler>(services)
            .Handle(new InitiatePaymentCommand(request), cancellationToken);
    }

    private ServiceProvider Services(IInterceptor? race = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(_logs));
        services.AddSingleton<ICurrentTenantProvider>(_workspace);

        // As the API registers them: its own retries for every client first, then the payment clients.
        services.ConfigureHttpClientDefaults(client => client.AddStandardResilienceHandler(
            options => options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(60)));

        LS.Infrastructure.Extensions.DependencyInjection.ConfigurePaymentGateways(services, new ConfigurationBuilder().Build());
        services.ConfigureHttpClientDefaults(client => client
            .ConfigurePrimaryHttpMessageHandler(() => new FakeMpesa.Handler(_mpesa)));

        var mpesa = new MpesaPaymentSettings { CallbackUrlBase = "https://api.example.test" };
        mpesa.Workspaces.Add(
            _workspace.TenantId.ToString(),
            new MpesaWorkspaceSettings
            {
                ConsumerKey = "demo",
                ConsumerSecret = "demo",
                PassKey = "demo",
                ShortCode = "600001"
            });

        services.AddSingleton(Options.Create(new PaymentSettings { Mpesa = mpesa }));
        services.AddSingleton(Substitute.For<IHostEnvironment>());
        services.AddScoped<NoOpPaymentGateway>();
        services.AddScoped<StripePaymentGateway>();
        services.AddScoped<MpesaPaymentGateway>();
        services.AddScoped<IPaymentGateway, RoutedPaymentGateway>();
        services.AddScoped<IPaymentProviderCatalog, PaymentProviderCatalog>();

        services.AddSingleton(Substitute.For<IPublisher>());
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddScoped(_ => Open(race));
        var implementations = typeof(SharedDBContext).Assembly.GetTypes();

        foreach (var contract in typeof(ISharedUnitOfWork).GetProperties().Select(property => property.PropertyType)
            .Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)))
        {
            services.AddScoped(contract, implementations.Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type)));
        }

        services.AddScoped<ISharedUnitOfWork, SharedUnitOfWork>();
        return services.BuildServiceProvider();
    }

    private async Task CreateDatabaseAsync()
    {
        await using var db = Open();
        await db.Database.EnsureCreatedAsync();
    }

    private async Task<List<PaymentRecord>> AllAsync()
    {
        await using var db = Open();
        return await db.PaymentRecords.AsNoTracking().ToListAsync();
    }

    private SharedDBContext Open(IInterceptor? race = null) => new(
        new DbContextOptionsBuilder<SharedDBContext>().UseNpgsql(_connection).AddInterceptors(race is null ? [] : [race]).Options,
        _workspace,
        new Actor());

    /// <summary>The connection between the web app and the API. The API does its work even when its answer is lost.</summary>
    private sealed class ApiConnection(
        Func<PaymentInitiationRequest, Task<AppResponse<PaymentInitiationResponse>>> api) : HttpMessageHandler
    {
        public int AnswersToLose { get; set; }

        public List<PaymentInitiationRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadFromJsonAsync<PaymentInitiationRequest>(cancellationToken);
            Requests.Add(body!);
            var answer = await api(body!);

            return Requests.Count <= AnswersToLose
                ? throw new HttpRequestException("Demo: the connection dropped.")
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer) };
        }
    }

    private sealed class HistoryApi : HttpMessageHandler
    {
        public string? Query { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Query = request.RequestUri!.Query;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
        }
    }

    private sealed class FakeMpesa
    {
        /// <summary>How M-Pesa answers everything except sign-in.</summary>
        public Func<CancellationToken, Task<HttpResponseMessage>> Answer { get; set; } = _ => Task.FromResult(Accepted());

        public int Prompts { get; private set; }

        public static HttpResponseMessage Accepted() => Json(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new
            {
                CheckoutRequestID = $"ws_CO_{Guid.CreateVersion7():N}",
                ResponseCode = "0",
                ResponseDescription = "Accepted"
            }));

        public static HttpResponseMessage Refused() => Json(HttpStatusCode.BadRequest, ProviderError);

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        public sealed class Handler(FakeMpesa mpesa) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var path = request.RequestUri!.AbsolutePath;

                if (path.Contains("oauth", StringComparison.Ordinal))
                {
                    return Json(HttpStatusCode.OK, """{"access_token":"demo","expires_in":"3599"}""");
                }

                if (path.Contains("stkpush/", StringComparison.Ordinal))
                {
                    mpesa.Prompts++;
                }

                return await mpesa.Answer(cancellationToken);
            }
        }
    }

    private sealed class CompetingSave(Func<Task> save) : SaveChangesInterceptor
    {
        public bool Ran { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Ran)
            {
                Ran = true;
                await save();
            }

            return result;
        }
    }

    private sealed class LogRecorder : ILoggerProvider, ILogger
    {
        public List<string> Lines { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Lines)
            {
                Lines.Add($"{formatter(state, exception)} {exception}");
            }
        }

        public void Dispose()
        {
        }
    }

    private sealed class WorkspaceId : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = Guid.CreateVersion7();
    }

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => "demo-actor";
    }
}
