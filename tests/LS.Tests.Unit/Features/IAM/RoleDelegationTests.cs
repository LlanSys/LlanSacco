using System.Security.Claims;
using LS.Application.Features.IAM.Permissions.Commands;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Queries;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.QueryHandlers;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// An actor can hand out only the tenant access they hold, never platform permissions, and nobody grants, removes,
/// renames or deletes the System Administrator role through ordinary IAM edits. Ported from StarterTemplate's
/// IamDelegation and fitted to LlanSacco's tenant-scoped roles.
/// </summary>
public sealed class RoleDelegationTests : IAsyncDisposable
{
    private const string Teller = "Teller";
    private const string LoanOfficer = "Loan Officer";
    private static readonly Guid TenantId = Guid.CreateVersion7();
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;
    private readonly DefaultHttpContext _http = new();

    public RoleDelegationTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantProvider(TenantId),
            new FixedActorProvider("test-actor")));

        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>();

        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor { HttpContext = _http });
        services.AddScoped<IamDelegation>();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
    }

    private IamDelegation Delegation => _scope.ServiceProvider.GetRequiredService<IamDelegation>();

    private RoleManager<AppRole> RoleManager => _scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

    private UserManager<AppUser> UserManager => _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    [Fact]
    public async Task AnActorCanAssignOnlyRolesWhosePermissionsTheyHold()
    {
        await AddRoleAsync(Teller, "savings.view", "deposits.create");
        await AddRoleAsync(LoanOfficer, "loans.approve");
        SignIn("users.manage_roles", "savings.view", "deposits.create");

        Assert.True(await Delegation.CanChangeRolesAsync([], [Teller], CancellationToken.None));
        Assert.False(await Delegation.CanChangeRolesAsync([], [LoanOfficer], CancellationToken.None));
        Assert.False(await Delegation.CanChangeRolesAsync([LoanOfficer], [], CancellationToken.None));

        // Unchanged roles need no authority, so a held role can stay while another is added.
        Assert.True(await Delegation.CanChangeRolesAsync([LoanOfficer], [LoanOfficer, Teller], CancellationToken.None));
        Assert.True(await Delegation.CanChangeRolesAsync([LoanOfficer], [LoanOfficer], CancellationToken.None));
    }

    [Fact]
    public async Task ChangingRolesNeedsManageRolesAndAnExistingRole()
    {
        await AddRoleAsync(Teller, "savings.view");

        SignIn("savings.view");
        Assert.False(await Delegation.CanChangeRolesAsync([], [Teller], CancellationToken.None));

        SignIn("users.manage_roles", "savings.view");
        Assert.False(await Delegation.CanChangeRolesAsync([], ["No Such Role"], CancellationToken.None));
    }

    [Fact]
    public async Task NobodyGrantsOrRemovesSystemAdministratorThroughRoleEdits()
    {
        await AddRoleAsync(IamDelegation.ProtectedRole);
        SignInAsSystemAdministrator();

        Assert.False(await Delegation.CanChangeRolesAsync([], [IamDelegation.ProtectedRole], CancellationToken.None));
        Assert.False(await Delegation.CanChangeRolesAsync([IamDelegation.ProtectedRole], [], CancellationToken.None));
        Assert.True(await Delegation.CanChangeRolesAsync([IamDelegation.ProtectedRole], [IamDelegation.ProtectedRole], CancellationToken.None));
    }

    [Fact]
    public async Task SystemAdministratorHoldsEveryTenantPermissionButNoPlatformPermission()
    {
        await AddRoleAsync(LoanOfficer, "loans.approve");
        SignInAsSystemAdministrator();

        Assert.True(await Delegation.CanChangeRolesAsync([], [LoanOfficer], CancellationToken.None));
        Assert.True(Delegation.CanDelegate(["loans.approve", "users.manage_permissions"]));
        Assert.False(Delegation.CanDelegate([PlatformPermissions.ViewTenants]));
    }

    [Fact]
    public async Task DirectPermissionEditsRefusePlatformKeysAndKeepExistingPlatformGrants()
    {
        var user = await AddUserAsync("host-staff");
        Assert.True((await UserManager.AddClaimAsync(user, new Claim("permission", PlatformPermissions.ViewTenants))).Succeeded);
        SignInAsSystemAdministrator();
        var handler = new UpdateUserPermissions(
            UserManager,
            _scope.ServiceProvider.GetRequiredService<IamDBContext>(),
            Delegation,
            NullLogger<UpdateUserPermissions>.Instance);

        var refused = await handler.Handle(
            new UpdateUserPermissionsCommand(
            user.Id,
                new UpdateUserPermissionsRequest([PlatformPermissions.ManagePlatformStaff]),
            "test-actor"),
            CancellationToken.None);

        Assert.False(refused.IsSuccess);
        Assert.Equal(DelegationMessages.PlatformPermissions, refused.Error?.Message);

        // Saving tenant permissions (here: none) leaves the platform grant made through Platform staff in place.
        var saved = await handler.Handle(
            new UpdateUserPermissionsCommand(user.Id, new UpdateUserPermissionsRequest([]), "test-actor"),
            CancellationToken.None);

        Assert.True(saved.IsSuccess);
        Assert.Contains(
            await UserManager.GetClaimsAsync(user),
            claim => claim.Type == "permission" && claim.Value == PlatformPermissions.ViewTenants);
    }

    [Fact]
    public async Task DirectPermissionEditsNeedTheActorToHoldEachChangedPermission()
    {
        var user = await AddUserAsync("teller-user");
        var iam = _scope.ServiceProvider.GetRequiredService<IamDBContext>();
        iam.Permissions.Add(LS.Domain.Features.IAM.Permissions.Entities.Permission.Create(null, "Loans", "loans", "approve", "Approve loans", "test-actor"));
        await iam.SaveChangesAsync();
        SignIn("users.manage_permissions", "savings.view");
        var handler = new UpdateUserPermissions(
            UserManager,
            _scope.ServiceProvider.GetRequiredService<IamDBContext>(),
            Delegation,
            NullLogger<UpdateUserPermissions>.Instance);

        var refused = await handler.Handle(
            new UpdateUserPermissionsCommand(
            user.Id,
                new UpdateUserPermissionsRequest(["loans.approve"]),
            "test-actor"),
            CancellationToken.None);

        Assert.False(refused.IsSuccess);
        Assert.Equal(DelegationMessages.Permissions, refused.Error?.Message);
    }

    [Fact]
    public async Task SystemAdministratorCannotBeRenamedOrDeletedAndNoRoleTakesItsName()
    {
        var protectedRole = await AddRoleAsync(IamDelegation.ProtectedRole);
        var teller = await AddRoleAsync(Teller);
        var update = new UpdateRole(RoleManager, NullLogger<UpdateRole>.Instance);
        var delete = new DeleteRole(RoleManager, _scope.ServiceProvider.GetRequiredService<IamDBContext>(), NullLogger<DeleteRole>.Instance);

        Assert.False((await update.Handle(
            new UpdateRoleCommand(protectedRole.Id, new UpdateRoleRequest("Administrators", null), "test-actor"),
            CancellationToken.None)).IsSuccess);

        Assert.False((await update.Handle(
            new UpdateRoleCommand(teller.Id, new UpdateRoleRequest(IamDelegation.ProtectedRole, null), "test-actor"),
            CancellationToken.None)).IsSuccess);

        Assert.False((await delete.Handle(new DeleteRoleCommand(protectedRole.Id, "test-actor"), CancellationToken.None)).IsSuccess);

        Assert.Equal(IamDelegation.ProtectedRole, (await RoleManager.FindByIdAsync(protectedRole.Id))!.Name);
        Assert.True((await update.Handle(
            new UpdateRoleCommand(teller.Id, new UpdateRoleRequest("Senior Teller", null), "test-actor"),
            CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task TenantAdministratorIsProtectedLikeSystemAdministrator()
    {
        const string Administrator = LS.SharedKernel.Features.IAM.Users.RoleAccessRules.TenantAdministratorRole;
        var iam = _scope.ServiceProvider.GetRequiredService<IamDBContext>();
        _http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, Administrator)], "test"));
        var create = await new CreateRole(RoleManager, NullLogger<CreateRole>.Instance)
            .Handle(new CreateRoleCommand(new CreateRoleRequest(Administrator, null), "test-actor"), CancellationToken.None);
        Assert.False(create.IsSuccess);

        var role = await AddRoleAsync(Administrator);
        Assert.False(await Delegation.CanChangeRolesAsync([], [Administrator], CancellationToken.None));
        Assert.False(await Delegation.CanChangeRolesAsync([Administrator], [], CancellationToken.None));
        Assert.False((await new UpdateRole(RoleManager, NullLogger<UpdateRole>.Instance).Handle(
            new UpdateRoleCommand(role.Id, new UpdateRoleRequest("Administrators", null), "test-actor"), CancellationToken.None)).IsSuccess);
        Assert.False((await new DeleteRole(RoleManager, iam, NullLogger<DeleteRole>.Instance)
            .Handle(new DeleteRoleCommand(role.Id, "test-actor"), CancellationToken.None)).IsSuccess);

        var permissions = await new UpdateRolePermissions(RoleManager, iam, Delegation, NullLogger<UpdateRolePermissions>.Instance).Handle(
            new UpdateRolePermissionsCommand(role.Id, new UpdateRolePermissionsRequest([]), "test-actor"), CancellationToken.None);
        Assert.Equal(DelegationMessages.AdministratorRolePermissions, permissions.Error?.Message);

        // They can still hand out any workspace permission, as a System Administrator could, but no platform one.
        Assert.True(Delegation.CanDelegate(["members.view"]));
        Assert.False(Delegation.CanDelegate([PlatformPermissions.ViewTenants]));
    }

    [Fact]
    public async Task TheMemberRoleNeverGetsPermissionsAndCannotBeChangedOrDeleted()
    {
        var member = await AddRoleAsync(IamDelegation.MemberRole);
        var teller = await AddRoleAsync(Teller);
        var iam = _scope.ServiceProvider.GetRequiredService<IamDBContext>();
        iam.Permissions.Add(LS.Domain.Features.IAM.Permissions.Entities.Permission.Create(null, "Loans", "loans", "approve", "Approve loans", "test-actor"));
        await iam.SaveChangesAsync();
        SignInAsSystemAdministrator();
        var permissions = new UpdateRolePermissions(RoleManager, iam, Delegation, NullLogger<UpdateRolePermissions>.Instance);
        var update = new UpdateRole(RoleManager, NullLogger<UpdateRole>.Instance);
        var delete = new DeleteRole(RoleManager, iam, NullLogger<DeleteRole>.Instance);

        var granted = await permissions.Handle(
            new UpdateRolePermissionsCommand(member.Id, new UpdateRolePermissionsRequest(["loans.approve"]), "test-actor"),
            CancellationToken.None);
        var renamed = await update.Handle(new UpdateRoleCommand(member.Id, new UpdateRoleRequest("Staff", null), "test-actor"), CancellationToken.None);
        var nameTaken = await update.Handle(new UpdateRoleCommand(teller.Id, new UpdateRoleRequest(" member ", null), "test-actor"), CancellationToken.None);
        var deleted = await delete.Handle(new DeleteRoleCommand(member.Id, "test-actor"), CancellationToken.None);

        Assert.Equal(DelegationMessages.MemberRolePermissions, granted.Error?.Message);
        Assert.Equal(DelegationMessages.MemberRoleChange, renamed.Error?.Message);
        Assert.Equal(DelegationMessages.MemberRoleChange, nameTaken.Error?.Message);
        Assert.Equal(DelegationMessages.MemberRoleChange, deleted.Error?.Message);
        Assert.Empty(await RoleManager.GetClaimsAsync(member));
        Assert.Equal("Member", (await RoleManager.FindByIdAsync(member.Id))!.Name);

        // The same permission is fine on a staff role.
        Assert.True((await permissions.Handle(
            new UpdateRolePermissionsCommand(teller.Id, new UpdateRolePermissionsRequest(["loans.approve"]), "test-actor"),
            CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task UsersCanBeFilteredByTheRecordTheyAreLinkedTo()
    {
        await AddUserAsync("system-user");
        var member = AppUser.CreateForMember(
            TenantId, Guid.CreateVersion7(), "member-user", "Test", "Member", "member-user@example.test", "+254700000001", "12345678", "test-actor");
        Assert.True((await UserManager.CreateAsync(member)).Succeeded);
        var handler = new GetAdminUsers(UserManager, _scope.ServiceProvider.GetRequiredService<IamDBContext>());

        var members = await handler.Handle(new GetAdminUsersQuery(new AdminUserSearchRequest(LinkedRecordType: "Member")), CancellationToken.None);

        Assert.Equal([member.Id], members.Data!.Items.Select(user => user.Id));
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    private async Task<AppRole> AddRoleAsync(string name, params string[] permissions)
    {
        var role = new AppRole { Name = name, TenantId = TenantId };
        Assert.True((await RoleManager.CreateAsync(role)).Succeeded);

        foreach (var permission in permissions)
        {
            Assert.True((await RoleManager.AddClaimAsync(role, new Claim("permission", permission))).Succeeded);
        }

        return role;
    }

    private async Task<AppUser> AddUserAsync(string name)
    {
        var user = AppUser.Create(TenantId, null, name, "Test", "User", $"{name}@example.test", "+254700000000", "test-actor");
        Assert.True((await UserManager.CreateAsync(user)).Succeeded);
        return user;
    }

    private void SignIn(params string[] permissions)
    {
        _http.User = new ClaimsPrincipal(new ClaimsIdentity(
            permissions.Select(static permission => new Claim("permission", permission)), "test"));
    }

    private void SignInAsSystemAdministrator() => _http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, IamDelegation.ProtectedRole)], "test"));

    private sealed class FixedTenantProvider(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
