using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Features.IAM.Users.Seeding;
using LS.Persistence.Features.HR.Employees.Seeds;

namespace LS.Tests.Unit.Persistence;

/// <summary>
/// The repository can be public and EF copies seed data into every migration, so seeded people must be made up.
/// </summary>
public sealed class SeededStaffTests
{
    // Top-level domains that can never belong to a real mailbox.
    private static readonly string[] ReservedDomains = [".example", ".test", ".local"];

    [Fact]
    public void Seeded_staff_use_addresses_nobody_can_own()
    {
        var emails = EmployeeSeed.GetSeedData()
            .Select(static employee => employee.Email)
            .Concat(DevelopmentIdentitySeeder.GetSeededEmailsForIntegrationTests())
            .ToList();

        Assert.NotEmpty(emails);
        Assert.All(
            emails,
            static email => Assert.Contains(ReservedDomains, domain => email.EndsWith(domain, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Seeding_again_removes_only_sign_ins_an_earlier_seed_made()
    {
        var seeded = DevelopmentIdentitySeeder.GetSeededEmailsForIntegrationTests()[0];
        AppUser[] users =
        [
            new() { Email = seeded },
            new() { Email = "former@llansacco.local" },
            new() { Email = "created.in.app@jamii.example", EmployeeId = Guid.CreateVersion7() },
            new() { Email = null }
        ];

        Assert.Equal(["former@llansacco.local"], DevelopmentIdentitySeeder.FindStaleUsers(users.AsQueryable()).Select(static user => user.Email));
    }

    [Fact]
    public void Seeded_accounts_belong_to_the_seeded_employees()
    {
        Assert.Equal(
            EmployeeSeed.GetSeedData().Select(static employee => employee.Email).Order(StringComparer.Ordinal),
            DevelopmentIdentitySeeder.GetSeededEmailsForIntegrationTests().Order(StringComparer.Ordinal));
    }
}
