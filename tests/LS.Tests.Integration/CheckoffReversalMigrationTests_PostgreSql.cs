using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.CheckOff.DataContext;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>What the upgrade to checkoff reversals does with the batches, administrators and role templates a deployment already has.</summary>
public sealed class CheckoffReversalMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Request = "checkoff.reverse";
    private const string Approve = "checkoff.reverse.approve";
    private static readonly Guid Accountant = new("01a27c39-ee19-7c99-81ba-c7aed5503da0");
    private static readonly Guid FinanceManager = new("01a27c39-ee19-7e53-b958-e9e20829a57c");

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"checkoff_reversals_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Whoever_posted_a_batch_before_is_kept_and_a_rollback_stops_once_something_was_reversed()
    {
        await using var db = new CheckOffPostgreSqlDBContext(
            new DbContextOptionsBuilder<CheckOffPostgreSqlDBContext>().UseNpgsql(_connection).Options);

        var (before, target) = await MigrateToBeforeAsync(db, "_AddCheckoffReversals");
        var (tenant, employer, posted, staged) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        FormattableString batchesBefore = $"""
            INSERT INTO checkoff."Employers" ("Id", "TenantId", "Name", "ContactPerson", "Email", "PhoneNumber", "IsActive", "CreatedAt", "CreatedBy", "RowVersion")
            VALUES ({employer}, {tenant}, 'Demo County Schools', '', '', '', true, now(), 'clerk', decode('00', 'hex'));
            INSERT INTO checkoff."CheckoffBatches" ("Id", "TenantId", "EmployerId", "BatchReference", "ProcessingPeriod", "ReceivedDate", "TotalAmountReceived", "Status", "PostedBy", "CreatedAt", "CreatedBy", "RowVersion")
            VALUES ({posted}, {tenant}, {employer}, 'JAN', now(), now(), 10, 'Posted', 'manager', now(), 'clerk', decode('00', 'hex')),
                   ({staged}, {tenant}, {employer}, 'FEB', now(), now(), 10, 'Staged', NULL, now(), 'clerk', decode('00', 'hex'));
            """;

        await db.Database.ExecuteSqlAsync(batchesBefore);

        await db.GetService<IMigrator>().MigrateAsync(target);

        var batches = await db.Set<CheckoffBatch>().IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(batch => batch.Id, batch => batch.Posters);
        Assert.Equal(["manager"], batches[posted]);
        Assert.Empty(batches[staged]);
        Assert.False(db.Database.HasPendingModelChanges());

        FormattableString reversedPayment = $"""
            INSERT INTO checkoff."EmployerPayments" ("Id", "TenantId", "EmployerId", "Amount", "PaidOn", "Reference", "ReversedAt", "CreatedAt", "CreatedBy", "RowVersion")
            VALUES ({Guid.CreateVersion7()}, {tenant}, {employer}, 10, DATE '2026-01-31', 'TRF-1', now(), now(), 'clerk', decode('00', 'hex'));
            """;

        await db.Database.ExecuteSqlAsync(reversedPayment);

        await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync(before));
        await db.Database.ExecuteSqlAsync($"""UPDATE checkoff."EmployerPayments" SET "ReversedAt" = NULL""");
        await db.GetService<IMigrator>().MigrateAsync(before);
    }

    [Fact]
    public async Task Administrators_get_both_permissions_and_other_roles_do_not()
    {
        await using var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        var (before, target) = await MigrateToBeforeAsync(db, "_AddCheckoffReversalPages");
        var workspace = Guid.CreateVersion7();
        var administrator = Role("Owner", "iam-administrator");
        var accountant = Role("Accountant", "accountant");
        db.AddRange(administrator, accountant);
        await db.SaveChangesAsync();

        await db.GetService<IMigrator>().MigrateAsync(target);

        Assert.Equal([Request, Approve], await PermissionsAsync(administrator));
        Assert.Empty(await PermissionsAsync(accountant));
        Assert.False(db.Database.HasPendingModelChanges());

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Empty(await PermissionsAsync(administrator));

        AppRole Role(string name, string template) => new()
        {
            Id = Guid.CreateVersion7().ToString(),
            Name = name,
            NormalizedName = new UpperInvariantLookupNormalizer().NormalizeName(name),
            TemplateKey = template,
            TenantId = workspace
        };

        async Task<string[]> PermissionsAsync(AppRole role) =>
            [.. (await db.RoleClaims.AsNoTracking().Where(claim => claim.RoleId == role.Id).Select(claim => claim.ClaimValue!).ToListAsync()).Order(StringComparer.Ordinal)];
    }

    [Theory]
    [InlineData("accountant", true, "transactions.view", "transactions.reverse")]
    [InlineData("accountant", false, "transactions.view")]
    [InlineData("accountant", false, "transactions.reverse", Approve)]
    [InlineData("finance", true, "transactions.approve")]
    [InlineData("finance", false, "transactions.view")]
    [InlineData("finance", false, "transactions.approve", Request)]
    public async Task A_template_gains_its_permission_unless_an_operator_gave_it_other_work(string template, bool gains, params string[] chosen)
    {
        var id = template == "accountant" ? Accountant : FinanceManager;
        await using var db = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

        var (before, target) = await MigrateToBeforeAsync(db, "_AddCheckoffReversalsToModuleCatalogue");
        string[] optional = ["dividends.view"];
        await db.ModuleCatalogue.Where(entry => entry.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.PermissionKeys, chosen)
                .SetProperty(entry => entry.OptionalPermissionKeys, optional)
                .SetProperty(entry => entry.Version, 7));

        await db.GetService<IMigrator>().MigrateAsync(target);

        var migrated = await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == id);
        Assert.Equal(chosen, migrated.PermissionKeys);
        Assert.Equal(gains ? [.. optional, id == Accountant ? Request : Approve] : optional, migrated.OptionalPermissionKeys);
        Assert.Equal(gains ? 8 : 7, migrated.Version);
        Assert.False(db.Database.HasPendingModelChanges());

        if (gains)
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            var restored = await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == id);
            Assert.Equal(chosen, restored.PermissionKeys);
            Assert.Equal(optional, restored.OptionalPermissionKeys);
        }
    }

    private static async Task<(string Before, string Target)> MigrateToBeforeAsync(DbContext db, string migration)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.FindIndex(name => name.EndsWith(migration, StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(migrations[index - 1]);
        return (migrations[index - 1], migrations[index]);
    }
}
