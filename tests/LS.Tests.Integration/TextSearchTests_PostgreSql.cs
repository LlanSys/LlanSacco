using LS.Application.Features.HR.Departments.QueryHandlers;
using LS.Application.Features.HR.Employees.QueryHandlers;
using LS.Application.Features.Membership.Queries;
using LS.Application.Features.Shared.Payments.QueryHandlers;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Departments.Contracts.Repositories;
using LS.Domain.Features.HR.Departments.Entities;
using LS.Domain.Features.HR.Employees.Contracts.Repositories;
using LS.Domain.Features.HR.Employees.Entities;
using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Features.Membership.Contracts.Repositories;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Features.Membership.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.Payments.Contracts.Repositories;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Features.Shared.Payments.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.Persistence.Features.HR.DataContext;
using LS.Persistence.Features.Membership.DataContext;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Features.HR.Departments.Dtos;
using LS.SharedKernel.Features.HR.Employees.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>
/// Searches over text people typed ignore case and match typed wildcards literally. PostgreSQL compares text
/// case-sensitively, so these run the real handlers against it.
/// </summary>
public sealed class TextSearchTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private readonly FixedTenant _tenant = new(Guid.CreateVersion7());
    private readonly FixedActor _actor = new();

    [Theory]
    [InlineData("WANJIKU", new[] { "TST-001" })]
    [InlineData("kamau@SACCO", new[] { "TST-001" })]
    [InlineData("tst-00", new[] { "TST-001", "TST-002" })]
    [InlineData(" otieno ", new[] { "TST-002" })]
    [InlineData("%", new string[0])]
    [InlineData("TST_001", new string[0])]
    public async Task Employee_search_ignores_case(string search, string[] expected)
    {
        await using var db = new HrDBContext(Options<HrDBContext>("employees"), _tenant, _actor);
        await db.Database.EnsureCreatedAsync();
        var department = Department.Create("TST-FIELD", "Field team", "", "test");
        db.AddRange(department,
            Employee.Create("TST-001", "wanjiku.kamau@sacco.example", "Wanjiku", "Kamau", "10000001", "+254", "700000001", "+254700000001", department.Id, null, "test"),
            Employee.Create("TST-002", "brian.otieno@sacco.example", "Brian", "Otieno", "10000002", "+254", "700000002", "+254700000002", department.Id, null, "test"));
        await db.SaveChangesAsync();
        var unit = Substitute.For<IHrUnitOfWork>();
        unit.EmployeeRepository.Returns(Repository<IEmployeeRepository>(db));
        unit.DepartmentRepository.Returns(Repository<IDepartmentRepository>(db));

        var result = await new SearchEmployeesQueryHandler(unit, NullLogger<SearchEmployeesQueryHandler>.Instance)
            .Handle(new SearchEmployeesQuery(new EmployeeSearchRequest(search), "test"), CancellationToken.None);

        Assert.Equal(expected, result.Data!.Items.Select(employee => employee.Number).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("credit", new[] { "CRED" })]
    [InlineData("cred", new[] { "CRED" })]
    [InlineData("100% ONLINE", new[] { "DIGI" })]
    [InlineData("100_", new string[0])]
    public async Task Department_search_ignores_case(string search, string[] expected)
    {
        await using var db = new HrDBContext(Options<HrDBContext>("departments"), _tenant, _actor);
        await db.Database.EnsureCreatedAsync();
        db.AddRange(Department.Create("CRED", "Credit", "Loans desk", "test"), Department.Create("DIGI", "Digital", "100% online", "test"));
        await db.SaveChangesAsync();
        var unit = Substitute.For<IHrUnitOfWork>();
        unit.DepartmentRepository.Returns(Repository<IDepartmentRepository>(db));

        var result = await new SearchDepartmentsQueryHandler(unit, NullLogger<SearchDepartmentsQueryHandler>.Instance)
            .Handle(new SearchDepartmentsQuery(new DepartmentSearchRequest(search), "test"), CancellationToken.None);

        Assert.Equal(expected, result.Data!.Items.Select(department => department.Code));
    }

    [Theory]
    [InlineData("achieng")]
    [InlineData("m-0001")]
    public async Task Guarantor_search_ignores_case_and_offers_only_verified_active_members(string search)
    {
        await using var db = new MembershipDBContext(Options<MembershipDBContext>("members"), _tenant, _actor);
        await db.Database.EnsureCreatedAsync();
        var active = NewMember("M-0001", "Achieng");
        active.Status = MemberStatus.Active;
        active.KycStatus = KycStatus.Verified;
        db.AddRange(active, NewMember("M-00019", "Achieng"));
        await db.SaveChangesAsync();
        var unit = Substitute.For<IMembershipUnitOfWork>();
        unit.MemberRepository.Returns(Repository<IMemberRepository>(db));

        var result = await new GetGuarantorMemberOptionsQueryHandler(unit).Handle(new GetGuarantorMemberOptionsQuery(search), CancellationToken.None);

        Assert.Equal(active.Id, Assert.Single(result.Data!).Id);
    }

    [Theory]
    [InlineData("loan-demo", 1)]
    [InlineData("qwe123", 1)]
    [InlineData("missing", 0)]
    [InlineData(null, 2)]
    public async Task Payment_history_search_ignores_case_and_skips_empty_provider_references(string? search, int expected)
    {
        await using var db = new SharedDBContext(Options<SharedDBContext>("payments"), _tenant, _actor);
        await db.Database.EnsureCreatedAsync();
        var confirmed = new PaymentRecord(Guid.CreateVersion7(), new Money(100, "KES"), "Demo", "LOAN-DEMO-1", "Mpesa") { CreatedBy = "test" };
        confirmed.UpdateStatus(PaymentStatus.Success, "QWE123");
        db.AddRange(confirmed, new PaymentRecord(Guid.CreateVersion7(), new Money(200, "KES"), "Demo", "SHARES-2", "Mpesa") { CreatedBy = "test" });
        await db.SaveChangesAsync();
        var unit = Substitute.For<ISharedUnitOfWork>();
        unit.PaymentRecordRepository.Returns(Repository<IPaymentRecordRepository>(db));

        var result = await new GetPaymentHistoryHandler(unit).Handle(new GetPaymentHistoryQuery(SearchTerm: search), CancellationToken.None);

        Assert.Equal(expected, result.Data!.Items.Count);
        Assert.Equal(expected, result.Data.TotalRecords);
    }

    // The repositories are internal to the persistence assembly, so find the real one behind the contract.
    private static TContract Repository<TContract>(DbContext db)
    {
        var implementation = typeof(HrDBContext).Assembly.GetTypes().Single(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(TContract)));

        return (TContract)Activator.CreateInstance(implementation, db)!;
    }

    private Member NewMember(string number, string lastName) => Member.Create(
        _tenant.TenantId, number, "Demo", lastName, $"{number}@sacco.example", "+254700000009", number, new DateOnly(1990, 1, 1), default, "test");

    private DbContextOptions<TContext> Options<TContext>(string name) where TContext : DbContext
        => new DbContextOptionsBuilder<TContext>().UseNpgsql(new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
        {
            Database = $"search_{name}_{_tenant.TenantId:N}"
        }.ConnectionString).Options;

    private sealed record FixedTenant(Guid TenantId) : ICurrentTenantProvider;

    private sealed class FixedActor : ICurrentActorProvider
    {
        public string ActorId => "00000000-0000-0000-0000-000000000001";
    }
}
