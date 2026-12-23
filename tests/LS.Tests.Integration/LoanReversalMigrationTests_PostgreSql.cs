using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>What the upgrade to loan reversals does with the administrators and role templates a deployment already has.</summary>
public sealed class LoanReversalMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Request = "loans-transactions.reverse";
    private const string Approve = "loans-transactions.reverse.approve";
    private static readonly Guid DisbursementOfficer = new("01a27c39-ee19-735c-87a0-5a78ce4b0d28");
    private static readonly Guid CollectionsOfficer = new("01a27c39-ee19-7937-a549-a739d7f66987");
    private static readonly Guid FinanceManager = new("01a27c39-ee19-7e53-b958-e9e20829a57c");

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"loan_reversals_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Administrators_get_both_permissions_and_other_roles_do_not()
    {
        await using var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        var (before, target) = await MigrateToBeforeAsync(db, "_AddLoanReversalPages");
        var workspace = Guid.CreateVersion7();
        var administrator = Role("Owner", "iam-administrator");
        var officer = Role("Collections Officer", "collections-officer");
        db.AddRange(administrator, officer);
        await db.SaveChangesAsync();

        await db.GetService<IMigrator>().MigrateAsync(target);

        Assert.Equal([Request, Approve], await PermissionsAsync(administrator));
        Assert.Empty(await PermissionsAsync(officer));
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
    [InlineData("disbursement", true, "applications.view", "applications.disburse")]
    [InlineData("disbursement", false, "applications.view", "repayments.create")]
    [InlineData("collections", true, "collections.view", "repayments.create")]
    [InlineData("collections", false, "collections.view")]
    [InlineData("collections", false, "repayments.create", Approve)]
    [InlineData("finance", true, "transactions.approve")]
    [InlineData("finance", false, "transactions.view")]
    [InlineData("finance", false, "transactions.approve", Request)]
    public async Task A_template_gains_its_permission_unless_an_operator_gave_it_other_work(string template, bool gains, params string[] chosen)
    {
        var id = template switch { "disbursement" => DisbursementOfficer, "collections" => CollectionsOfficer, _ => FinanceManager };
        await using var db = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

        var (before, target) = await MigrateToBeforeAsync(db, "_AddLoanReversalsToModuleCatalogue");
        string[] optional = ["dividends.view"];
        await db.ModuleCatalogue.Where(entry => entry.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.PermissionKeys, chosen)
                .SetProperty(entry => entry.OptionalPermissionKeys, optional)
                .SetProperty(entry => entry.Version, 4));

        await db.GetService<IMigrator>().MigrateAsync(target);

        var isFinance = id == FinanceManager;
        var migrated = await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == id);
        Assert.Equal(gains && !isFinance ? [.. chosen, Request] : chosen, migrated.PermissionKeys);
        Assert.Equal(gains && isFinance ? [.. optional, Approve] : optional, migrated.OptionalPermissionKeys);
        Assert.Equal(gains ? 5 : 4, migrated.Version);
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
