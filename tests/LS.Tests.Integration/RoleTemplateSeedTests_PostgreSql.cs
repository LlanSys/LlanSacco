using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Users.Enums;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.SharedKernel.Extensions;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>The SACCO role templates the migrations seed: what they may contain, and who may not hold what together.</summary>
public sealed class RoleTemplateSeedTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    // Whoever holds the first permission prepares what the second one approves or pays out. Some of these permissions come
    // with later work and are listed already, so a template cannot combine them when they arrive. One line per pair.
    private static readonly (string Prepares, string Approves)[] SeparatedDuties =
    [
        ("members.create", "members.approve"),
        ("applications.create", "applications.approve"),
        ("applications.approve", "applications.disburse"),
        ("transactions.create", "transactions.approve"),
        ("transactions.create", "transactions.approve.senior"),
        ("transactions.reverse", "transactions.approve"),
        ("transactions.reverse", "transactions.approve.senior"),
        ("banking-transactions.reverse", "banking-transactions.reverse.approve"),
        ("loans-transactions.reverse", "loans-transactions.reverse.approve"),
        ("checkoff.reverse", "checkoff.reverse.approve"),
        ("opening-balances.prepare", "opening-balances.approve"),
        ("checkoff.prepare", "checkoff.post"),
        ("dividends.manage", "dividends.approve"),
        ("hr.payroll.run", "hr.payroll.close"),
        ("employees.create", "hr.payroll.run"),
        ("employees.edit", "hr.payroll.run")
    ];

    // The administrator holds every permission of the workspace by design.
    private const string Administrator = "iam-administrator";

    [Fact]
    public async Task No_role_template_holds_both_halves_of_a_separated_duty()
    {
        var (catalogue, _) = await LoadAsync();

        var conflicts = JobRoles(catalogue).SelectMany(template =>
        {
            var held = template.PermissionKeys.Concat(template.OptionalPermissionKeys).ToHashSet(StringComparer.Ordinal);
            return SeparatedDuties
                .Where(pair => held.Contains(pair.Prepares) && held.Contains(pair.Approves))
                .Select(pair => $"{template.Key}: {pair.Prepares} and {pair.Approves}");
        });

        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task Role_templates_use_existing_permissions_their_module_can_rely_on()
    {
        var (catalogue, modules) = await LoadAsync();
        var dependencies = modules.ToDictionary(module => module.Key, module => module.DependencyKeys, StringComparer.Ordinal);
        var owners = catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission)
            .ToDictionary(entry => entry.Key, entry => entry.ModuleKey, StringComparer.Ordinal);

        foreach (var template in JobRoles(catalogue))
        {
            var available = WithDependencies(template.ModuleKey, dependencies);

            // Required permissions come with the module. Optional ones are exactly those that may be missing.
            Assert.All(template.PermissionKeys, key => Assert.Contains(owners[key], available));
            Assert.All(template.OptionalPermissionKeys, key => Assert.DoesNotContain(owners[key], available));
        }
    }

    [Fact]
    public async Task Every_staff_role_workspaces_have_today_has_a_template_of_the_same_name()
    {
        var (catalogue, _) = await LoadAsync();
        var titles = JobRoles(catalogue).Select(template => template.Title).ToArray();

        // System Administrator is the bootstrap role, and Customer is for members, not staff.
        var staffRoles = Enum.GetValues<Roles>().Except([Roles.SysAdmin, Roles.Customer]).Select(role => role.ToDisplayString());

        Assert.Equal(titles.Length, titles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Empty(staffRoles.Except(titles, StringComparer.Ordinal));
    }

    private static IEnumerable<ModuleCatalogueEntry> JobRoles(IEnumerable<ModuleCatalogueEntry> catalogue)
        => catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.RoleTemplate && entry.Key != Administrator);

    private static HashSet<string> WithDependencies(string module, Dictionary<string, string[]> dependencies)
        => [module, .. dependencies[module].SelectMany(parent => WithDependencies(parent, dependencies))];

    private async Task<(List<ModuleCatalogueEntry> Catalogue, List<ModuleDefinition> Modules)> LoadAsync()
    {
        var connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
        {
            Database = $"role_templates_{Guid.CreateVersion7():N}"
        }.ConnectionString;
        await using var db = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(connection).Options);
        await db.Database.MigrateAsync();

        var catalogue = await db.ModuleCatalogue.AsNoTracking().ToListAsync();
        Assert.Equal(19, JobRoles(catalogue).Count());
        return (catalogue, await db.ModuleDefinitions.AsNoTracking().ToListAsync());
    }
}
