using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.HR.Departments.Entities;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Features.Membership.Enums;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.HR.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.Membership.DataContext;
using LS.Persistence.Features.Shared.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>
/// Two people load the same record and both save it: the second save must be refused, not silently overwrite the first.
/// Runs on the migrated schema, because PostgreSQL does not fill a <c>bytea</c> row version by itself.
/// </summary>
public sealed class RowVersionConcurrencyTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Editor = "01a26f65-0000-7000-8000-00000000c001";

    private readonly Tenant _tenant = new();
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"row_version_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public Task Control_plane_refuses_the_second_of_two_competing_saves()
    {
        return AssertSecondSaveIsRefusedAsync(
            () => new ControlPlanePostgreSqlDBContext(Options<ControlPlanePostgreSqlDBContext>(), new Actor()),
            new ModuleDefinition { Key = "test-loans", Name = "Original", CreatedBy = Editor },
            module => module.Key == "test-loans",
            (module, name) => module.Name = name,
            module => module.Name);
    }

    [Fact]
    public Task Accounting_refuses_the_second_of_two_competing_saves()
    {
        return AssertSecondSaveIsRefusedAsync(
            () => new AccountingPostgreSqlDBContext(Options<AccountingPostgreSqlDBContext>(), _tenant, new Actor()),
            Account.Create(_tenant.TenantId, "T-1000", "Original", AccountType.Asset, null, Editor),
            account => account.AccountCode == "T-1000",
            (account, name) => account.AccountName = name,
            account => account.AccountName);
    }

    [Fact]
    public Task Hr_refuses_the_second_of_two_competing_saves()
    {
        return AssertSecondSaveIsRefusedAsync(
            NewHr,
            Department.Create("T-OPS", "Original", "Test department", Editor),
            department => department.Code == "T-OPS",
            (department, name) => department.Update("T-OPS", name, "Test department", true, Editor),
            department => department.Name);
    }

    [Fact]
    public Task Iam_refuses_the_second_of_two_competing_saves()
    {
        // Saved without UserManager, so Identity's own concurrency stamp does not change and cannot detect the conflict.
        return AssertSecondSaveIsRefusedAsync(
            () => new IamPostgreSqlDBContext(Options<IamPostgreSqlDBContext>(), _tenant, new Actor()),
            NewUser(),
            user => user.UserName == "row.version",
            (user, name) => user.FirstName = name,
            user => user.FirstName);
    }

    [Fact]
    public Task Membership_refuses_the_second_of_two_competing_saves()
    {
        return AssertSecondSaveIsRefusedAsync(
            () => new MembershipPostgreSqlDBContext(Options<MembershipPostgreSqlDBContext>(), _tenant, new Actor()),
            Member.Create(_tenant.TenantId, "T-0001", "Original", "Member", "member@example.test", "0700000001", "T-ID-0001",
                new DateOnly(1990, 1, 1), MembershipType.Individual, Editor),
            member => member.MemberNumber == "T-0001",
            (member, name) => member.FirstName = name,
            member => member.FirstName);
    }

    [Fact]
    public Task Shared_refuses_the_second_of_two_competing_saves()
    {
        return AssertSecondSaveIsRefusedAsync(
            () => new SharedPostgreSqlDBContext(Options<SharedPostgreSqlDBContext>(), _tenant, new Actor()),
            Branch.Create(_tenant.TenantId, "T-NRB", "Original", isHeadOffice: false, Editor),
            branch => branch.Code == "T-NRB",
            (branch, name) => branch.Rename("T-NRB", name, Editor),
            branch => branch.Name);
    }

    [Fact]
    public async Task A_record_can_be_saved_repeatedly_by_one_person_and_then_removed()
    {
        await using var db = NewHr();
        await db.Database.MigrateAsync();
        var department = Department.Create("T-OPS", "Original", "Test department", Editor);
        db.Departments.Add(department);
        await db.SaveChangesAsync();
        var created = department.RowVersion;

        department.Update("T-OPS", "Second", "Test department", true, Editor);
        await db.SaveChangesAsync();
        var updated = department.RowVersion;

        department.Update("T-OPS", "Third", "Test department", true, Editor);
        await db.SaveChangesAsync();
        db.Departments.Remove(department);
        await db.SaveChangesAsync();

        Assert.NotEmpty(created);
        Assert.NotEqual(created, updated);
        Assert.True((await db.Departments.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == department.Id)).IsDeleted);
    }

    private static async Task AssertSecondSaveIsRefusedAsync<TContext, TEntity>(
        Func<TContext> open,
        TEntity original,
        System.Linq.Expressions.Expression<Func<TEntity, bool>> isRecord,
        Action<TEntity, string> edit,
        Func<TEntity, string> read)
        where TContext : DbContext
        where TEntity : class
    {
        await using (var setup = open())
        {
            await setup.Database.MigrateAsync();
            setup.Add(original);
            await setup.SaveChangesAsync();
        }

        await using var first = open();
        await using var second = open();
        edit(await first.Set<TEntity>().SingleAsync(isRecord), "First");
        edit(await second.Set<TEntity>().SingleAsync(isRecord), "Second");

        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        await using var verify = open();
        Assert.Equal("First", read(await verify.Set<TEntity>().SingleAsync(isRecord)));
    }

    private HrPostgreSqlDBContext NewHr()
    {
        return new HrPostgreSqlDBContext(Options<HrPostgreSqlDBContext>(), _tenant, new Actor());
    }

    private AppUser NewUser()
    {
        return new AppUser
        {
            TenantId = _tenant.TenantId,
            UserName = "row.version",
            NormalizedUserName = "ROW.VERSION",
            FirstName = "Original",
            LastName = "User",
            CreatedBy = Editor
        };
    }

    private DbContextOptions<TContext> Options<TContext>()
        where TContext : DbContext
    {
        return new DbContextOptionsBuilder<TContext>().UseNpgsql(_connection).Options;
    }

    private sealed class Tenant : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = Guid.CreateVersion7();
    }

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => Editor;
    }
}
