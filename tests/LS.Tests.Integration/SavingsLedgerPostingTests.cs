using System.Text.Json;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Savings.Jobs;
using LS.Application.Features.Banking.Shares.Commands;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.ControlPlane.Tenants.Jobs;
using LS.Infrastructure.Messaging.Consumers.Accounting;
using LS.Persistence.Features.Accounting;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Banking.DataContext;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using LS.Tests.Integration.TestFixtures;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>Runs real savings and share commands, delivers what they publish to Accounting, and reads the resulting ledger.</summary>
public sealed class SavingsLedgerPostingTests(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    // The tenant the standard chart of accounts is seeded for.
    private Guid _tenantId = new("0194f700-0000-7000-8000-000000000001");

    private readonly string _database = "savings_ledger_" + Guid.CreateVersion7().ToString("N");
    private readonly List<JournalPostingRequestedIntegrationEvent> _published = [];
    private readonly SavingsProduct _savings = SavingsProduct.Create("Ordinary", "ORD", 0, 0, true, 25, null, null, false, ActorId);
    private readonly SavingsProduct _deposits = SavingsProduct.Create("Deposits", "DEP", 0, 0, false, 0, null, null, true, ActorId);
    private readonly ShareProduct _shares = ShareProduct.Create("Shares", "SHR", 100, 1, ActorId);
    private readonly Guid _member = Guid.CreateVersion7();
    private ServiceProvider _services = null!;
    private string _actor = ActorId;
    private DateTimeOffset _now = DateTimeOffset.UtcNow;

    private const string ActorId = "00000000-0000-0000-0000-000000000001";

    public async Task InitializeAsync()
    {
        _services = BuildServices();
        await using var scope = _services.CreateAsyncScope();
        var banking = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        await banking.Database.EnsureCreatedAsync();
        banking.AddRange(_savings, _deposits, _shares);
        await banking.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _services.DisposeAsync();

    [Fact]
    public async Task Deposits_and_withdrawals_keep_the_ledger_equal_to_member_balances()
    {
        await DepositAsync(_savings, 1000);
        await DepositAsync(_deposits, 500);
        await WithdrawAsync(_savings, 300);
        await DeliverAllAsync();
        await DeliverAllAsync(); // a redelivery posts nothing more

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(3, (await MemberMoneyJournalsAsync()).Count);

        await using var scope = _services.CreateAsyncScope();
        var balances = await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .ToDictionaryAsync(account => account.SavingsProductId, account => account.Balance);

        Assert.Equal(675m, balances[_savings.Id]);
        Assert.Equal(-balances[_savings.Id], await NetAsync("2010"));
        Assert.Equal(-balances[_deposits.Id], await NetAsync("2000"));
        Assert.Equal(1200m, await NetAsync("1010"));
        Assert.Equal(-25m, await NetAsync("4100"));
    }

    [Fact]
    public async Task Mapped_accounts_replace_the_standard_ones()
    {
        await MapAsync(LedgerAccountSubjects.SavingsProduct, _savings.Id, "2020");
        await MapAsync(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, "1020");
        await MapAsync(LedgerAccountSubjects.FeeIncome, Guid.Empty, "4300");
        await DepositAsync(_savings, 1000);
        await WithdrawAsync(_savings, 300);
        await DeliverAllAsync();

        Assert.Equal(-675m, await NetAsync("2020"));
        Assert.Equal(700m, await NetAsync("1020"));
        Assert.Equal(-25m, await NetAsync("4300"));
        Assert.Equal(0m, await NetAsync("2010"));
    }

    [Fact]
    public async Task Daily_interest_is_a_cost_owed_to_members_and_missed_days_are_caught_up()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await DepositAsync(_savings, 2000, Guid.CreateVersion7(), new DateOnly(2025, 3, 3));
        await LockAllFundsAsync();

        await RunInterestAsync(new DateOnly(2025, 3, 3)); // records 2 March
        await RunInterestAsync(new DateOnly(2025, 3, 3)); // nothing new
        await RunInterestAsync(new DateOnly(2025, 3, 6)); // catches up 3, 4 and 5 March
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(10m, await NetAsync("5200")); // 1 + 3 + 3 + 3, although every shilling is held as a guarantee
        Assert.Equal(-10m, await NetAsync("2410"));
        Assert.Equal(-3000m, await NetAsync("2010")); // members are not paid daily
    }

    [Fact]
    public async Task Approved_yearly_interest_is_paid_once_less_tax_and_clears_what_was_owed()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2024, 12, 1));
        await DepositAsync(_savings, 1000, Guid.CreateVersion7(), new DateOnly(2025, 7, 2)); // 183 of 365 days
        await RunInterestAsync(new DateOnly(2025, 12, 31)); // one day's estimate: 2.00
        var runId = await PrepareAsync(2025, rate: 8, tax: 5, today: new DateOnly(2026, 2, 1));

        Assert.False((await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM 4/2026")))).IsSuccess); // the preparer
        Assert.False((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess); // not approved
        _actor = "00000000-0000-0000-0000-000000000002";
        Assert.True((await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM 4/2026")))).IsSuccess);
        Assert.True((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess);
        Assert.False((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess);
        await RunInterestAsync(new DateOnly(2026, 1, 2)); // the late estimate for 31 December is skipped; 1 January is recorded
        await DeliverAllAsync();
        await DeliverAllAsync();

        // 80.00 for the full year and 40.11 for 183 days; tax 4.00 and 2.01.
        Assert.Empty(await ErrorsAsync());
        Assert.Equal(122.11m, await NetAsync("5200")); // 120.11 for 2025 and 2.00 for 1 January
        Assert.Equal(-2m, await NetAsync("2410"));
        Assert.Equal(-6.01m, await NetAsync("2300"));
        Assert.Equal(-2114.10m, await NetAsync("2010"));

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        Assert.Equal([1038.10m, 1076m], (await db.SavingsAccounts.Select(account => account.Balance).ToListAsync()).Order());
        Assert.Equal(2, await db.SavingsTransactions.CountAsync(t => t.Type == SavingsTransactionType.Interest));
        Assert.Equal(2, await db.SavingsTransactions.CountAsync(t => t.Type == SavingsTransactionType.WithholdingTax));

        // Paying interest keeps every account's transactions equal to its balance.
        Assert.Equal(
            0,
            SavingsInterestMath.CountUnreconciled(
                await scope.ServiceProvider.GetRequiredService<IBankingUnitOfWork>().SavingsTransactionRepository.ListMovementsAsync(_savings.Id, default)));
    }

    [Fact]
    public async Task Approving_less_than_was_estimated_reverses_the_difference()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 100000, on: new DateOnly(2025, 12, 30));
        await RunInterestAsync(new DateOnly(2025, 12, 31));
        await RunInterestAsync(new DateOnly(2026, 1, 1)); // estimates 100.00 a day
        var runId = await PrepareAsync(2025, rate: 3.65m, tax: 0, today: new DateOnly(2026, 2, 1));
        _actor = "00000000-0000-0000-0000-000000000002";
        Assert.True((await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM")))).IsSuccess);
        Assert.True((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess);
        await DeliverAllAsync();

        Assert.Equal(20m, await NetAsync("5200"));
        Assert.Equal(0m, await NetAsync("2410"));
        Assert.Equal(-100020m, await NetAsync("2010"));
        var adjustment = Assert.Single(await MemberMoneyJournalsAsync(), j => j.ReferenceNumber.StartsWith("SAV-INA-", StringComparison.Ordinal));
        Assert.Equal(new DateOnly(2025, 12, 31), SavingsInterestMath.KenyaDate(adjustment.TransactionDate));
    }

    [Fact]
    public async Task Interest_cannot_be_prepared_early_twice_or_from_balances_that_do_not_add_up()
    {
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 1, 1));
        _now = At(new DateOnly(2025, 12, 31));
        Assert.False((await SendAsync(Prepare(2025))).IsSuccess);
        _now = At(new DateOnly(2026, 1, 1));
        var first = await SendAsync(Prepare(2025));
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.False((await SendAsync(Prepare(2025))).IsSuccess);

        Assert.True((await SendAsync(new CancelSavingsInterestCommand(first.Data))).IsSuccess);
        Assert.True((await SendAsync(Prepare(2025))).IsSuccess);

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .ExecuteUpdateAsync(set => set.SetProperty(account => account.Balance, 5000m));

        Assert.Contains("differs", (await SendAsync(Prepare(2024))).Error!.Message, StringComparison.Ordinal);

        PrepareSavingsInterestCommand Prepare(int year) => new(new(_savings.Id, year, 8, 5));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Interest_uses_the_mapped_interest_account_when_there_is_one(bool hasInterestAccount)
    {
        await MapAsync(LedgerAccountSubjects.SavingsProduct, _savings.Id, "2020", hasInterestAccount ? "5100" : null);
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await RunInterestAsync(new DateOnly(2025, 3, 2));
        await DeliverAllAsync();

        Assert.Equal(-1000m, await NetAsync("2020"));
        Assert.Equal(hasInterestAccount ? 1m : 0m, await NetAsync("5100"));
        Assert.Equal(hasInterestAccount ? 0m : 1m, await NetAsync("5200"));
    }

    [Fact]
    public async Task An_existing_workspace_receives_the_interest_payable_account()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Accounts
                .Where(account => account.AccountCode == "2410")
                .ExecuteDeleteAsync();
        }

        await SetUpAsync();
        await SetUpAsync();

        await using var check = _services.CreateAsyncScope();
        Assert.Equal(StandardChartOfAccounts.Accounts.Count, await check.ServiceProvider.GetRequiredService<AccountingDBContext>().Accounts.CountAsync());
    }

    [Fact]
    public async Task Share_purchases_raise_share_capital_and_repeats_and_transfers_post_nothing()
    {
        var buyer = Guid.CreateVersion7();
        await PurchaseSharesAsync(500, "SHARES-1");
        await PurchaseSharesAsync(500, "SHARES-1"); // the same payment sent twice
        await PurchaseSharesAsync(200, "SHARES-2");

        await using (var scope = _services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new TransferSharesCommand(_member, buyer, _shares.Id, 3, null));

            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(2, (await MemberMoneyJournalsAsync()).Count);
        Assert.Equal(700m, await NetAsync("1010"));
        Assert.Equal(-700m, await NetAsync("3000"));

        await using var check = _services.CreateAsyncScope();
        var holdings = await check.ServiceProvider.GetRequiredService<BankingDBContext>().Set<ShareAccount>().ToListAsync();
        Assert.Equal(700m, holdings.Sum(holding => holding.TotalValue));
    }

    [Fact]
    public async Task A_mapped_share_product_and_channel_replace_the_standard_accounts()
    {
        await MapAsync(LedgerAccountSubjects.ShareProduct, _shares.Id, "3200");
        await MapAsync(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, "1020");
        await PurchaseSharesAsync(500, null);
        await DeliverAllAsync();

        Assert.Equal(-500m, await NetAsync("3200"));
        Assert.Equal(500m, await NetAsync("1020"));
        Assert.Equal(0m, await NetAsync("3000"));
    }

    [Fact]
    public async Task An_unusable_account_is_reported_once_and_posts_after_it_is_fixed()
    {
        await SetActiveAsync("2010", false);
        await DepositAsync(_savings, 1000);
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Equal(AccountingIntegrationStatuses.Failed, Assert.Single(await ErrorsAsync()).Status);
        Assert.Empty(await MemberMoneyJournalsAsync());

        await SetActiveAsync("2010", true);
        await DeliverAllAsync();

        Assert.Equal(AccountingIntegrationStatuses.Resolved, Assert.Single(await ErrorsAsync()).Status);
        Assert.Equal(-1000m, await NetAsync("2010"));
    }

    [Fact]
    public async Task A_rejected_withdrawal_asks_for_no_journal()
    {
        await DepositAsync(_savings, 100);
        _published.Clear();

        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new WithdrawSavingsCommand(new WithdrawSavingsRequest(_member, _savings.Id, 100, null, null)));

        Assert.False(result.IsSuccess);
        Assert.Empty(_published);
    }

    [Fact]
    public async Task A_new_workspace_gets_its_own_chart_and_can_post_savings()
    {
        var firstWorkspace = _tenantId;
        _tenantId = Guid.CreateVersion7();
        var product = SavingsProduct.Create("Ordinary", "NEW", 0, 0, true, 25, null, null, false, ActorId);

        await using (var scope = _services.CreateAsyncScope())
        {
            var banking = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
            banking.Add(product);
            await banking.SaveChangesAsync();
        }

        await DepositAsync(product, 1000);
        await DeliverAllAsync();
        Assert.Single(await ErrorsAsync());

        await SetUpAsync();
        await SetUpAsync(); // later runs change nothing
        await DeliverAllAsync();

        Assert.Equal(AccountingIntegrationStatuses.Resolved, Assert.Single(await ErrorsAsync()).Status);
        Assert.Equal(-1000m, await NetAsync("2010"));
        Assert.Equal(1000m, await NetAsync("1010"));

        await using var check = _services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<AccountingDBContext>();
        Assert.Equal(StandardChartOfAccounts.Accounts.Count, await db.Accounts.CountAsync());
        Assert.Equal(4, await db.TransactionTypeGlMappings.CountAsync());
        Assert.Equal("1010", (await db.LedgerAccountMappings.Include(mapping => mapping.ControlAccount).SingleAsync()).ControlAccount!.AccountCode);
        Assert.Single(await db.Journals.ToListAsync()); // the deposit; a new workspace starts with no balances

        // The first workspace's identical posting rules and accounts are untouched.
        var newRules = await RulesAsync(_tenantId);
        Assert.Equal(await RulesAsync(firstWorkspace), newRules);
    }

    [Fact]
    public async Task A_workspace_with_accounts_is_left_alone()
    {
        await SetActiveAsync("2010", false);
        await SetUpAsync();

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        Assert.Equal(StandardChartOfAccounts.Accounts.Count, await db.Accounts.CountAsync());
        Assert.False((await db.Accounts.SingleAsync(account => account.AccountCode == "2010")).IsActive);
        Assert.Empty(await db.LedgerAccountMappings.ToListAsync());
    }

    private async Task SetUpAsync()
    {
        var job = new WorkspaceSetupJob(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<Hangfire.IBackgroundJobClient>(),
            Microsoft.Extensions.Options.Options.Create(new OrgSettings()));

        await job.RunAsync(_tenantId, CancellationToken.None);
    }

    private async Task<List<string>> RulesAsync(Guid tenantId)
    {
        _tenantId = tenantId;
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().TransactionTypeGlMappings
            .OrderBy(rule => rule.TransactionTypeCode)
            .Select(rule => rule.TransactionTypeCode + rule.DebitSideSource + rule.CreditSideSource + rule.FeeSideSource
                + rule.CreditAccount!.AccountCode + rule.FeeAccount!.AccountCode)
            .ToListAsync();
    }

    private async Task SetInterestRateAsync(decimal rate)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();

        foreach (var product in await db.Set<SavingsProduct>().ToListAsync())
        {
            product.InterestRate = rate;
        }

        await db.SaveChangesAsync();
    }

    private static DateTimeOffset At(DateOnly date) => new(date.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

    private async Task RunInterestAsync(DateOnly today)
    {
        _now = At(today);
        await using var scope = _services.CreateAsyncScope();
        await ActivatorUtilities.CreateInstance<CalculateSavingsInterestJob>(scope.ServiceProvider).ExecuteAsync(CancellationToken.None);
    }

    private async Task<Guid> PrepareAsync(int year, decimal rate, decimal tax, DateOnly today)
    {
        _now = At(today);
        var result = await SendAsync(new PrepareSavingsInterestCommand(new(_savings.Id, year, rate, tax)));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Data;
    }

    private async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task LockAllFundsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .ExecuteUpdateAsync(set => set.SetProperty(account => account.LockedFunds, account => account.Balance));
    }

    private async Task PurchaseSharesAsync(decimal amount, string? reference)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new PurchaseSharesCommand(_member, _shares.Id, amount, null, reference));

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private async Task DepositAsync(SavingsProduct product, decimal amount, Guid? member = null, DateOnly? on = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new DepositSavingsCommand(new DepositSavingsRequest(member ?? _member, product.Id, amount, null, null)));

        Assert.True(result.IsSuccess, result.Error?.Message);

        if (on is { } date)
        {
            var made = At(date);
            await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsTransactions
                .Where(transaction => transaction.SavingsAccountId == result.Data!.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(transaction => transaction.CreatedAt, made));
        }
    }

    private async Task WithdrawAsync(SavingsProduct product, decimal amount)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new WithdrawSavingsCommand(new WithdrawSavingsRequest(_member, product.Id, amount, null, null)));

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private async Task DeliverAllAsync()
    {
        foreach (var message in _published)
        {
            await using var scope = _services.CreateAsyncScope();
            var context = Substitute.For<ConsumeContext<JournalPostingRequestedIntegrationEvent>>();
            // The message crosses the broker and the dead-letter queue as JSON.
            context.Message.Returns(JsonSerializer.Deserialize<JournalPostingRequestedIntegrationEvent>(JsonSerializer.Serialize(message))!);
            context.MessageId.Returns(Guid.CreateVersion7());
            await scope.ServiceProvider.GetRequiredService<JournalPostingRequestedConsumer>().Consume(context);
        }
    }

    private async Task<decimal> NetAsync(string accountCode)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var accountId = (await db.Set<Account>().SingleAsync(account => account.AccountCode == accountCode)).Id;

        return (await MemberMoneyJournalsAsync()).SelectMany(journal => journal.Lines)
            .Where(line => line.AccountId == accountId)
            .Sum(line => line.Debit - line.Credit);
    }

    private async Task<List<Journal>> MemberMoneyJournalsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Set<Journal>()
            .Include(journal => journal.Lines)
            .Where(journal => journal.ReferenceNumber.StartsWith("SAV-") || journal.ReferenceNumber.StartsWith("SHR-"))
            .ToListAsync();
    }

    private async Task<List<AccountingIntegrationError>> ErrorsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Set<AccountingIntegrationError>().ToListAsync();
    }

    private async Task MapAsync(string subject, Guid subjectId, string accountCode, string? interestAccountCode = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var account = await db.Set<Account>().SingleAsync(a => a.AccountCode == accountCode);
        var interest = await db.Set<Account>().SingleOrDefaultAsync(a => a.AccountCode == interestAccountCode);
        db.Add(new LedgerAccountMapping
        {
            TenantId = _tenantId,
            Subject = subject,
            SubjectId = subjectId,
            ControlGlAccountId = account.Id,
            InterestGlAccountId = interest?.Id,
            CreatedBy = ActorId
        });

        await db.SaveChangesAsync();
    }

    private async Task SetActiveAsync(string accountCode, bool active)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        (await db.Set<Account>().SingleAsync(a => a.AccountCode == accountCode)).IsActive = active;
        await db.SaveChangesAsync();
    }

    private ServiceProvider BuildServices()
    {
        var tenant = Substitute.For<ICurrentTenantProvider>();
        tenant.TenantId.Returns(_ => _tenantId);
        var actor = Substitute.For<ICurrentActorProvider>();
        actor.ActorId.Returns(_ => _actor);

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(tenant);
        services.AddSingleton(actor);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_ => _now);
        services.AddSingleton(clock);
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped(_ => new BankingDBContext(Options<BankingDBContext>("_banking"), tenant, actor));
        services.AddScoped(_ => new AccountingDBContext(Options<AccountingDBContext>("_accounting"), tenant, actor));
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<DepositSavingsCommand>());
        services.AddSingleton<IContextEventPublisher<IBankingUnitOfWork>>(new RecordingPublisher(_published));
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddScoped<IWorkspaceSetup, ChartOfAccountsSetup>();
        services.AddScoped<JournalPostingRequestedConsumer>();

        var implementations = typeof(BankingDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(IBankingUnitOfWork), typeof(IAccountingUnitOfWork) }
            .SelectMany(unit => unit.GetProperties().Select(property => property.PropertyType).Append(unit)))
        {
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        return services.BuildServiceProvider();
    }

    private DbContextOptions<TContext> Options<TContext>(string suffix) where TContext : DbContext
    {
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _database + suffix };
        return new DbContextOptionsBuilder<TContext>().UseNpgsql(connection.ConnectionString).Options;
    }

    private sealed class RecordingPublisher(List<JournalPostingRequestedIntegrationEvent> published) : IContextEventPublisher<IBankingUnitOfWork>
    {
        public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class
        {
            if (message is JournalPostingRequestedIntegrationEvent journal)
            {
                published.Add(journal);
            }

            return Task.CompletedTask;
        }
    }
}
