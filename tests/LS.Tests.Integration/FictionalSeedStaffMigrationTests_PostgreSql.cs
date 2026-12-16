using LS.Persistence.Features.HR.DataContext;
using LS.Persistence.Features.HR.Employees.Seeds;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>
/// Databases created before the seeded staff became made-up people must lose the old details when they are upgraded.
/// </summary>
public sealed class FictionalSeedStaffMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string BeforeFictionalStaff = "_ApplicationRowVersions";

    [Fact]
    public async Task Upgrade_replaces_the_details_of_staff_seeded_earlier()
    {
        var connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
        {
            Database = $"seed_staff_{Guid.CreateVersion7():N}"
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<HrPostgreSqlDBContext>().UseNpgsql(connection).Options;
        var seeded = EmployeeSeed.GetSeedData().ToDictionary(static employee => employee.Id);
        var ids = seeded.Keys.ToList();

        await using var db = new HrPostgreSqlDBContext(options);
        await db.GetService<IMigrator>().MigrateAsync(
            db.Database.GetMigrations().Single(static name => name.EndsWith(BeforeFictionalStaff, StringComparison.Ordinal)));

        // Stand-ins for the old details, which must not be written down again.
        var changed = await db.Employees.IgnoreQueryFilters()
            .Where(employee => ids.Contains(employee.Id))
            .ExecuteUpdateAsync(static update => update
                .SetProperty(employee => employee.Email, employee => "old-" + employee.Number + "@old.example")
                .SetProperty(employee => employee.FirstName, "Old")
                .SetProperty(employee => employee.LastName, "Name")
                .SetProperty(employee => employee.IdNumber, employee => "old-" + employee.Number)
                .SetProperty(employee => employee.PhoneNationalNumber, "000000000")
                .SetProperty(employee => employee.PhoneNumber, "+254000000000"));

        Assert.Equal(seeded.Count, changed);

        await db.Database.MigrateAsync();

        var upgraded = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(employee => ids.Contains(employee.Id))
            .ToListAsync();

        Assert.Equal(seeded.Count, upgraded.Count);

        foreach (var employee in upgraded)
        {
            var expected = seeded[employee.Id];
            // The administrator's address was already made up and did not change in this migration.
            if (!expected.Email.EndsWith("@llansacco.local", StringComparison.Ordinal))
            {
                Assert.Equal(expected.Email, employee.Email);
            }

            Assert.Equal(expected.FirstName, employee.FirstName);
            Assert.Equal(expected.LastName, employee.LastName);
            Assert.Equal(expected.IdNumber, employee.IdNumber);
            Assert.Equal(expected.PhoneNationalNumber, employee.PhoneNationalNumber);
            Assert.Equal(expected.PhoneNumber, employee.PhoneNumber);
        }
    }
}
