using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Loans;
using LS.Application.Features.Loans.LoanProducts;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Features.ControlPlane.Tenants.Jobs;
using LS.Infrastructure.Messaging.Consumers.Accounting;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Loans.DataContext;
using LS.Tests.Integration.TestFixtures;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>A new workspace's loans post without anyone configuring the ledger.</summary>
public sealed class LoanLedgerSetupTests(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string ActorId = "00000000-0000-0000-0000-000000000001";

    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly string _database = "loan_ledger_" + Guid.CreateVersion7().ToString("N");
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        _services = BuildServices();
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LoansDBContext>().Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _services.DisposeAsync();

    [Fact]
    public async Task Loan_products_can_be_chosen_when_mapping_accounts()
    {
        var product = await AddProductAsync("Emergency Loan");
        await using var scope = _services.CreateAsyncScope();
        var subjects = (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetLedgerSubjectsQuery())).Data!;

        Assert.Equal(product, Assert.Single(subjects.Single(subject => subject.Code == LoanLedgerSubjects.LoanProduct).Items).Id);
        Assert.Contains(subjects, subject => subject.Code == LedgerAccountSubjects.DefaultPaymentChannel);
    }

    [Fact]
    public async Task Disbursement_and_repayment_post_to_the_linked_accounts()
    {
        var product = await AddProductAsync("Emergency Loan");
        await SetUpAsync();
        await SetUpAsync(); // later runs change nothing

        var loan = await AddLoanAsync(product, 6000, LoanStatus.Disbursed);
        var instalment = LoanRepaymentSchedule.Create(_tenantId, loan.Id, 1, DateTimeOffset.UtcNow, 1000, 60, ActorId);
        (instalment.InterestCharged, instalment.ChargedOn) = (160, DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(-1));
        await PostAsync(LoanJournals.Disbursement(loan));
        await PostAsync(LoanJournals.InterestCharge(loan, instalment));
        await PostAsync(LoanJournals.Repayment(loan, LoanRepayment.Create(_tenantId, loan.Id, "RCP-1", 1150, 1000, 100, 50, ActorId)));

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        Assert.Empty(await db.AccountingIntegrationErrors.ToListAsync());
        Assert.Equal(5000m, await NetAsync(db, "1110")); // still owed
        Assert.Equal(-4850m, await NetAsync(db, "1010")); // lent 6000, received 1150
        Assert.Equal(-160m, await NetAsync(db, "4000")); // interest earned
        Assert.Equal(60m, await NetAsync(db, "1200")); // interest charged and not paid
        Assert.Equal(-50m, await NetAsync(db, "4200")); // penalty
        Assert.Single(await db.LedgerAccountMappings.Where(mapping => mapping.SubjectId == product).ToListAsync());
    }

    [Fact]
    public async Task The_balance_check_compares_loans_paid_out_with_the_ledger()
    {
        var product = await AddProductAsync("Emergency Loan");
        await SetUpAsync();
        var loan = await AddLoanAsync(product, 6000, LoanStatus.Disbursed);
        await AddLoanAsync(product, 9000, LoanStatus.Submitted); // not paid out, so nothing is owed

        await SetInterestOwedAsync(loan.Id, 60);

        Assert.Equal((6000m, 0m), await CheckAsync("1110"));
        Assert.Equal((60m, 0m), await CheckAsync("1200"));

        await PostAsync(LoanJournals.Disbursement(loan));

        var instalment = LoanRepaymentSchedule.Create(_tenantId, loan.Id, 1, DateTimeOffset.UtcNow, 1000, 60, ActorId);
        (instalment.InterestCharged, instalment.ChargedOn) = (60, DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(-1));
        await PostAsync(LoanJournals.InterestCharge(loan, instalment));

        Assert.Equal((6000m, 6000m), await CheckAsync("1110"));
        Assert.Equal((60m, 60m), await CheckAsync("1200"));

        async Task SetInterestOwedAsync(Guid loanId, decimal interest)
        {
            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<LoansDBContext>();
            (await db.LoanApplications.SingleAsync(l => l.Id == loanId)).OutstandingInterest = interest;
            await db.SaveChangesAsync();
        }

        async Task<(decimal Records, decimal Ledger)> CheckAsync(string account)
        {
            await using var scope = _services.CreateAsyncScope();
            var check = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new GetBalanceCheckQuery());
            Assert.Equal(["1110", "1200"], check.Data!.Rows.Select(row => row.AccountCode).Order(StringComparer.Ordinal));
            var row = check.Data.Rows.Single(row => row.AccountCode == account);
            return (row.RecordsBalance, row.LedgerBalance);
        }
    }

    [Fact]
    public async Task A_link_chosen_by_finance_is_kept()
    {
        await SetUpAsync();
        var product = await AddProductAsync("Development Loan");

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
            var chosen = await db.Accounts.SingleAsync(account => account.AccountCode == "1130");
            db.Add(new LedgerAccountMapping
            {
                TenantId = _tenantId,
                Subject = LoanLedgerSubjects.LoanProduct,
                SubjectId = product,
                ControlGlAccountId = chosen.Id,
                CreatedBy = ActorId
            });

            await db.SaveChangesAsync();
        }

        await SetUpAsync();

        await using var check = _services.CreateAsyncScope();
        var link = await check.ServiceProvider.GetRequiredService<AccountingDBContext>().LedgerAccountMappings
            .Include(mapping => mapping.ControlAccount)
            .SingleAsync(mapping => mapping.SubjectId == product);

        Assert.Equal("1130", link.ControlAccount!.AccountCode);
    }

    [Fact]
    public async Task A_chosen_payment_account_and_branch_are_used()
    {
        var product = await AddProductAsync("Emergency Loan");
        await SetUpAsync();
        var loan = await AddLoanAsync(product, 6000, LoanStatus.Disbursed);
        loan.DisbursementBranchId = Guid.CreateVersion7();

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        loan.DisbursementPaymentChannelGlAccountId = (await db.Accounts.SingleAsync(account => account.AccountCode == "1020")).Id;
        await PostAsync(LoanJournals.Disbursement(loan));

        Assert.Equal(-6000m, await NetAsync(db, "1020"));
        Assert.Equal(0m, await NetAsync(db, "1010"));
        Assert.All(await db.JournalLines.Where(line => line.TenantId == _tenantId).ToListAsync(), line => Assert.Equal(loan.DisbursementBranchId, line.BranchId));
    }

    [Theory]
    [InlineData("Development Loan", "1100")]
    [InlineData("EMERGENCY", "1110")]
    [InlineData("School Fees", "1120")]
    [InlineData("Asset Finance", "1130")]
    public async Task Each_kind_of_loan_uses_its_own_account(string name, string expected)
    {
        var product = await AddProductAsync(name);
        await SetUpAsync();

        await using var scope = _services.CreateAsyncScope();
        var link = await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().LedgerAccountMappings
            .Include(mapping => mapping.ControlAccount)
            .SingleAsync(mapping => mapping.SubjectId == product);

        Assert.Equal(expected, link.ControlAccount!.AccountCode);
    }

    private static async Task<decimal> NetAsync(AccountingDBContext db, string code)
    {
        var id = (await db.Accounts.SingleAsync(account => account.AccountCode == code)).Id;
        return await db.JournalLines.Where(line => line.AccountId == id).SumAsync(line => line.Debit - line.Credit);
    }

    private async Task<Guid> AddProductAsync(string name)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LoansDBContext>();
        var product = LoanProduct.Create(_tenantId, "L1", name, null, 12, InterestMethod.ReducingBalance, 12, 100000, ActorId);
        db.Add(product);
        await db.SaveChangesAsync();
        return product.Id;
    }

    private async Task<LoanApplication> AddLoanAsync(Guid product, decimal amount, LoanStatus status)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LoansDBContext>();
        var loan = LoanApplication.Create(
            _tenantId, $"LN-{amount}", Guid.CreateVersion7(), product, amount, 12, 12, InterestMethod.ReducingBalance, ActorId);

        loan.Status = status;
        loan.DisbursementDate = status == LoanStatus.Disbursed ? DateTimeOffset.UtcNow : null;
        db.Add(loan);
        await db.SaveChangesAsync();
        return loan;
    }

    private async Task SetUpAsync()
    {
        var job = new WorkspaceSetupJob(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<Hangfire.IBackgroundJobClient>(),
            Microsoft.Extensions.Options.Options.Create(new OrgSettings()));

        await job.RunAsync(_tenantId, CancellationToken.None);
    }

    private async Task PostAsync(JournalPostingRequestedIntegrationEvent journal)
    {
        await using var scope = _services.CreateAsyncScope();
        var context = Substitute.For<ConsumeContext<JournalPostingRequestedIntegrationEvent>>();
        context.Message.Returns(journal);
        context.MessageId.Returns(Guid.CreateVersion7());
        await scope.ServiceProvider.GetRequiredService<JournalPostingRequestedConsumer>().Consume(context);
    }

    private ServiceProvider BuildServices()
    {
        var tenant = Substitute.For<ICurrentTenantProvider>();
        tenant.TenantId.Returns(_tenantId);
        var actor = Substitute.For<ICurrentActorProvider>();
        actor.ActorId.Returns(ActorId);

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(tenant);
        services.AddSingleton(actor);
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped(_ => new LoansDBContext(Options<LoansDBContext>("_loans"), tenant, actor));
        services.AddScoped(_ => new AccountingDBContext(Options<AccountingDBContext>("_accounting"), tenant, actor));
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<LoanProductLedgerSetup>());
        services.AddScoped<ILedgerService, LedgerService>();
        LS.Tests.Integration.TestFixtures.AnyBranchIsActive.Register(services);
        services.AddScoped<ILedgerAccountLinks, LedgerAccountLinks>();
        services.AddScoped<ISubledgerBalances, LoanSubledgerBalances>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<LedgerSubjectCatalog>();
        services.AddSingleton<ILedgerSubjects, LoanLedgerSubjects>();
        services.AddScoped<ILedgerSubjectItems, LoanLedgerSubjectItems>();
        services.AddSingleton<IStartingAccounts, BankingStartingAccounts>();
        services.AddSingleton<IStartingAccounts, LoanStartingAccounts>();
        services.AddScoped<IWorkspaceSetup, ChartOfAccountsSetup>();
        services.AddScoped<IWorkspaceSetup, LoanProductLedgerSetup>();
        services.AddScoped<JournalPostingRequestedConsumer>();

        var implementations = typeof(LoansDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(ILoansUnitOfWork), typeof(IAccountingUnitOfWork) }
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
}
