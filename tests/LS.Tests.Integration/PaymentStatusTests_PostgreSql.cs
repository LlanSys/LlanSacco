using System.Text.Json;
using LS.Api.Features.Shared.Payments.Workers;
using LS.Application.Features.Shared.Payments.CommandHandlers;
using LS.Application.Features.Shared.Payments.CommandHandlers.Mpesa;
using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Features.Shared.Payments.Events;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Persistence.Common;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>
/// A payment status reported by a provider must reach the database once: by callback, by webhook or by the reconciliation
/// worker. Repeated and late reports must neither count a payment twice nor change a final status.
/// </summary>
public sealed class PaymentStatusTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Checkout = "ws_CO_demo_1";
    private const string Reference = "BT-DEMO-1";

    private readonly Tenant _tenant = new();
    private readonly EventRecorder _events = new();

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"payment_status_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Theory]
    [InlineData(0, PaymentStatus.Success, typeof(PaymentCompletedEvent))]
    [InlineData(1032, PaymentStatus.Cancelled, typeof(PaymentCancelledEvent))]
    [InlineData(1, PaymentStatus.Failed, typeof(PaymentFailedEvent))]
    public async Task Stk_callback_is_saved_and_announced_once(int resultCode, PaymentStatus expected, Type announced)
    {
        var payment = await SeedAsync();

        Assert.True((await StkAsync(resultCode)).IsSuccess);
        Assert.True((await StkAsync(resultCode)).IsSuccess);

        var stored = await StoredAsync(payment.Id);
        Assert.Equal(expected, stored.Status);
        Assert.Equal("Demo result", stored.StatusMessage);
        Assert.Equal(announced, Assert.Single(_events.Published).GetType());
    }

    [Fact]
    public async Task A_late_stk_callback_does_not_undo_a_final_status()
    {
        var payment = await SeedAsync();
        await StkAsync(0);
        var final = await StoredAsync(payment.Id);

        Assert.True((await StkAsync(1032)).IsSuccess);

        var stored = await StoredAsync(payment.Id);
        Assert.Equal(PaymentStatus.Success, stored.Status);
        Assert.Equal(final.RowVersion, stored.RowVersion);
        Assert.IsType<PaymentCompletedEvent>(Assert.Single(_events.Published));
    }

    [Fact]
    public async Task An_stk_callback_that_loses_a_race_keeps_the_status_saved_first()
    {
        var payment = await SeedAsync();
        var race = new CompetingSave(() => SetStatusAsync(payment.Id, PaymentStatus.Success));

        Assert.True((await StkAsync(1032, race)).IsSuccess);

        Assert.True(race.Ran);
        Assert.Equal(PaymentStatus.Success, (await StoredAsync(payment.Id)).Status);
        Assert.Empty(_events.Published);
    }

    [Fact]
    public async Task C2b_confirmation_completes_the_waiting_payment_once()
    {
        var payment = await SeedAsync();

        Assert.True((await C2bAsync("DEMOTX1", Reference, "150.00")).IsSuccess);
        Assert.True((await C2bAsync("DEMOTX1", Reference, "150.00")).IsSuccess);

        var stored = Assert.Single(await AllAsync());
        Assert.Equal(payment.Id, stored.Id);
        Assert.Equal(PaymentStatus.Success, stored.Status);
        Assert.Equal("DEMOTX1", stored.ProviderReceipt);
        Assert.Equal(Checkout, stored.ProviderReference);
        Assert.IsType<PaymentCompletedEvent>(Assert.Single(_events.Published));
    }

    [Fact]
    public async Task C2b_confirmation_for_another_amount_is_recorded_without_completing_the_waiting_payment()
    {
        var payment = await SeedAsync();

        Assert.True((await C2bAsync("DEMOTX2", Reference, "1.00")).IsSuccess);

        Assert.Equal(PaymentStatus.Initiated, (await StoredAsync(payment.Id)).Status);
        var receipt = Assert.Single(await AllAsync(), row => row.Id != payment.Id);
        Assert.Equal(1m, receipt.Amount.Amount);
        Assert.Equal(PaymentStatus.Success, receipt.Status);
        Assert.Equal("DEMOTX2", receipt.ProviderReference);
        Assert.Contains(Reference, receipt.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unsolicited_c2b_payments_to_one_account_are_each_recorded_once()
    {
        await CreateDatabaseAsync();

        foreach (var transaction in new[] { "DEMOTX3", "DEMOTX4", "DEMOTX3" })
        {
            Assert.True((await C2bAsync(transaction, "MEMBER-1", "20.00")).IsSuccess);
        }

        Assert.Equal(["DEMOTX3", "DEMOTX4"], (await AllAsync()).Select(row => row.ProviderReference).Order(StringComparer.Ordinal));
        Assert.Equal(2, _events.Published.Count);
    }

    [Fact]
    public async Task Two_c2b_payments_racing_for_one_waiting_payment_are_both_recorded()
    {
        var payment = await SeedAsync();
        var race = new CompetingSave(async () => Assert.True((await C2bAsync("DEMOTX5", Reference, "150.00")).IsSuccess));

        Assert.True((await C2bAsync("DEMOTX6", Reference, "150.00", race)).IsSuccess);

        Assert.True(race.Ran);
        var rows = await AllAsync();
        Assert.Equal("DEMOTX5", rows.Single(row => row.Id == payment.Id).ProviderReceipt);
        Assert.Equal("DEMOTX6", Assert.Single(rows, row => row.Id != payment.Id).ProviderReference);
        Assert.Equal(2, _events.Published.Count);
    }

    [Fact]
    public async Task Two_unsolicited_c2b_payments_racing_for_one_account_are_both_recorded()
    {
        await CreateDatabaseAsync();
        var race = new CompetingSave(
            async () => Assert.True((await C2bAsync("DEMOTX7", "MEMBER-1", "20.00")).IsSuccess), EntityState.Added);

        Assert.True((await C2bAsync("DEMOTX8", "MEMBER-1", "20.00", race)).IsSuccess);

        Assert.True(race.Ran);
        Assert.Equal(["DEMOTX7", "DEMOTX8"], (await AllAsync()).Select(row => row.ProviderReference).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("checkout.session.completed", "paid", PaymentStatus.Success)]
    [InlineData("checkout.session.completed", "unpaid", PaymentStatus.Initiated)]
    [InlineData("checkout.session.async_payment_succeeded", "paid", PaymentStatus.Success)]
    [InlineData("checkout.session.async_payment_failed", "unpaid", PaymentStatus.Failed)]
    public async Task Webhook_status_is_saved_and_announced_once(string eventType, string paymentStatus, PaymentStatus expected)
    {
        var payment = await SeedAsync("Stripe");

        Assert.True((await WebhookAsync(eventType, paymentStatus)).IsSuccess);
        Assert.True((await WebhookAsync(eventType, paymentStatus)).IsSuccess);

        Assert.Equal(expected, (await StoredAsync(payment.Id)).Status);
        Assert.Equal(expected == PaymentStatus.Initiated ? 0 : 1, _events.Published.Count);
    }

    [Fact]
    public async Task A_late_webhook_does_not_undo_a_final_status()
    {
        var payment = await SeedAsync("Stripe");
        await WebhookAsync("checkout.session.completed", "paid");

        Assert.True((await WebhookAsync("checkout.session.async_payment_failed", "unpaid")).IsSuccess);

        Assert.Equal(PaymentStatus.Success, (await StoredAsync(payment.Id)).Status);
        Assert.Single(_events.Published);
    }

    [Theory]
    [InlineData("paid", PaymentStatus.Success)]
    [InlineData("Failed", PaymentStatus.Failed)]
    [InlineData("Cancelled", PaymentStatus.Cancelled)]
    [InlineData("unpaid", PaymentStatus.Initiated)]
    public async Task Reconciled_status_is_saved_and_announced_once(string reported, PaymentStatus expected)
    {
        var payment = await SeedAsync();

        await ReconcileAsync(_ => Task.FromResult(reported));
        await ReconcileAsync(_ => Task.FromResult(reported));

        Assert.Equal(expected, (await StoredAsync(payment.Id)).Status);
        Assert.Equal(expected == PaymentStatus.Initiated ? 0 : 1, _events.Published.Count);
    }

    [Fact]
    public async Task Reconciliation_keeps_a_callback_that_arrived_meanwhile_and_still_saves_the_other_payments()
    {
        var raced = await SeedAsync();
        var other = await SeedAsync(reference: "BT-DEMO-2", checkout: "ws_CO_demo_2");

        await ReconcileAsync(async checkout =>
        {
            if (string.Equals(checkout, Checkout, StringComparison.Ordinal))
            {
                await SetStatusAsync(raced.Id, PaymentStatus.Success);
            }

            return "Failed";
        });

        Assert.Equal(PaymentStatus.Success, (await StoredAsync(raced.Id)).Status);
        Assert.Equal(PaymentStatus.Failed, (await StoredAsync(other.Id)).Status);
        Assert.Equal(other.Id, Assert.IsType<PaymentFailedEvent>(Assert.Single(_events.Published)).PaymentRecordId);
    }

    [Fact]
    public async Task Payments_without_a_provider_answer_become_unconfirmed_and_do_not_hold_back_the_others()
    {
        // As left behind when the API stops while asking. One sweep takes 50 payments.
        var waiting = await SeedAsync();

        await using (var db = Open())
        {
            for (var number = 0; number < 60; number++)
            {
                db.PaymentRecords.Add(new PaymentRecord(
                    Guid.CreateVersion7(), new Money(150m, "KES"), "Demo payment", $"BT-LOST-{number}", "Mpesa")
                {
                    CreatedBy = "demo"
                });
            }

            await db.SaveChangesAsync();
        }

        var asked = new List<string>();

        for (var sweep = 0; sweep < 3; sweep++)
        {
            await ReconcileAsync(checkout =>
            {
                asked.Add(checkout);
                return Task.FromResult("paid");
            });
        }

        var rows = await AllAsync();
        Assert.Equal(PaymentStatus.Success, rows.Single(row => row.Id == waiting.Id).Status);
        Assert.Equal(60, rows.Count(row => row.Status == PaymentStatus.Unconfirmed));
        Assert.Equal([Checkout], asked);
        Assert.Single(_events.Published);
    }

    private async Task<AppResponse<string>> StkAsync(int resultCode, params IInterceptor[] interceptors)
    {
        await using var services = Services(interceptors);
        return await ActivatorUtilities.CreateInstance<ProcessMpesaStkCallbackCommandHandler>(services).Handle(
            new ProcessMpesaStkCallbackCommand(Json(new
            {
                Body = new { stkCallback = new { CheckoutRequestID = Checkout, ResultCode = resultCode, ResultDesc = "Demo result" } }
            })),
            CancellationToken.None);
    }

    private async Task<AppResponse<string>> C2bAsync(
        string transaction, string account, string amount, params IInterceptor[] interceptors)
    {
        await using var services = Services(interceptors);
        return await ActivatorUtilities.CreateInstance<ProcessMpesaC2BConfirmationCommandHandler>(services).Handle(
            new ProcessMpesaC2BConfirmationCommand(Json(new { TransID = transaction, BillRefNumber = account, TransAmount = amount })),
            CancellationToken.None);
    }

    private async Task<AppResponse<PaymentWebhookVerificationResponse>> WebhookAsync(string eventType, string paymentStatus)
    {
        await using var services = Services();
        var verifier = Substitute.For<IPaymentWebhookVerifier>();
        verifier.VerifyAsync(default!, default!, default!, default).ReturnsForAnyArgs(AppResponses.Success(
            "Verified.", new PaymentWebhookVerificationResponse("Stripe", "evt_demo", eventType, Reference, "cs_demo", paymentStatus)));

        return await ActivatorUtilities.CreateInstance<ProcessPaymentWebhookCommandHandler>(services, verifier).Handle(
            new ProcessPaymentWebhookCommand("Stripe", "{}", "demo"), CancellationToken.None);
    }

    private async Task ReconcileAsync(Func<string, Task<string>> reported)
    {
        var gateway = Substitute.For<IPaymentGateway>();
        gateway.GetStatusAsync(default!, default, default).ReturnsForAnyArgs(async call => AppResponses.Success(
            "Status.", new PaymentStatusResponse("Mpesa", call.ArgAt<string>(0), await reported(call.ArgAt<string>(0)), 150m, "KES")));

        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(DateTimeOffset.UtcNow.AddMinutes(10));
        await using var services = Services([], gateway);
        using var worker = new PaymentReconciliationWorker(services, clock, NullLogger<PaymentReconciliationWorker>.Instance);
        await worker.ReconcilePendingPaymentsAsync(CancellationToken.None);
    }

    private async Task CreateDatabaseAsync()
    {
        await using var db = Open();
        await db.Database.EnsureCreatedAsync();
    }

    private async Task<PaymentRecord> SeedAsync(string provider = "Mpesa", string reference = Reference, string checkout = Checkout)
    {
        await CreateDatabaseAsync();
        var payment = new PaymentRecord(Guid.CreateVersion7(), new Money(150m, "KES"), "Demo payment", reference, provider)
        {
            CreatedBy = "demo"
        };

        payment.SetProviderReference(checkout);
        await using var db = Open();
        db.PaymentRecords.Add(payment);
        await db.SaveChangesAsync();
        return payment;
    }

    private async Task SetStatusAsync(Guid id, PaymentStatus status)
    {
        await using var other = Open();
        (await other.PaymentRecords.SingleAsync(row => row.Id == id)).UpdateStatus(status);
        await other.SaveChangesAsync();
    }

    private async Task<PaymentRecord> StoredAsync(Guid id) => (await AllAsync()).Single(row => row.Id == id);

    private async Task<List<PaymentRecord>> AllAsync()
    {
        await using var db = Open();
        return await db.PaymentRecords.AsNoTracking().ToListAsync();
    }

    private SharedDBContext Open(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<SharedDBContext>().UseNpgsql(_connection).AddInterceptors(interceptors).Options, _tenant, new Actor());

    private ServiceProvider Services(IInterceptor[]? interceptors = null, IPaymentGateway? gateway = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IPublisher>(_events);
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddScoped(_ => Open(interceptors ?? []));

        // Which workspace a report belongs to is covered by PaymentWorkspaceTests_PostgreSql.
        var mpesa = Substitute.For<IMpesaC2BService>();
        mpesa.IsPaidToThisWorkspace(default).ReturnsForAnyArgs(true);
        services.AddSingleton(mpesa);
        services.AddSingleton(Substitute.For<IWebhookWorkspace>());
        var host = new LS.Domain.Features.ControlPlane.Tenants.Entities.Tenant
        {
            Id = _tenant.TenantId,
            Identifier = "demo",
            DisplayName = "Demo",
            HostName = "demo.example.test",
            CreatedBy = "demo",
            Status = TenantStatus.Active,
        };

        var catalog = TenantIngressBoundaryTests.Repository(host);
        catalog.FindByIdAsync(host.Id, Arg.Any<CancellationToken>()).Returns(host);
        var controlPlane = Substitute.For<IControlPlaneUnitOfWork>();
        controlPlane.TenantRepository.Returns(catalog);
        services.AddSingleton(controlPlane);
        services.AddSingleton(Options.Create(new OrgSettings { DefaultTenantId = host.Id }));
        services.AddScoped<BackgroundExecutionContext>();

        if (gateway is not null)
        {
            services.AddSingleton(gateway);
        }

        var implementations = typeof(SharedDBContext).Assembly.GetTypes();

        foreach (var contract in typeof(ISharedUnitOfWork).GetProperties().Select(property => property.PropertyType)
            .Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)))
        {
            services.AddScoped(contract, implementations.Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type)));
        }

        services.AddScoped<ISharedUnitOfWork, SharedUnitOfWork>();
        return services.BuildServiceProvider();
    }

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);

    /// <summary>Commits someone else's save once, between this context's read and its first write.</summary>
    private sealed class CompetingSave(Func<Task> save, EntityState state = EntityState.Modified) : SaveChangesInterceptor
    {
        public bool Ran { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Ran && eventData.Context!.ChangeTracker.Entries<PaymentRecord>().Any(entry => entry.State == state))
            {
                Ran = true;
                await save();
            }

            return result;
        }
    }

    private sealed class EventRecorder : IPublisher
    {
        public List<object> Published { get; } = [];

        public Task Publish(object notification, CancellationToken cancellationToken = default)
        {
            Published.Add(notification);
            return Task.CompletedTask;
        }

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification => Publish((object)notification, cancellationToken);
    }

    private sealed class Tenant : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = Guid.CreateVersion7();
    }

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => "demo-actor";
    }
}
