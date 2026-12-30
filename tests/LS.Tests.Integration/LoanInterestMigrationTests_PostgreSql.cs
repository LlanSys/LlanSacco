using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Shared.Migrations.Generators;
using LS.Persistence.Features.Loans.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>What the upgrade to charged interest does with the instalments a deployment already has.</summary>
public sealed class LoanInterestMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    [Fact]
    public async Task Instalments_are_kept_and_none_is_charged_by_the_upgrade()
    {
        var tenantId = Guid.CreateVersion7();
        var tenant = Substitute.For<ICurrentTenantProvider>();
        tenant.TenantId.Returns(tenantId);
        var connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = $"loan_interest_{Guid.CreateVersion7():N}" }.ConnectionString;
        await using var db = new LoansPostgreSqlDBContext(
            new DbContextOptionsBuilder<LoansPostgreSqlDBContext>()
                .UseNpgsql(connection, provider => provider.MigrationsHistoryTable("__EFMigrationsHistory_Loans"))
                .ReplaceService<IMigrationsSqlGenerator, IdempotentNpgsqlMigrationsSqlGenerator>().Options,
            tenant,
            Substitute.For<ICurrentActorProvider>());

        var migrations = db.Database.GetMigrations().ToList();
        var target = migrations.FindIndex(name => name.EndsWith("_ChargeLoanInterest", StringComparison.Ordinal));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(migrations[target]);

        var product = LoanProduct.Create(tenantId, "P-1", "Normal", null, 12, InterestMethod.ReducingBalance, 12, 100000, "officer");
        var loan = LoanApplication.Create(tenantId, "LN-1", Guid.CreateVersion7(), product.Id, 6000, 12, 2, InterestMethod.ReducingBalance, "officer");
        var cancelled = Instalment(1);
        cancelled.CancelledAt = DateTimeOffset.UtcNow;
        db.AddRange(product, loan, cancelled, Instalment(1), Instalment(2));
        await db.SaveChangesAsync();

        // Back to how a deployment is today, and through the upgrade again.
        await migrator.MigrateAsync(migrations[target - 1]);
        await migrator.MigrateAsync(migrations[target]);

        db.ChangeTracker.Clear();
        var kept = await db.LoanRepaymentSchedules.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(3, kept.Count);
        Assert.All(
            kept,
            instalment =>
            {
                Assert.Equal((3000m, 60m), (instalment.PrincipalExpected, instalment.InterestExpected));
                Assert.Null(instalment.ChargedOn);
                Assert.Equal((0m, 0m, 0m, 0m), (instalment.InterestCharged, instalment.PrincipalDue, instalment.InterestPaid, instalment.PrincipalPaid));
            });

        // A number is used once among the instalments that count.
        db.Add(Instalment(2));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        LoanRepaymentSchedule Instalment(int number) =>
            LoanRepaymentSchedule.Create(tenantId, loan.Id, number, DateTimeOffset.UtcNow.AddMonths(number), 3000, 60, "officer");
    }
}
