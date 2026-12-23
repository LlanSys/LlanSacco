using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.Shared.Migrations.Generators;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>What the upgrade to approval limits does with the journals, administrators and role templates a deployment already has.</summary>
public sealed class JournalApprovalPolicyMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Reviewer = "01a2a200-0000-7000-8000-00000000e001";
    private static readonly Guid FinanceManager = new("01a27c39-ee19-7e53-b958-e9e20829a57c");
    private static readonly string[] Added = ["journal-approval-policy.manage", "transactions.approve.senior"];

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"journal_approval_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Existing_journals_keep_todays_rule_and_their_past_approval()
    {
        await using var db = new AccountingPostgreSqlDBContext(
            new DbContextOptionsBuilder<AccountingPostgreSqlDBContext>()
                .UseNpgsql(_connection)
                .ReplaceService<IMigrationsSqlGenerator, IdempotentNpgsqlMigrationsSqlGenerator>()
                .Options,
            new Tenant(),
            new Actor());

        var before = await MigrateToBeforeAsync(db, "_AddJournalApprovalPolicy");
        await InsertAsync(db, "WAITING", "PendingApproval", null);
        await InsertAsync(db, "APPROVED", "Posted", Reviewer);
        await InsertAsync(db, "REFUSED", "Rejected", Reviewer);
        await InsertAsync(db, "SYSTEM", "Posted", null);

        await db.Database.MigrateAsync();

        var journals = await db.Journals.IgnoreQueryFilters().AsNoTracking().Include(j => j.Approvals)
            .Where(j => j.TenantId == Tenant.Id)
            .ToDictionaryAsync(j => j.ReferenceNumber, StringComparer.Ordinal);

        Assert.All(
            new[] { "WAITING", "APPROVED", "REFUSED" },
            key =>
                Assert.Equal((1, 0, null), (journals[key].RequiredApprovals, journals[key].RequiredSeniorApprovals, journals[key].ApprovalPolicyVersionId)));

        Assert.All(new[] { "WAITING", "REFUSED", "SYSTEM" }, key => Assert.Empty(journals[key].Approvals));
        var approval = Assert.Single(journals["APPROVED"].Approvals);
        Assert.Equal(
            (Reviewer, false, journals["APPROVED"].ReviewedAt, Tenant.Id),
            (approval.ApproverId, approval.CountedAsSenior, approval.ApprovedAt, approval.TenantId));

        Assert.False(db.Database.HasPendingModelChanges());
        await db.GetService<IMigrator>().MigrateAsync(before);
    }

    [Fact]
    public async Task Administrators_get_both_permissions_and_other_roles_do_not()
    {
        await using var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        var before = await MigrateToBeforeAsync(db, "_AddJournalApprovalPolicyPages");
        var workspace = Guid.CreateVersion7();
        var administrator = Role("Owner", "iam-administrator");
        var manager = Role("Finance Manager", "finance-manager");
        db.AddRange(administrator, manager);
        await db.SaveChangesAsync();

        // To this upgrade and no further: later ones give administrators more.
        await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().Single(name => name.EndsWith("_AddJournalApprovalPolicyPages", StringComparison.Ordinal)));

        Assert.Equal(Added, await PermissionsAsync(administrator));
        Assert.Empty(await PermissionsAsync(manager));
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
    [InlineData(true, "transactions.view", "transactions.approve")]
    [InlineData(false, "transactions.approve", "transactions.create")]
    [InlineData(false, "transactions.approve", "transactions.reverse")]
    [InlineData(false, "transactions.view")]
    public async Task The_finance_manager_template_gains_both_unless_an_operator_made_it_prepare_journals(bool gains, params string[] chosen)
    {
        await using var db = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

        var before = await MigrateToBeforeAsync(db, "_AddJournalApprovalPolicyToModuleCatalogue");
        await db.ModuleCatalogue.Where(entry => entry.Id == FinanceManager)
            .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.PermissionKeys, chosen).SetProperty(entry => entry.Version, 4));

        // Only this upgrade: a later one gives the template more.
        await db.GetService<IMigrator>().MigrateAsync(
            db.Database.GetMigrations().Single(name => name.EndsWith("_AddJournalApprovalPolicyToModuleCatalogue", StringComparison.Ordinal)));

        var template = await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == FinanceManager);
        Assert.Equal((gains ? chosen.Concat(Added) : chosen).Order(StringComparer.Ordinal), template.PermissionKeys.Order(StringComparer.Ordinal));
        Assert.Equal(gains ? 5 : 4, template.Version);
        Assert.False(db.Database.HasPendingModelChanges());

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(chosen, (await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == FinanceManager)).PermissionKeys);
    }

    private static async Task<string> MigrateToBeforeAsync(DbContext db, string migration)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var before = migrations[migrations.FindIndex(name => name.EndsWith(migration, StringComparison.Ordinal)) - 1];
        await db.GetService<IMigrator>().MigrateAsync(before);
        return before;
    }

    private static Task<int> InsertAsync(DbContext db, string reference, string status, string? reviewer) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO accounting."Journals" ("Id", "TenantId", "ReferenceNumber", "Description", "Status", "TransactionDate", "ReviewedBy", "ReviewedAt", "CreatedAt", "CreatedBy", "RowVersion")
            VALUES ({Guid.CreateVersion7()}, {Tenant.Id}, {reference}, 'Before the limits', {status}, now(), {reviewer},
                CASE WHEN {reviewer}::text IS NULL THEN NULL ELSE now() - interval '1 day' END, now() - interval '2 days', 'System', ''::bytea)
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
