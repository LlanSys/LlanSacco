using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LS.Tests.Integration;

/// <summary>Other contexts learn about staff accounts only of their own workspace, and never treat a member as staff.</summary>
public sealed class StaffUserDirectoryTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly Guid _otherTenantId = Guid.CreateVersion7();
    private readonly string _databaseName = "staff_directory_" + Guid.CreateVersion7().ToString("N");
    private AppUser _staff = null!;
    private AppUser _member = null!;
    private AppUser _deleted = null!;
    private AppUser _elsewhere = null!;

    public async Task InitializeAsync()
    {
        _staff = User(_tenantId, "staff", "Wanjiru");
        _deleted = User(_tenantId, "deleted", "Kiptoo");
        _deleted.MarkAsDeleted("test-actor");
        _member = AppUser.CreateForMember(
            _tenantId, Guid.CreateVersion7(), "member", "Achieng", "Demo", "member@example.test", "+254700000000", "00000000", "test-actor");

        _elsewhere = User(_otherTenantId, "elsewhere", "Otieno");

        await using var db = Context(_tenantId);
        await db.Database.EnsureCreatedAsync();
        db.Users.AddRange(_staff, _deleted, _member);
        await db.SaveChangesAsync();

        await using var otherDb = Context(_otherTenantId);
        otherDb.Users.Add(_elsewhere);
        await otherDb.SaveChangesAsync();
    }

    [Fact]
    public async Task Only_current_staff_accounts_of_the_workspace_are_staff()
    {
        await using var db = Context(_tenantId);
        var directory = new StaffUserDirectory(db, new FixedTenant(_tenantId));

        Assert.True(await directory.IsStaffUserAsync(_staff.Id, CancellationToken.None));
        Assert.False(await directory.IsStaffUserAsync(_member.Id, CancellationToken.None));
        Assert.False(await directory.IsStaffUserAsync(_deleted.Id, CancellationToken.None));
        Assert.False(await directory.IsStaffUserAsync(_elsewhere.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Names_cover_deleted_accounts_but_never_another_workspace()
    {
        await using var db = Context(_tenantId);

        var names = await new StaffUserDirectory(db, new FixedTenant(_tenantId)).GetNamesAsync([_staff.Id, _deleted.Id, _elsewhere.Id, "unknown"], CancellationToken.None);

        Assert.Equal(2, names.Count);
        Assert.Equal("Wanjiru Demo", names[_staff.Id]);
        Assert.Equal("Kiptoo Demo", names[_deleted.Id]);
    }

    public async Task DisposeAsync()
    {
        await using var db = Context(_tenantId);
        await db.Database.EnsureDeletedAsync();
    }

    private static AppUser User(Guid tenantId, string userName, string firstName) =>
        AppUser.Create(tenantId, null, userName, firstName, "Demo", $"{userName}@example.test", "+254700000000", "test-actor");

    private IamDBContext Context(Guid tenantId)
    {
        var connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName };
        var options = new DbContextOptionsBuilder<IamDBContext>().UseNpgsql(connection.ConnectionString).Options;
        return new IamDBContext(options, new FixedTenant(tenantId), new FixedActor());
    }

    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId => tenantId;
    }

    private sealed class FixedActor : ICurrentActorProvider
    {
        public string ActorId => "test-actor";
    }
}
