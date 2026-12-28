using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.Shared.Migrations.Generators;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>What the upgrade to journal reversals does with the journals and role templates a deployment already has.</summary>
public sealed class JournalReversalMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private static readonly Guid Accountant = new("01a27c39-ee19-7c99-81ba-c7aed5503da0");

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"journal_reversal_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Existing_system_postings_learn_which_area_sent_them()
    {
        await using var db = Accounting();
        await MigrateToBeforeAsync(db, "_AddJournalReversal");
        var id = Guid.CreateVersion7();
        (string Reference, string Description, string? Reviewer, string? Module)[] journals =
        [
            ($"SAV-WDL-{id:N}", "Savings withdrawal: Ordinary", null, "banking"),
            ($"DEP-MAT-{id:N}", "Interest on matured deposits", null, "banking"),
            ($"FOSA-{id:N}", "Cash deposit at the counter", null, "banking"),
            ($"RES-{id:N}", "Statutory reserve for 2025", null, "banking"),
            ($"LN-20260101120000-{id:N}", $"Loan Disbursement for Application {id}", null, "loans"),
            ("RCP-77", $"Loan Repayment for Application {id}", null, "loans"),
            ("SAV-2026", "Savings audit adjustment", null, null),
            ($"SAV-DEP-{Guid.CreateVersion7():N}", "Entered by staff and approved", "reviewer", null)
        ];

        foreach (var (reference, description, reviewer, _) in journals)
        {
            await InsertAsync(db, reference, description, "Posted", reviewer);
        }

        await db.Database.MigrateAsync();

        var modules = await db.Journals.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(j => j.ReferenceNumber, j => (j.SourceModule, j.Kind));
        Assert.All(journals, journal => Assert.Equal(journal.Module, modules[journal.Reference].SourceModule));
        Assert.Equal(JournalKind.Opening, modules["OB-001"].Kind);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task The_upgrade_stops_when_a_journal_has_the_status_that_was_removed()
    {
        await using var db = Accounting();
        await MigrateToBeforeAsync(db, "_AddJournalReversal");
        await InsertAsync(db, "JV-OLD", "Set by hand", "Reversed", null);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());

        Assert.Contains("status Reversed", refused.MessageText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_accountant_template_gains_reversing_unless_it_already_approves(bool approves)
    {
        await using var db = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

        // Only this migration is checked. Later ones change the same template.
        var target = await MigrateToBeforeAsync(db, "_AddJournalReversalToModuleCatalogue");

        // An operator changed the template before the upgrade.
        string[] chosen = ["transactions.view", approves ? "transactions.approve" : "transactions.create"];
        await db.ModuleCatalogue.Where(entry => entry.Id == Accountant)
            .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.PermissionKeys, chosen).SetProperty(entry => entry.Version, 4));

        await db.GetService<IMigrator>().MigrateAsync(target);

        var template = await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == Accountant);
        Assert.Equal(approves ? chosen : [.. chosen, "transactions.reverse"], template.PermissionKeys);
        Assert.Equal(approves ? 4 : 5, template.Version);
    }

    private AccountingPostgreSqlDBContext Accounting() =>
        new(
            new DbContextOptionsBuilder<AccountingPostgreSqlDBContext>()
                .UseNpgsql(_connection)
                .ReplaceService<IMigrationsSqlGenerator, IdempotentNpgsqlMigrationsSqlGenerator>()
                .Options,
            new Tenant(),
            new Actor());

    /// <returns>The name of <paramref name="migration"/>.</returns>
    private static async Task<string> MigrateToBeforeAsync(DbContext db, string migration)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.FindIndex(name => name.EndsWith(migration, StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(migrations[index - 1]);
        return migrations[index];
    }

    private static Task<int> InsertAsync(DbContext db, string reference, string description, string status, string? reviewer) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO accounting."Journals" ("Id", "TenantId", "ReferenceNumber", "Description", "Status", "TransactionDate", "ReviewedBy", "CreatedAt", "CreatedBy", "RowVersion")
            VALUES ({Guid.CreateVersion7()}, {Tenant.Id}, {reference}, {description}, {status}, now(), {reviewer}, now(), 'System', ''::bytea)
            """);

    private sealed class Tenant : ICurrentTenantProvider
    {
        public static readonly Guid Id = Guid.CreateVersion7();
        public Guid TenantId => Id;
    }

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => "tester";
    }
}
