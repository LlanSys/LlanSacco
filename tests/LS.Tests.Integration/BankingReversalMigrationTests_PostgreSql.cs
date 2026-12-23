using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Banking.DataContext;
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

/// <summary>What the upgrade to Banking reversals does with the transactions, administrators and role templates a deployment already has.</summary>
public sealed class BankingReversalMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string Request = "banking-transactions.reverse";
    private const string Approve = "banking-transactions.reverse.approve";
    private static readonly Guid Teller = new("01a27c39-ee19-76b6-81b9-28012b223ffa");
    private static readonly Guid BranchManager = new("01a27c39-ee19-7519-b991-33b48f519aaf");
    private static readonly DateTimeOffset Moment = new(2026, 5, 4, 8, 0, 0, TimeSpan.Zero);

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"banking_reversals_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Earlier_fees_and_penalties_are_linked_to_their_withdrawal()
    {
        await using var db = new BankingPostgreSqlDBContext(
            new DbContextOptionsBuilder<BankingPostgreSqlDBContext>()
                .UseNpgsql(_connection)
                .ReplaceService<IMigrationsSqlGenerator, IdempotentNpgsqlMigrationsSqlGenerator>()
                .Options,
            new Tenant(),
            new Actor());

        var (before, target) = await MigrateToBeforeAsync(db, "_AddBankingReversals");
        var (savings, other, deposit) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        // Foreign keys are not what is tested here, so rows are written without their accounts.
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlAsync($"SET session_replication_role = replica");
        var first = await SavingsAsync(savings, "Withdrawal", 300, Moment);
        var firstFee = await SavingsAsync(savings, "Fee", 25, Moment.AddMilliseconds(3));
        var second = await SavingsAsync(savings, "Withdrawal", 100, Moment.AddSeconds(4));
        var secondFee = await SavingsAsync(savings, "Fee", 25, Moment.AddSeconds(4).AddMilliseconds(3));
        await SavingsAsync(other, "Withdrawal", 50, Moment.AddMinutes(-1));
        var lone = await SavingsAsync(other, "Fee", 25, Moment);
        var paidOut = await TermAsync("Withdrawal", 500, "R-1", Moment);
        var forfeited = await TermAsync("Penalty", 0, "Early Withdrawal Interest Forfeiture: 6.1234", Moment);
        var flat = await TermAsync("Penalty", 50, "Early Withdrawal Flat Penalty", Moment);

        await db.GetService<IMigrator>().MigrateAsync(target);

        var savingsLinks = await db.SavingsTransactions.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.ParentTransactionId);
        Assert.Equal((first, second, null), (savingsLinks[firstFee], savingsLinks[secondFee], savingsLinks[lone]));
        Assert.Null(savingsLinks[first]);
        var penalties = await db.DepositTransactions.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(t => t.Id);
        Assert.Equal((paidOut, 6.1234m), (penalties[forfeited].ParentTransactionId, penalties[forfeited].InterestForfeited));
        Assert.Equal((paidOut, null), (penalties[flat].ParentTransactionId, penalties[flat].InterestForfeited));

        Assert.False(db.Database.HasPendingModelChanges());
        await db.GetService<IMigrator>().MigrateAsync(before);

        async Task<Guid> SavingsAsync(Guid account, string type, decimal amount, DateTimeOffset at)
        {
            var id = Guid.CreateVersion7();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO banking."SavingsTransactions" ("Id", "TenantId", "SavingsAccountId", "Type", "Amount", "CreatedAt", "CreatedBy", "RowVersion")
                VALUES ({id}, {Tenant.Id}, {account}, {type}, {amount}, {at}, 'System', ''::bytea)
                """);

            return id;
        }

        async Task<Guid> TermAsync(string type, decimal amount, string reference, DateTimeOffset at)
        {
            var id = Guid.CreateVersion7();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO banking."DepositTransactions" ("Id", "TenantId", "DepositAccountId", "Type", "Amount", "BalanceAfter", "Reference", "CreatedAt", "CreatedBy", "RowVersion")
                VALUES ({id}, {Tenant.Id}, {deposit}, {type}, {amount}, 0, {reference}, {at}, 'System', ''::bytea)
                """);

            return id;
        }
    }

    [Fact]
    public async Task Administrators_get_both_permissions_and_other_roles_do_not()
    {
        await using var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        var (before, target) = await MigrateToBeforeAsync(db, "_AddBankingReversalPages");
        var workspace = Guid.CreateVersion7();
        var administrator = Role("Owner", "iam-administrator");
        var teller = Role("Teller", "teller");
        db.AddRange(administrator, teller);
        await db.SaveChangesAsync();

        await db.GetService<IMigrator>().MigrateAsync(target);

        Assert.Equal([Request, Approve], await PermissionsAsync(administrator));
        Assert.Empty(await PermissionsAsync(teller));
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
    [InlineData(true, true, "members.view", "banking-transactions.post")]
    [InlineData(true, false, "members.view")]
    [InlineData(true, false, "banking-transactions.post", Approve)]
    [InlineData(false, true, "members.view", "teller-tills.manage")]
    [InlineData(false, false, "teller-tills.manage", Request)]
    public async Task A_template_gains_its_permission_unless_an_operator_gave_it_other_work(bool isTeller, bool gains, params string[] chosen)
    {
        var id = isTeller ? Teller : BranchManager;
        await using var db = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

        var (before, target) = await MigrateToBeforeAsync(db, "_AddBankingReversalsToModuleCatalogue");
        await db.ModuleCatalogue.Where(entry => entry.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.PermissionKeys, chosen).SetProperty(entry => entry.Version, 4));

        await db.GetService<IMigrator>().MigrateAsync(target);

        var template = await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == id);
        Assert.Equal(gains ? [.. chosen, isTeller ? Request : Approve] : chosen, template.PermissionKeys);
        Assert.Equal(gains ? 5 : 4, template.Version);
        Assert.False(db.Database.HasPendingModelChanges());

        if (gains)
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            Assert.Equal(chosen, (await db.ModuleCatalogue.AsNoTracking().SingleAsync(entry => entry.Id == id)).PermissionKeys);
        }
    }

    private static async Task<(string Before, string Target)> MigrateToBeforeAsync(DbContext db, string migration)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.FindIndex(name => name.EndsWith(migration, StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(migrations[index - 1]);
        return (migrations[index - 1], migrations[index]);
    }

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
