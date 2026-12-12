using LS.Domain.Features.ControlPlane.Tenants;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.ControlPlane.Tenants.Repositories;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LS.Tests.Integration;

public sealed class CustomerNumberTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    [Fact]
    public async Task ExistingCustomersAreNumberedAndLaterNumbersNeverRepeat()
    {
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
        {
            Database = $"customer_numbers_{Guid.CreateVersion7():N}"
        }.ConnectionString;
        var first = NewTenant("first");
        var second = NewTenant("second");
        var entered = NewTenant("entered");
        var enteredReference = CustomerReferenceFormat.Create("ZZ99", DateTimeOffset.UnixEpoch, 7);
        entered.SetCustomerReference(enteredReference);

        await using (var db = CreateContext(connection))
        {
            var previous = db.Database.GetMigrations().Single(m => m.EndsWith("_AddTenantCustomerReference", StringComparison.Ordinal));
            await db.GetService<IMigrator>().MigrateAsync(previous);

            foreach (var tenant in new[] { first, second, entered })
            {
                db.Tenants.Add(tenant);
                await db.SaveChangesAsync();
            }

            await db.Database.MigrateAsync();
        }

        await using (var db = CreateContext(connection))
        {
            var references = await db.Tenants.ToDictionaryAsync(tenant => tenant.Id, tenant => tenant);
            Assert.Equal(CustomerReferenceFormat.Create(references[first.Id].CreatedAt, 1), references[first.Id].CustomerReference);
            Assert.Equal(CustomerReferenceFormat.Create(references[second.Id].CreatedAt, 2), references[second.Id].CustomerReference);
            Assert.Null(references[Tenant.PlatformTenantId].CustomerReference);
            Assert.Equal(enteredReference, references[entered.Id].CustomerReference);
        }

        var numbers = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            await using var db = CreateContext(connection);
            return await new TenantRepository(db).NextCustomerNumberAsync(CancellationToken.None);
        }));

        Assert.Equal(Enumerable.Range(3, 20).Select(number => (long)number), numbers.Order());
    }

    private static ControlPlanePostgreSqlDBContext CreateContext(string connection)
    {
        return new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(connection).Options);
    }

    private static Tenant NewTenant(string name)
    {
        return new Tenant
        {
            Identifier = name,
            DisplayName = name,
            HostName = name + ".invalid",
            DeploymentStampId = Tenant.PlatformTenantId,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = "fixture"
        };
    }
}
