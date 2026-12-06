using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.HR.Payroll.Queries;
using LS.Application.Features.Loans.LoanApplications.Queries;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Membership.Queries;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Departments.Entities;
using LS.Domain.Features.HR.Employees.Entities;
using LS.Domain.Features.HR.Payroll.Entities;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Contracts.Repositories;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Membership.Contracts.Repositories;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Features.Membership.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Accounting;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.HR;
using LS.Persistence.Features.HR.DataContext;
using LS.Persistence.Features.Loans.DataContext;
using LS.Persistence.Features.Membership.DataContext;
using LS.SharedKernel.Extensions;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>Proves the module dashboards report recorded data, by month in East Africa Time, on PostgreSQL.</summary>
public sealed class DashboardStatsTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string ActorId = "00000000-0000-0000-0000-000000000001";

    /// <summary>Already 1 December in Nairobi, still 30 November in UTC.</summary>
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 22, 0, 0, TimeSpan.Zero);
    private readonly string _database = "dashboards_" + Guid.CreateVersion7().ToString("N");
    private readonly Tenant _tenant = new(Guid.CreateVersion7());
    private readonly Actor _actor = new();
    private readonly Clock _clock = new();

    private sealed record Tenant(Guid TenantId) : ICurrentTenantProvider;

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => DashboardStatsTests_PostgreSql.ActorId;
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private DbContextOptions<TContext> Options<TContext>() where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _database }.ConnectionString)
            .Options;

    private ServiceProvider Services()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<ICurrentTenantProvider>(_tenant);
        services.AddSingleton<ICurrentActorProvider>(_actor);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(Substitute.For<IPublisher>());
        services.AddScoped(_ => new MembershipDBContext(Options<MembershipDBContext>(), _tenant, _actor));
        services.AddScoped(_ => new LoansDBContext(Options<LoansDBContext>(), _tenant, _actor));
        services.AddScoped(_ => new HrDBContext(Options<HrDBContext>(), _tenant, _actor));
        services.AddScoped(_ => new AccountingDBContext(Options<AccountingDBContext>(), _tenant, _actor));
        var implementations = typeof(LoansDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(IHrUnitOfWork), typeof(IAccountingUnitOfWork) }
            .SelectMany(unit => unit.GetProperties())
            .Select(property => property.PropertyType)
            .Append(typeof(IMemberRepository))
            .Append(typeof(ILoanApplicationRepository))
            .Append(typeof(ILoanProductRepository)))
        {
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        services.AddScoped<IHrUnitOfWork, HrUnitOfWork>();
        services.AddScoped<IAccountingUnitOfWork, AccountingUnitOfWork>();

        return services.BuildServiceProvider();
    }

    private static async Task SeedAsync(DbContext db, params object[] entities)
    {
        await db.Database.EnsureCreatedAsync();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Membership_counts_approved_joiners_in_the_local_month()
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        await SeedAsync(
            scope.ServiceProvider.GetRequiredService<MembershipDBContext>(),
            Member(1, MemberStatus.Active, _now.AddMinutes(-30)),
            Member(2, MemberStatus.Active, _now.AddHours(-2)),
            Member(3, MemberStatus.PendingApproval, _now.AddMinutes(-30)));

        var result = await ActivatorUtilities.CreateInstance<GetMembershipDashboardStatsQueryHandler>(scope.ServiceProvider)
            .Handle(new GetMembershipDashboardStatsQuery(), default);

        var stats = result.Data!;
        Assert.Equal((3, 2, 1, 1), (stats.TotalMembers, stats.ActiveMembers, stats.PendingApprovals, stats.NewMembersThisMonth));
        Assert.Equal(6, stats.NewMembersByMonth.Count);
        Assert.Equal(("Nov 26", 1m), (stats.NewMembersByMonth[^2].Label, stats.NewMembersByMonth[^2].Value));
        Assert.Equal(["PendingApproval", "Active"], stats.MembersByStatus.Select(point => point.Label));
    }

    [Fact]
    public async Task Loans_count_disbursed_loans_as_active_and_total_what_was_paid_out()
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var product = Guid.CreateVersion7();
        var db = scope.ServiceProvider.GetRequiredService<LoansDBContext>();
        await db.Database.EnsureCreatedAsync();

        // The product's own rules are not under test, so its foreign key is left unchecked.
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SET session_replication_role = replica");
        await SeedAsync(
            db,
            Loan(product, 1, LoanStatus.Disbursed, 1000, _now),
            Loan(product, 2, LoanStatus.Closed, 500, _now.AddYears(-2)),
            Loan(product, 3, LoanStatus.Active, 700, null),
            Loan(product, 4, LoanStatus.Submitted, 900, null));

        var result = await ActivatorUtilities.CreateInstance<GetLoanDashboardStatsQueryHandler>(scope.ServiceProvider)
            .Handle(new GetLoanDashboardStatsQuery(), default);

        var stats = result.Data!;
        Assert.Equal((2, 1, 0, 1500m), (stats.TotalActiveLoans, stats.PendingApplications, stats.LoansInArrears, stats.TotalDisbursedAmount));
        Assert.Equal(("Dec 26", 1000m), (stats.DisbursedByMonth[^1].Label, stats.DisbursedByMonth[^1].Value));
        Assert.Equal(1000m, stats.DisbursedByMonth.Sum(point => point.Value));
        Assert.Equal(4, stats.LoansByStatus.Sum(point => point.Value));
    }

    [Fact]
    public async Task Loan_applications_show_member_and_product_names()
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var product = new LoanProduct { Id = Guid.CreateVersion7(), TenantId = _tenant.TenantId, ProductCode = "DEV", ProductName = "Development", CreatedBy = ActorId };
        var known = Loan(product.Id, 1, LoanStatus.Submitted, 1000, null);
        var unknown = Loan(product.Id, 2, LoanStatus.Submitted, 1000, null);
        await SeedAsync(scope.ServiceProvider.GetRequiredService<LoansDBContext>(), product, known, unknown);
        var unitOfWork = Substitute.For<ILoansUnitOfWork>();
        unitOfWork.LoanApplicationRepository.Returns(scope.ServiceProvider.GetRequiredService<ILoanApplicationRepository>());
        unitOfWork.LoanProductRepository.Returns(scope.ServiceProvider.GetRequiredService<ILoanProductRepository>());
        var members = Substitute.For<IMemberDirectory>();
        members.GetDisplayNamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [known.MemberId] = "Ann Member" });

        var result = await new GetLoanApplicationsQueryHandler(unitOfWork, members).Handle(new GetLoanApplicationsQuery(), default);

        var names = result.Data!.ToDictionary(a => a.Id, a => (a.MemberName, a.ProductName));
        Assert.Equal(("Ann Member", "Development"), names[known.Id]);
        Assert.Equal(("Member unavailable", "Development"), names[unknown.Id]);
        Assert.Equal("KES 1,000.00", result.Data![0].PrincipalAmount.ToKes());
    }

    [Fact]
    public async Task Hr_reports_staff_and_payroll_and_works_before_any_payroll_exists()
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDBContext>();
        await db.Database.EnsureCreatedAsync();
        var handler = ActivatorUtilities.CreateInstance<GetHrDashboardStatsQueryHandler>(scope.ServiceProvider);

        Assert.Equal("None open", (await handler.Handle(new GetHrDashboardStatsQuery(), default)).Data!.NextPayrollPeriod);

        var department = Department.Create("TEL", "Tellers", "Tellers", ActorId);
        var employee = Employee.Create("E1", "e1@example.test", "Ann", "Teller", "1", "+254", "700000001", "+254700000001", department.Id, null, ActorId);
        var paid = PayrollPeriod.Create(2026, 12, ActorId);
        paid.RecordPayrollRun(ActorId);
        var next = PayrollPeriod.Create(2027, 1, ActorId);
        await SeedAsync(db, department, employee, paid, next, Payslip.Create(paid.Id, employee.Id, 900, 100, 1000, 0, 0, 0, 0, 0, 1000, ActorId));

        var stats = (await handler.Handle(new GetHrDashboardStatsQuery(), default)).Data!;
        Assert.Equal((1, "Jan 2027", 2, 1000m), (stats.TotalEmployees, stats.NextPayrollPeriod, stats.OpenPayrollPeriods, stats.TotalPayrollExpenseThisMonth));
        Assert.Equal(("Tellers", 1m), (stats.EmployeesByDepartment.Single().Label, stats.EmployeesByDepartment.Single().Value));
    }

    [Fact]
    public async Task Accounting_reports_ledger_balances()
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var cash = Account("9001", AccountType.Asset);
        var deposits = Account("9002", AccountType.Liability);
        var interest = Account("9003", AccountType.Revenue);
        var rent = Account("9004", AccountType.Expense);
        var posted = Journal.Create(_tenant.TenantId, "J1", "Posted", _now, ActorId);
        posted.Id = Guid.CreateVersion7();
        posted.Status = JournalStatus.Posted;
        await SeedAsync(
            scope.ServiceProvider.GetRequiredService<AccountingDBContext>(),
            cash,
            deposits,
            interest,
            rent,
            posted,
            Line(posted, cash, 1300, 0),
            Line(posted, deposits, 0, 1000),
            Line(posted, interest, 0, 500),
            Line(posted, rent, 200, 0),
            Journal.Create(_tenant.TenantId, "J2", "Draft", _now, ActorId));

        var result = await ActivatorUtilities.CreateInstance<GetAccountingDashboardStatsQueryHandler>(scope.ServiceProvider)
            .Handle(new GetAccountingDashboardStatsQuery(), default);

        var stats = result.Data!;
        Assert.Equal((1300m, 1000m, 300m, 1), (stats.TotalAssets, stats.TotalLiabilities, stats.NetIncomeYtd, stats.PendingTransactions));
        Assert.Equal(("Dec 26", 500m), (stats.IncomeByMonth[^1].Label, stats.IncomeByMonth[^1].Value));
        Assert.Equal(200m, stats.ExpensesByMonth[^1].Value);
        Assert.Equal(6, stats.IncomeByMonth.Count);
    }

    private Member Member(int number, MemberStatus status, DateTimeOffset joinedAt)
    {
        var member = LS.Domain.Features.Membership.Entities.Member.Create(
            _tenant.TenantId, $"M{number}", "Ann", "Member", $"m{number}@example.test", $"+25470000000{number}", $"ID{number}", new DateOnly(1990, 1, 1), default, ActorId);

        member.Id = Guid.CreateVersion7();
        member.Status = status;
        member.JoinedAt = joinedAt;

        return member;
    }

    private LoanApplication Loan(Guid product, int number, LoanStatus status, decimal principal, DateTimeOffset? disbursedAt)
    {
        var loan = LoanApplication.Create(
            _tenant.TenantId, $"L{number}", Guid.CreateVersion7(), product, principal, 12, 1, default, ActorId);

        loan.Id = Guid.CreateVersion7();
        loan.Status = status;
        loan.DisbursementDate = disbursedAt;

        return loan;
    }

    private Account Account(string code, AccountType type)
    {
        var account = LS.Domain.Features.Accounting.Entities.Account.Create(_tenant.TenantId, code, code, type, null, ActorId);
        account.Id = Guid.CreateVersion7();

        return account;
    }

    private JournalLine Line(Journal journal, Account account, decimal debit, decimal credit) =>
        JournalLine.Create(_tenant.TenantId, journal.Id, account.Id, null, debit, credit, ActorId);
}
