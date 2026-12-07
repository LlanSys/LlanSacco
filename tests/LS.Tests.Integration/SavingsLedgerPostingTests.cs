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
using LS.Domain.Features.Banking.Savings.Entities;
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
    public async Task Interest_posts_one_expense_per_product_and_matches_member_balances()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000);
        await DepositAsync(_savings, 2000, Guid.CreateVersion7());
        await DepositAsync(_deposits, 500);
        await RunInterestAsync();
        await RunInterestAsync(); // the day is already credited
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(2, (await MemberMoneyJournalsAsync()).Count(journal => journal.ReferenceNumber.StartsWith("SAV-INT-", StringComparison.Ordinal)));
        Assert.Equal(3.50m, await NetAsync("5200"));
        Assert.Equal(-3003m, await NetAsync("2010"));
        Assert.Equal(-500.50m, await NetAsync("2000"));
        Assert.Equal(3500m, await NetAsync("1010")); // interest moves no cash

        await using var scope = _services.CreateAsyncScope();
        var accounts = await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts.ToListAsync();
        Assert.Equal(3503.50m, accounts.Sum(account => account.Balance));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Interest_uses_the_mapped_interest_account_when_there_is_one(bool hasInterestAccount)
    {
        await MapAsync(LedgerAccountSubjects.SavingsProduct, _savings.Id, "2020", hasInterestAccount ? "5100" : null);
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000);
        await RunInterestAsync();
        await DeliverAllAsync();

        Assert.Equal(-1001m, await NetAsync("2020"));
        Assert.Equal(hasInterestAccount ? 1m : 0m, await NetAsync("5100"));
        Assert.Equal(hasInterestAccount ? 0m : 1m, await NetAsync("5200"));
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

    private async Task RunInterestAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await ActivatorUtilities.CreateInstance<CalculateSavingsInterestJob>(scope.ServiceProvider).ExecuteAsync(CancellationToken.None);
    }

    private async Task PurchaseSharesAsync(decimal amount, string? reference)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new PurchaseSharesCommand(_member, _shares.Id, amount, null, reference));

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private async Task DepositAsync(SavingsProduct product, decimal amount, Guid? member = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new DepositSavingsCommand(new DepositSavingsRequest(member ?? _member, product.Id, amount, null, null)));

        Assert.True(result.IsSuccess, result.Error?.Message);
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
        actor.ActorId.Returns(ActorId);

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(tenant);
        services.AddSingleton(actor);
        services.AddSingleton(TimeProvider.System);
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
