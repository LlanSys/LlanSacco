using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LS.Api.Features.Shared.Payments.Controllers;
using LS.Api.Features.Shared.Payments.Workers;
using LS.Application.Features.Shared.Payments.CommandHandlers;
using LS.Application.Features.Shared.Payments.CommandHandlers.Mpesa;
using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Features.Shared.Payments.Events;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations;
using LS.Infrastructure.Middleware;
using LS.Persistence.Common;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>
/// Provider reports reach the workspace whose payment they are about, not the default one, and one M-Pesa payment stays
/// one record whether its STK callback or its C2B confirmation arrives first. Requests come in on a shared API host, as
/// the providers send them: without a workspace selector.
/// </summary>
public sealed class PaymentWorkspaceTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string SigningSecret = "demo-signing-secret";
    private const string Receipt = "DEMORCPT01";
    private const string LostCheckout = "ws_CO_demo_lost";
    private static readonly Guid Stamp = Guid.CreateVersion7();

    // The host workspace is the default one; the other is where reports used to get lost.
    private readonly Tenant _host = Workspace("host", TenantStatus.Active);
    private readonly Tenant _other = Workspace("other", TenantStatus.Active);
    private readonly Tenant _suspended = Workspace("suspended", TenantStatus.Suspended);
    private readonly List<object> _events = [];
    private readonly ProviderApi _provider = new();

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"payment_workspace_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Stk_callback_completes_the_payment_of_the_workspace_its_address_names()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");

        Assert.EndsWith($"/mobile-money/stk-callback/{_other.Id}/{payment.Id}", _provider.Sent("CallBackURL"), StringComparison.Ordinal);
        Assert.IsType<NotFoundResult>(await StkAsync(_suspended, payment, Receipt));
        await StkAsync(_host, payment, Receipt);
        Assert.Equal(PaymentStatus.Initiated, Assert.Single(await AllAsync()).Status);

        await StkAsync(_other, payment, Receipt);

        var stored = Assert.Single(await AllAsync());
        Assert.Equal(_other.Id, stored.TenantId);
        Assert.Equal(PaymentStatus.Success, stored.Status);
        Assert.Equal(Receipt, stored.ProviderReceipt);
    }

    [Fact]
    public async Task A_report_on_another_workspaces_host_is_refused()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");

        Assert.IsType<NotFoundResult>(await StkAsync(_other, payment, Receipt, requestHost: _host));

        Assert.Equal(PaymentStatus.Initiated, Assert.Single(await AllAsync()).Status);
    }

    [Fact]
    public async Task Each_workspace_records_payments_to_its_own_paybill_even_for_the_same_account_number()
    {
        await MigrateAsync();

        await C2bAsync(_host, "DEMOTX1", "MEMBER-1");
        await C2bAsync(_other, "DEMOTX2", "MEMBER-1");
        await C2bAsync(_other, "DEMOTX3", "MEMBER-1", shortCode: PayBillOf(_host));

        var rows = await AllAsync();
        Assert.Equal("DEMOTX1", Assert.Single(rows, row => row.TenantId == _host.Id).ProviderReceipt);
        Assert.Equal("DEMOTX2", Assert.Single(rows, row => row.TenantId == _other.Id).ProviderReceipt);
        Assert.All(rows, row => Assert.Equal("MEMBER-1", row.CustomerReference));
    }

    [Fact]
    public async Task A_receipt_cannot_be_recorded_twice_in_the_database()
    {
        await MigrateAsync();
        await C2bAsync(_host, Receipt, "MEMBER-1");

        await C2bAsync(_other, Receipt, "MEMBER-2");

        Assert.Equal(_host.Id, Assert.Single(await AllAsync()).TenantId);
        Assert.Single(_events);
    }

    [Fact]
    public async Task Worker_settles_the_waiting_payments_of_every_active_workspace()
    {
        await MigrateAsync();
        var hosts = await CheckoutAsync(_host, "Mpesa");
        var others = await CheckoutAsync(_other, "Mpesa");
        var suspended = await CheckoutAsync(_suspended, "Mpesa");

        await ReconcileAsync();

        var rows = await AllAsync();
        Assert.Equal(PaymentStatus.Success, rows.Single(row => row.Id == hosts.Id).Status);
        Assert.Equal(PaymentStatus.Success, rows.Single(row => row.Id == others.Id).Status);
        Assert.Equal(PaymentStatus.Initiated, rows.Single(row => row.Id == suspended.Id).Status);
        Assert.Equal([PayBillOf(_host), PayBillOf(_other)], _provider.QueriedShortCodes.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task One_workspaces_failure_does_not_stop_the_others()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");

        await ReconcileAsync(brokenWorkspace: _host.Id);

        Assert.Equal(PaymentStatus.Success, (await AllAsync()).Single(row => row.Id == payment.Id).Status);
    }

    [Fact]
    public async Task Stripe_webhook_completes_the_payment_of_the_workspace_that_opened_the_checkout()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Stripe");
        Assert.Equal(_other.Id.ToString(), _provider.Sent("metadata[workspace_id]"));

        Assert.False((await StripeAsync(payment, _suspended.Id.ToString())).IsSuccess);
        Assert.False((await StripeAsync(payment, "not-an-id")).IsSuccess);
        Assert.True((await StripeAsync(payment, _other.Id.ToString())).IsSuccess);

        Assert.Equal(PaymentStatus.Success, Assert.Single(await AllAsync()).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Both_reports_of_one_payment_give_one_record_in_either_order(bool callbackFirst)
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");
        Assert.Equal(payment.CustomerReference, _provider.Sent("AccountReference"));

        for (var delivery = 0; delivery < 2; delivery++)
        {
            if (callbackFirst)
            {
                await StkAsync(_other, payment, Receipt);
            }

            await C2bAsync(_other, Receipt, _provider.Sent("AccountReference"));

            if (!callbackFirst)
            {
                await StkAsync(_other, payment, Receipt);
            }
        }

        AssertOneRecord(payment, await AllAsync());
    }

    [Fact]
    public async Task A_confirmation_after_the_worker_adds_the_receipt_without_a_second_announcement()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");
        await ReconcileAsync();

        await C2bAsync(_other, Receipt, payment.CustomerReference);
        await StkAsync(_other, payment, Receipt);

        AssertOneRecord(payment, await AllAsync());
    }

    [Fact]
    public async Task The_callback_takes_over_a_confirmation_that_could_not_be_matched()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");

        await C2bAsync(_other, Receipt, "UNMATCHED");
        Assert.Equal(2, (await AllAsync()).Count);
        await StkAsync(_other, payment, Receipt);
        await C2bAsync(_other, Receipt, "UNMATCHED");

        AssertOneRecord(payment, await AllAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reports_that_race_still_give_one_record(bool callbackLoses)
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");
        Task Callback(IInterceptor? race) => StkAsync(_other, payment, Receipt, race: race);
        Task Confirmation(IInterceptor? race) => C2bAsync(_other, Receipt, "UNMATCHED", race: race);
        var race = new CompetingSave(() => callbackLoses ? Confirmation(null) : Callback(null));

        await (callbackLoses ? Callback(race) : Confirmation(race));

        Assert.True(race.Ran);
        AssertOneRecord(payment, await AllAsync());
    }

    [Fact]
    public async Task A_success_callback_for_a_payment_already_closed_as_failed_leaves_the_money_to_the_confirmation()
    {
        await MigrateAsync();
        var payment = await CheckoutAsync(_other, "Mpesa");
        await StkAsync(_other, payment, receipt: null, resultCode: 1);

        await StkAsync(_other, payment, Receipt);
        await C2bAsync(_other, Receipt, payment.CustomerReference);

        var rows = await AllAsync();
        Assert.Equal(PaymentStatus.Failed, rows.Single(row => row.Id == payment.Id).Status);
        Assert.Equal(Receipt, Assert.Single(rows, row => row.Id != payment.Id).ProviderReceipt);
    }

    [Theory]
    [InlineData(0, PaymentStatus.Success, typeof(PaymentCompletedEvent))]
    [InlineData(1032, PaymentStatus.Cancelled, typeof(PaymentCancelledEvent))]
    [InlineData(1, PaymentStatus.Failed, typeof(PaymentFailedEvent))]
    public async Task The_callback_settles_a_payment_whose_prompt_was_never_confirmed(int resultCode, PaymentStatus expected, Type announced)
    {
        await MigrateAsync();
        var payment = await UnconfirmedAsync();
        Assert.EndsWith($"/{payment.Id}", _provider.Sent("CallBackURL"), StringComparison.Ordinal);
        Assert.Empty(_events);

        for (var delivery = 0; delivery < 2; delivery++)
        {
            await StkAsync(
                _other, payment, resultCode == 0 ? Receipt : null, resultCode, checkout: LostCheckout, addressNamesPayment: true);
        }

        var stored = Assert.Single(await AllAsync());
        Assert.Equal(payment.Id, stored.Id);
        Assert.Equal(expected, stored.Status);
        Assert.Equal(LostCheckout, stored.ProviderReference);
        Assert.Equal(resultCode == 0 ? Receipt : null, stored.ProviderReceipt);
        Assert.Equal(announced, Assert.Single(_events).GetType());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Both_reports_of_an_unconfirmed_payment_give_one_record_in_either_order(bool callbackFirst)
    {
        await MigrateAsync();
        var payment = await UnconfirmedAsync();
        Task Callback() => StkAsync(_other, payment, Receipt, checkout: LostCheckout, addressNamesPayment: true);
        Task Confirmation() => C2bAsync(_other, Receipt, payment.CustomerReference);

        await (callbackFirst ? Callback() : Confirmation());
        await (callbackFirst ? Confirmation() : Callback());

        payment.SetProviderReference(LostCheckout);
        AssertOneRecord(payment, await AllAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_callback_that_arrives_before_mpesas_answer_is_kept(bool answerLost)
    {
        await MigrateAsync();
        _provider.Checkout = LostCheckout;
        _provider.LosePromptAnswer = answerLost;
        _provider.BeforePromptAnswer = async () =>
            await StkAsync(_other, Assert.Single(await AllAsync()), Receipt, checkout: LostCheckout, addressNamesPayment: true);

        var response = await InitiateAsync(_other, "Mpesa", 150m, "KES");

        Assert.True(response.IsSuccess);
        var stored = Assert.Single(await AllAsync());
        Assert.Equal(PaymentStatus.Success, stored.Status);
        Assert.Equal(Receipt, stored.ProviderReceipt);
        Assert.Equal(LostCheckout, stored.ProviderReference);
        Assert.IsType<PaymentCompletedEvent>(Assert.Single(_events));
    }

    [Fact]
    public async Task A_callback_settles_only_the_payment_it_is_about()
    {
        await MigrateAsync();
        var confirmed = await CheckoutAsync(_host, "Mpesa");
        var unconfirmed = await UnconfirmedAsync();

        // Another workspace's address, then a payment that already has a checkout of its own.
        await StkAsync(_host, unconfirmed, Receipt, checkout: LostCheckout, addressNamesPayment: true);
        await StkAsync(_host, confirmed, Receipt, checkout: LostCheckout, addressNamesPayment: true);

        var rows = await AllAsync();
        Assert.Equal(PaymentStatus.Initiated, rows.Single(row => row.Id == confirmed.Id).Status);
        Assert.Equal(PaymentStatus.Unconfirmed, rows.Single(row => row.Id == unconfirmed.Id).Status);
        Assert.Empty(_events);
    }

    [Theory]
    [InlineData(150.50, "KES")]
    [InlineData(150, "USD")]
    public async Task Mpesa_refuses_amounts_it_cannot_confirm(double amount, string currency)
    {
        await MigrateAsync();

        Assert.False((await InitiateAsync(_other, "Mpesa", (decimal)amount, currency)).IsSuccess);

        Assert.Empty(await AllAsync());
    }

    [Fact]
    public async Task A_workspace_without_its_own_paybill_cannot_start_mpesa_payments()
    {
        await MigrateAsync();

        Assert.False((await InitiateAsync(Workspace("unlisted", TenantStatus.Active), "Mpesa", 150m, "KES")).IsSuccess);

        Assert.Equal(0, _provider.Requests);
    }

    [Fact]
    public async Task The_upgrade_keeps_the_receipts_of_payments_already_recorded_from_confirmations()
    {
        await using var db = Migrations();
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_AddPaymentReceipt", StringComparison.Ordinal));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migrations[migrations.IndexOf(migration) - 1]);

        foreach (var (reference, provider, key, providerReference) in new[]
        {
            ("DIRECT", "Mpesa", "DEMOTX1", "DEMOTX1"),
            ("REQUESTED", "Mpesa", "client-key", "ws_CO_demo"),
            ("CARD", "Stripe", "same", "same"),
        })
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "PaymentRecords" ("Id", "TenantId", "Description", "CustomerReference", "Provider", "Status",
                    "ProviderReference", "IdempotencyKey", "Amount", "Currency", "IsDeleted", "CreatedAt", "CreatedBy")
                VALUES ({Guid.CreateVersion7()}, {_host.Id}, 'Demo', {reference}, {provider}, {(int)PaymentStatus.Success},
                    {providerReference}, {key}, 10, 'KES', FALSE, now(), 'demo')
                """);
        }

        await migrator.MigrateAsync(migration);

        var receipts = (await AllAsync()).Where(row => row.ProviderReceipt is not null);
        Assert.Equal("DEMOTX1", Assert.Single(receipts).ProviderReceipt);
    }

    private void AssertOneRecord(PaymentRecord payment, List<PaymentRecord> rows)
    {
        var stored = Assert.Single(rows);
        Assert.Equal(payment.Id, stored.Id);
        Assert.Equal(_other.Id, stored.TenantId);
        Assert.Equal(PaymentStatus.Success, stored.Status);
        Assert.Equal(Receipt, stored.ProviderReceipt);
        Assert.Equal(payment.ProviderReference, stored.ProviderReference);
        Assert.IsType<PaymentCompletedEvent>(Assert.Single(_events));
    }

    /// <summary>A prompt M-Pesa took, but whose answer, with the checkout ID, was lost.</summary>
    private async Task<PaymentRecord> UnconfirmedAsync()
    {
        _provider.LosePromptAnswer = true;
        Assert.False((await InitiateAsync(_other, "Mpesa", 150m, "KES")).IsSuccess);
        var payment = (await AllAsync()).Single(row => row.TenantId == _other.Id);
        Assert.Equal(PaymentStatus.Unconfirmed, payment.Status);
        Assert.Null(payment.ProviderReference);
        return payment;
    }

    private async Task<PaymentRecord> CheckoutAsync(Tenant workspace, string provider)
    {
        Assert.True((await InitiateAsync(workspace, provider, 150m, "KES")).IsSuccess);
        return (await AllAsync()).Single(row => row.TenantId == workspace.Id);
    }

    private async Task<AppResponse<PaymentInitiationResponse>> InitiateAsync(
        Tenant workspace, string provider, decimal amount, string currency)
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(workspace.Id, "demo");
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new InitiatePaymentCommand(new PaymentInitiationRequest(
            amount, currency, "Demo payment", "https://app.example.test/payments/success", "254700000000", provider)));
    }

    private Task<IActionResult> StkAsync(
        Tenant address,
        PaymentRecord payment,
        string? receipt,
        int resultCode = 0,
        Tenant? requestHost = null,
        IInterceptor? race = null,
        string? checkout = null,
        bool addressNamesPayment = false) =>
        OnSharedHostAsync(
            (controller, _) => controller.MpesaStkCallback(
            address.Id,
            addressNamesPayment ? payment.Id : null,
            Json(new
            {
                Body = new
                {
                    stkCallback = new
                    {
                        CheckoutRequestID = checkout ?? payment.ProviderReference,
                        ResultCode = resultCode,
                        ResultDesc = "Demo result",
                        CallbackMetadata = receipt is null ? null : new
                        {
                            Item = new object[]
                                {
                                    new { Name = "Amount", Value = 150 },
                                    new { Name = "MpesaReceiptNumber", Value = receipt },
                                    new { Name = "Balance" }
                                }
                        }
                    }
                }
            }),
            CancellationToken.None),
            requestHost,
            race);

    private Task<IActionResult> C2bAsync(
        Tenant address, string transaction, string account, string? shortCode = null, IInterceptor? race = null) =>
        OnSharedHostAsync(
            (controller, _) => controller.MpesaC2BConfirmation(
            address.Id,
            Json(new
            {
                TransID = transaction,
                BillRefNumber = account,
                TransAmount = "150.00",
                BusinessShortCode = shortCode ?? PayBillOf(address)
            }),
            CancellationToken.None),
            null,
            race);

    private async Task<AppResponse<PaymentWebhookVerificationResponse>> StripeAsync(PaymentRecord payment, string workspaceId)
    {
        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_demo",
            type = "checkout.session.completed",
            data = new
            {
                @object = new
                {
                    id = payment.ProviderReference,
                    client_reference_id = payment.CustomerReference,
                    payment_status = "paid",
                    metadata = new { workspace_id = workspaceId }
                }
            }
        });

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature = Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningSecret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}")));

        AppResponse<PaymentWebhookVerificationResponse>? response = null;
        await OnSharedHostAsync(async (_, sender) =>
        {
            response = await sender.Send(new ProcessPaymentWebhookCommand("Stripe", payload, $"t={timestamp},v1={signature}"));
            return new EmptyResult();
        });

        return response!;
    }

    private async Task<IActionResult> OnSharedHostAsync(
        Func<PaymentsController, ISender, Task<IActionResult>> act, Tenant? requestHost = null, IInterceptor? race = null)
    {
        await using var services = Services(race);
        await using var scope = services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };

        if (requestHost is not null)
        {
            http.Items[TenantResolutionMiddleware.ResolvedTenantItem] = requestHost.Id;
        }

        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        var controller = ActivatorUtilities.CreateInstance<PaymentsController>(scope.ServiceProvider);
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return await act(controller, scope.ServiceProvider.GetRequiredService<ISender>());
    }

    private async Task ReconcileAsync(Guid? brokenWorkspace = null)
    {
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(DateTimeOffset.UtcNow.AddMinutes(10));
        await using var services = Services(brokenWorkspace: brokenWorkspace);
        using var worker = new PaymentReconciliationWorker(services, clock, NullLogger<PaymentReconciliationWorker>.Instance);
        await worker.ReconcilePendingPaymentsAsync(CancellationToken.None);
    }

    private ServiceProvider Services(IInterceptor? race = null, Guid? brokenWorkspace = null)
    {
        var services = new ServiceCollection().AddLogging();

        // Workspaces, as the API registers them.
        var catalog = TenantIngressBoundaryTests.Repository(_host, _other, _suspended);
        catalog.FindByIdAsync(_host.Id, Arg.Any<CancellationToken>()).Returns(_host);
        var controlPlane = Substitute.For<IControlPlaneUnitOfWork>();
        controlPlane.TenantRepository.Returns(catalog);
        services.AddSingleton(controlPlane);
        services.AddHttpContextAccessor();
        services.AddSingleton(Options.Create(new OrgSettings { DefaultTenantId = _host.Id, DeploymentStampId = Stamp }));
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped<ICurrentTenantProvider, CurrentTenantProvider>();
        services.AddScoped<IWebhookWorkspace, WebhookWorkspace>();

        // Providers: the real gateways over a fake network.
        var mpesa = new MpesaPaymentSettings { CallbackUrlBase = "https://api.example.test" };

        foreach (var workspace in new[] { _host, _other, _suspended })
        {
            mpesa.Workspaces.Add(
                workspace.Id.ToString(),
                new MpesaWorkspaceSettings
                {
                    ConsumerKey = "demo",
                    ConsumerSecret = "demo",
                    PassKey = "demo",
                    ShortCode = PayBillOf(workspace)
                });
        }

        services.AddSingleton(Options.Create(new PaymentSettings
        {
            Mpesa = mpesa,
            Stripe = new StripePaymentSettings { SecretKey = "demo", WebhookSigningSecret = SigningSecret }
        }));

        services.ConfigureHttpClientDefaults(client => client
            .ConfigureHttpClient(http => http.BaseAddress = new Uri("https://provider.example.test"))
            .ConfigurePrimaryHttpMessageHandler(() => new ProviderApi.Handler(_provider)));

        services.AddHttpClient();
        services.AddSingleton(Substitute.For<IHostEnvironment>());
        services.AddScoped<NoOpPaymentGateway>();
        services.AddScoped<StripePaymentGateway>();
        services.AddScoped<MpesaPaymentGateway>();
        services.AddScoped<IMpesaC2BService>(provider => provider.GetRequiredService<MpesaPaymentGateway>());
        services.AddScoped<IPaymentGateway, RoutedPaymentGateway>();
        services.AddScoped<IPaymentProviderCatalog, PaymentProviderCatalog>();
        services.AddScoped<IPaymentWebhookVerifier, StripeWebhookVerifier>();

        // Persistence.
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddScoped(provider =>
        {
            var tenant = provider.GetRequiredService<ICurrentTenantProvider>();
            return brokenWorkspace is not null && tenant.TenantId == brokenWorkspace
                ? throw new InvalidOperationException("Demo failure.")
                : Open(tenant, race);
        });

        var implementations = typeof(SharedDBContext).Assembly.GetTypes();

        foreach (var contract in typeof(ISharedUnitOfWork).GetProperties().Select(property => property.PropertyType)
            .Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)))
        {
            services.AddScoped(contract, implementations.Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type)));
        }

        services.AddScoped<ISharedUnitOfWork, SharedUnitOfWork>();
        services.AddSingleton<IPublisher>(new EventRecorder(_events));
        services.AddScoped<ISender, HandlerSender>();
        return services.BuildServiceProvider();
    }

    private async Task MigrateAsync()
    {
        await using var db = Migrations();
        await db.Database.MigrateAsync();
    }

    private SharedPostgreSqlDBContext Migrations() => new(
        new DbContextOptionsBuilder<SharedPostgreSqlDBContext>().UseNpgsql(_connection).Options, Fixed(_host.Id), new Actor());

    private SharedDBContext Open(ICurrentTenantProvider tenant, IInterceptor? race = null) => new(
        new DbContextOptionsBuilder<SharedDBContext>().UseNpgsql(_connection).AddInterceptors(race is null ? [] : [race]).Options,
        tenant,
        new Actor());

    /// <summary>Every workspace's payments that are not deleted.</summary>
    private async Task<List<PaymentRecord>> AllAsync()
    {
        await using var db = Open(Fixed(_host.Id));
        return await db.PaymentRecords.IgnoreQueryFilters().Where(row => !row.IsDeleted).AsNoTracking().ToListAsync();
    }

    private static ICurrentTenantProvider Fixed(Guid tenantId)
    {
        var tenant = Substitute.For<ICurrentTenantProvider>();
        tenant.TenantId.Returns(tenantId);
        return tenant;
    }

    private string PayBillOf(Tenant workspace) => workspace == _host ? "600001" : workspace == _other ? "600002" : "600003";

    private static Tenant Workspace(string name, TenantStatus status) => new()
    {
        Identifier = name,
        DisplayName = name,
        HostName = $"{name}.example.test",
        CreatedBy = "demo",
        Status = status,
        DeploymentStampId = Stamp,
    };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);

    /// <summary>Runs the real handlers, created in the request's own scope as MediatR does.</summary>
    private sealed class HandlerSender(IServiceProvider services) : ISender
    {
        public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            (TResponse)(request switch
            {
                InitiatePaymentCommand command => (object)await Create<InitiatePaymentCommandHandler>().Handle(command, cancellationToken),
                ProcessMpesaStkCallbackCommand command => await Create<ProcessMpesaStkCallbackCommandHandler>().Handle(command, cancellationToken),
                ProcessMpesaC2BConfirmationCommand command => await Create<ProcessMpesaC2BConfirmationCommandHandler>().Handle(command, cancellationToken),
                ProcessPaymentWebhookCommand command => await Create<ProcessPaymentWebhookCommandHandler>().Handle(command, cancellationToken),
                _ => throw new NotSupportedException(request.GetType().Name)
            });

        private T Create<T>() => ActivatorUtilities.CreateInstance<T>(services);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class EventRecorder(List<object> published) : IPublisher
    {
        public Task Publish(object notification, CancellationToken cancellationToken = default)
        {
            published.Add(notification);
            return Task.CompletedTask;
        }

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification => Publish((object)notification, cancellationToken);
    }

    /// <summary>Answers like the providers and remembers what was sent to them.</summary>
    private sealed class ProviderApi
    {
        private string _lastRequest = string.Empty;

        public int Requests { get; private set; }

        public List<string> QueriedShortCodes { get; } = [];

        /// <summary>Runs after M-Pesa took the prompt and before it answers.</summary>
        public Func<Task>? BeforePromptAnswer { get; set; }

        public bool LosePromptAnswer { get; set; }

        public string? Checkout { get; set; }

        public string Sent(string field)
        {
            if (_lastRequest.StartsWith('{'))
            {
                using var json = JsonDocument.Parse(_lastRequest);
                return json.RootElement.EnumerateObject()
                    .Single(property => string.Equals(property.Name, field, StringComparison.OrdinalIgnoreCase))
                    .Value
                    .ToString();
            }

            return _lastRequest.Split('&').Select(pair => pair.Split('=').Select(WebUtility.UrlDecode).ToArray())
                .Single(pair => string.Equals(pair[0], field, StringComparison.Ordinal))[1]!;
        }

        public sealed class Handler(ProviderApi api) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                api.Requests++;
                var path = request.RequestUri!.AbsolutePath;
                var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
                object answer;

                if (path.Contains("oauth", StringComparison.Ordinal))
                {
                    answer = new { access_token = "demo", expires_in = "3599" };
                }
                else if (path.Contains("stkpushquery", StringComparison.Ordinal))
                {
                    using var json = JsonDocument.Parse(body);
                    api.QueriedShortCodes.Add(json.RootElement.GetProperty("BusinessShortCode").GetString()!);
                    answer = new { ResponseCode = "0", ResultCode = "0", ResultDesc = "Demo result" };
                }
                else if (path.Contains("stkpush", StringComparison.Ordinal))
                {
                    api._lastRequest = body;

                    if (api.BeforePromptAnswer is { } happens)
                    {
                        await happens();
                    }

                    if (api.LosePromptAnswer)
                    {
                        throw new HttpRequestException("Demo: the connection dropped.");
                    }

                    answer = new { CheckoutRequestID = api.Checkout ?? $"ws_CO_{Guid.CreateVersion7():N}", ResponseCode = "0", ResponseDescription = "Accepted" };
                }
                else
                {
                    api._lastRequest = body;
                    answer = new { id = $"cs_{Guid.CreateVersion7():N}", url = "https://provider.example.test/pay", status = "open" };
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(answer), Encoding.UTF8, "application/json")
                };
            }
        }
    }

    /// <summary>Commits someone else's save once, between this context's read and its first write.</summary>
    private sealed class CompetingSave(Func<Task> save) : SaveChangesInterceptor
    {
        public bool Ran { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Ran && eventData.Context!.ChangeTracker.HasChanges())
            {
                Ran = true;
                await save();
            }

            return result;
        }
    }

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => "demo-actor";
    }
}
