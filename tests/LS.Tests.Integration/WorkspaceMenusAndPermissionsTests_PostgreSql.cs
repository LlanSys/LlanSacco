using System.Diagnostics.CodeAnalysis;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Menus;
using LS.Application.Features.IAM.Menus.Commands;
using LS.Application.Features.IAM.Menus.Queries;
using LS.Application.Features.IAM.Permissions;
using LS.Application.Features.IAM.Permissions.Commands;
using LS.Application.Features.IAM.Permissions.Queries;
using LS.Application.Features.IAM.ReferenceData;
using LS.Application.Features.IAM.ReferenceData.Commands;
using LS.Application.Features.IAM.ReferenceData.Queries;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Menus.Repositories;
using LS.Persistence.Features.IAM.Permissions.Repositories;
using LS.Persistence.Features.IAM.ReferenceData.Repositories;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.SharedKernel.Features.IAM.Menus.Dtos;
using LS.SharedKernel.Features.IAM.Permissions.Dtos;
using LS.SharedKernel.Features.IAM.ReferenceData.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>Every workspace gets the built-in menus, permissions and choices, and changes only its own view of them.</summary>
public sealed class WorkspaceMenusAndPermissionsTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private static readonly Guid FirstWorkspace = new("0194f700-0000-7000-8000-000000000001");
    private static readonly Guid OtherWorkspace = new("0194f700-0000-7000-8000-0000000000aa");

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"workspace_menus_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task A_new_workspace_gets_the_same_built_in_menus_permissions_and_choices_as_the_first()
    {
        await MigrateAsync();
        var permissions = await CataloguePermissionsAsync();
        await using var first = await OpenAsync(FirstWorkspace);
        await using var other = await OpenAsync(OtherWorkspace);

        foreach (var placement in new[] { "Sidebar", "AdminCenter" })
        {
            var expected = await first.NavigationAsync(placement, permissions);
            Assert.NotEmpty(expected);
            Assert.Equal(expected, await other.NavigationAsync(placement, permissions));
        }

        Assert.Equal(
            (await first.PermissionsAsync()).Where(permission => permission.ModuleKey is not null).OrderBy(permission => permission.Id),
            (await other.PermissionsAsync()).OrderBy(permission => permission.Id));

        var choices = await other.ChoicesAsync();
        Assert.Contains(choices.MenuPlacements, placement => placement.Key == "AdminCenter");
        Assert.DoesNotContain(choices.MenuPlacements, placement => placement.Key == "ControlPanel");
        Assert.Contains(choices.PermissionContexts, context => context.Key == "Banking");
        Assert.Contains(choices.PermissionResources, resource => resource is { Key: "members", ParentKey: "Membership" });
        Assert.Contains(choices.PermissionActions, action => action.Key == "approve");
        Assert.Contains(choices.MenuRoutes, route => route is { Key: "/admin/branches", ParentKey: "AdminCenter" });
        Assert.Contains(choices.MenuIcons, icon => icon.Key == "Dashboard");
    }

    [Theory]
    [InlineData("0194f700-0000-7000-8000-000000000001")]
    [InlineData("0194f700-0000-7000-8000-0000000000aa")]
    public async Task Every_built_in_menu_can_be_saved_unchanged_and_then_looks_the_same(string workspace)
    {
        await MigrateAsync();
        await using var app = await OpenAsync(Guid.Parse(workspace));
        var before = (await app.MenusAsync()).Where(menu => menu.IsBuiltIn).ToArray();
        Assert.NotEmpty(before);

        foreach (var menu in before)
        {
            var saved = await app.UpdateAsync(Request(menu));
            Assert.True(saved.IsSuccess, $"{menu.Key}: {saved.Message}");
        }

        var after = (await app.MenusAsync()).ToDictionary(menu => menu.Id);
        Assert.All(before, menu => Assert.Equal(
            menu with { Children = [], IsOverride = true, OverrideVersion = 1 }, after[menu.Id] with { Children = [] }));
    }

    [Fact]
    public async Task A_change_stays_in_its_workspace_and_can_be_reset()
    {
        await MigrateAsync();
        await using var first = await OpenAsync(FirstWorkspace);
        await using var other = await OpenAsync(OtherWorkspace);
        var branches = await other.MenuAsync("/admin/branches");

        var renamed = await other.UpdateAsync(Request(branches) with { Title = "Our branches", IsActive = false });

        Assert.True(renamed.IsSuccess, renamed.Message);
        Assert.Equal(("Our branches", false), ((await other.MenuAsync("/admin/branches")).Title, renamed.Data!.IsActive));
        Assert.DoesNotContain("/admin/branches", await other.NavigationAsync("AdminCenter", ["branches.view", "branches.manage"]));
        Assert.Equal((branches.Title, true), ((await first.MenuAsync("/admin/branches")).Title, (await first.MenuAsync("/admin/branches")).IsActive));

        // Someone who still sees the first version cannot overwrite the change.
        var stale = await other.UpdateAsync(Request(branches));
        Assert.Equal(ErrorType.Conflict, stale.Error?.Type);

        var reset = await new ResetMenuCommandHandler(other.Navigation).Handle(new ResetMenuCommand(branches.Id, "test"), CancellationToken.None);
        Assert.True(reset.IsSuccess, reset.Message);
        Assert.Equal((branches.Title, true, false, 2), (reset.Data!.Title, reset.Data.IsActive, reset.Data.IsOverride, reset.Data.OverrideVersion));
    }

    [Fact]
    public async Task A_built_in_menu_keeps_its_page_and_the_permission_of_its_page()
    {
        await MigrateAsync();
        await using var app = await OpenAsync(OtherWorkspace);
        var branches = await app.MenuAsync("/admin/branches");

        Assert.False((await app.UpdateAsync(Request(branches) with { Url = "/admin/menus" })).IsSuccess);
        Assert.False((await new DeleteMenuCommandHandler(app.Unit, app.Navigation, NullLogger<DeleteMenuCommandHandler>.Instance)
            .Handle(new DeleteMenuCommand(branches.Id, "test"), CancellationToken.None)).IsSuccess);

        var saved = await app.UpdateAsync(Request(branches) with { RequiredPermissionKey = "users.view" });
        Assert.True(saved.IsSuccess, saved.Message);
        Assert.DoesNotContain("/admin/branches", await app.NavigationAsync("AdminCenter", ["users.view"]));
        Assert.DoesNotContain("/admin/branches", await app.NavigationAsync("AdminCenter", ["branches.view"]));
        Assert.Contains("/admin/branches", await app.NavigationAsync("AdminCenter", ["branches.view", "users.view"]));
    }

    [Fact]
    public async Task Menus_of_a_module_that_is_off_are_neither_shown_nor_saved()
    {
        await MigrateAsync();
        await using var app = await OpenAsync(OtherWorkspace);
        var employees = await app.MenuAsync("/admin/employees");

        app.Policy.Modules.Remove("hr");

        Assert.DoesNotContain(await app.MenusAsync(), menu => menu.Url == "/admin/employees");
        Assert.DoesNotContain((await app.ChoicesAsync()).MenuRoutes, route => route.Key == "/admin/employees");
        Assert.Equal(ErrorType.NotFound, (await app.UpdateAsync(Request(employees))).Error?.Type);
    }

    [Fact]
    public async Task Two_workspaces_can_add_a_menu_and_a_permission_with_the_same_key()
    {
        await MigrateAsync();

        foreach (var workspace in new[] { FirstWorkspace, OtherWorkspace })
        {
            await using var app = await OpenAsync(workspace);
            var admin = await app.MenuAsync("/admin");
            var menu = await new CreateMenuCommandHandler(app.Unit, app.Navigation, app.Choices, app.Policy, NullLogger<CreateMenuCommandHandler>.Instance)
                .Handle(new CreateMenuCommand(new CreateMenuRequest
                {
                    ParentId = admin.Id, Title = "Quick admin", Url = "/admin", Icon = "Settings", Placement = "Sidebar"
                }, "test"), CancellationToken.None);
            Assert.True(menu.IsSuccess, menu.Message);
            Assert.False(menu.Data!.IsBuiltIn);

            var permission = await new CreatePermissionCommandHandler(
                    app.Unit, app.Policy, app.Choices, Substitute.For<IWorkspaceAdministratorGrants>(), NullLogger<CreatePermissionCommandHandler>.Instance)
                .Handle(new CreatePermissionCommand(new CreatePermissionRequest
                {
                    Context = "Membership", Resource = "members", Action = "retry", Description = "Retry a member import."
                }, "test"), CancellationToken.None);
            Assert.True(permission.IsSuccess, permission.Message);
            Assert.Single(await app.PermissionsAsync(), item => item.Key == "members.retry");
            Assert.Single(await app.MenusAsync(), item => item.Key == "quick-admin");
        }
    }

    [Fact]
    public async Task A_menu_cannot_be_placed_inside_its_own_child()
    {
        await MigrateAsync();
        await using var app = await OpenAsync(OtherWorkspace);
        var menus = await app.MenusAsync();
        var parent = menus.First(menu => menu.Placement == "Sidebar" && menu.ParentId is null && menu.Url != "/dashboard");
        var child = await app.MenuAsync("/dashboard");

        Assert.True((await app.UpdateAsync(Request(child) with { ParentId = parent.Id })).IsSuccess);
        Assert.False((await app.UpdateAsync(Request(parent) with { ParentId = child.Id })).IsSuccess);
        Assert.False((await app.UpdateAsync(Request(parent) with { ParentId = parent.Id })).IsSuccess);
    }

    [Fact]
    public async Task A_workspace_cannot_change_built_in_permissions_or_repeat_built_in_choices()
    {
        await MigrateAsync();
        await using var app = await OpenAsync(OtherWorkspace);
        var view = (await app.PermissionsAsync()).Single(permission => permission.Key == "members.view");

        var deleted = await new DeletePermissionCommandHandler(app.Unit, app.Policy, NullLogger<DeletePermissionCommandHandler>.Instance)
            .Handle(new DeletePermissionCommand(view.Id, "test"), CancellationToken.None);
        Assert.Equal(ErrorType.Forbidden, deleted.Error?.Type);

        async Task<AppResponse<ReferenceCatalogItemResponse>> AddAsync(string catalog, string key, string? parent = null)
            => await new CreateReferenceCatalogItemCommandHandler(app.Unit, app.Choices, NullLogger<CreateReferenceCatalogItemCommandHandler>.Instance)
                .Handle(new CreateReferenceCatalogItemCommand(catalog, new ReferenceCatalogItemRequest { Key = key, Label = key, Description = key, ParentKey = parent }, "test"), CancellationToken.None);

        Assert.Equal(ErrorType.Conflict, (await AddAsync("permission-contexts", "banking")).Error?.Type);
        Assert.True((await AddAsync("permission-resources", "statements", "Banking")).IsSuccess);
        Assert.Contains((await app.ChoicesAsync()).PermissionResources, resource => resource is { Key: "statements", ParentKey: "Banking" });

        await using var first = await OpenAsync(FirstWorkspace);
        Assert.DoesNotContain((await first.ChoicesAsync()).PermissionResources, resource => resource.Key == "statements");
    }

    [Fact]
    public async Task Upgrade_keeps_a_built_in_menu_hidden_that_an_administrator_had_deleted()
    {
        await using (var db = CreateIam(FirstWorkspace))
        {
            await db.GetService<IMigrator>().MigrateAsync("GrantAdministratorsEveryPermission");
            await db.Database.ExecuteSqlRawAsync("""UPDATE "MenuItems" SET "IsDeleted" = TRUE, "IsActive" = FALSE WHERE "Url" = '/admin/branches'""");
        }

        await MigrateAsync();

        await using var app = await OpenAsync(FirstWorkspace);
        Assert.False((await app.MenuAsync("/admin/branches")).IsActive);
        Assert.DoesNotContain("/admin/branches", await app.NavigationAsync("AdminCenter", ["branches.view"]));
    }

    private static UpdateMenuRequest Request(MenuResponse menu) => new()
    {
        Id = menu.Id,
        ParentId = menu.ParentId,
        DepartmentId = menu.DepartmentId,
        Title = menu.Title,
        Description = menu.Description,
        Url = menu.Url,
        Icon = menu.Icon,
        Placement = menu.Placement,
        RequiredPermissionKey = menu.RequiredPermissionKey,
        RequiredModule = menu.RequiredModule,
        DisplayOrder = menu.DisplayOrder,
        IsActive = menu.IsActive,
        ExpectedVersion = menu.OverrideVersion
    };

    private async Task MigrateAsync()
    {
        await using var iam = CreateIam(FirstWorkspace);
        await iam.Database.MigrateAsync();
        await using var plane = CreateControlPlane();
        await plane.Database.MigrateAsync();
    }

    private async Task<string[]> CataloguePermissionsAsync()
    {
        await using var plane = CreateControlPlane();
        return await plane.ModuleCatalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission).Select(entry => entry.Key).ToArrayAsync();
    }

    [SuppressMessage("Reliability", "CA2000", Justification = "The workspace disposes the context.")]
    private async Task<Workspace> OpenAsync(Guid tenantId)
    {
        await using var plane = CreateControlPlane();
        var policy = new FixedModulePolicy(DeployedModuleManifest.Modules);
        policy.Catalogue.AddRange(await plane.ModuleCatalogue.AsNoTracking().ToListAsync());

        return new Workspace(CreateIam(tenantId), policy);
    }

    private ControlPlanePostgreSqlDBContext CreateControlPlane()
        => new(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

    private IamPostgreSqlDBContext CreateIam(Guid tenantId)
        => new(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options, new FixedTenant(tenantId));

    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class Workspace : IAsyncDisposable
    {
        private readonly IamPostgreSqlDBContext _db;

        public Workspace(IamPostgreSqlDBContext db, FixedModulePolicy policy)
        {
            _db = db;
            Policy = policy;
            Unit = Substitute.For<IIamUnitOfWork>();
            Unit.MenuRepository.Returns(new IamMenuRepository(db));
            Unit.NavigationOverrideRepository.Returns(new NavigationOverrideRepository(db));
            Unit.PermissionRepository.Returns(new IamPermissionRepository(db));
            Unit.PermissionContextRepository.Returns(new PermissionContextRepository(db));
            Unit.PermissionResourceRepository.Returns(new PermissionResourceRepository(db));
            Unit.PermissionActionRepository.Returns(new PermissionActionRepository(db));
            Unit.MenuPlacementRepository.Returns(new MenuPlacementRepository(db));
            Unit.MenuIconRepository.Returns(new MenuIconRepository(db));
            Unit.MenuRouteRepository.Returns(new MenuRouteRepository(db));
            Unit.CompleteAsync(Arg.Any<CancellationToken>()).Returns(_ => db.SaveChangesAsync());
            Choices = new WorkspaceReferenceData(Unit, policy);
            Navigation = new EffectiveNavigation(Unit, policy, Choices);
        }

        public FixedModulePolicy Policy { get; }

        public IIamUnitOfWork Unit { get; }

        public WorkspaceReferenceData Choices { get; }

        public EffectiveNavigation Navigation { get; }

        public async Task<IReadOnlyList<MenuResponse>> MenusAsync()
            => (await new SearchMenusQueryHandler(Navigation, NullLogger<SearchMenusQueryHandler>.Instance)
                .Handle(new SearchMenusQuery(new MenuSearchRequest(PageSize: 100), "user"), CancellationToken.None)).Data!.Items;

        public async Task<MenuResponse> MenuAsync(string url) => (await MenusAsync()).Single(menu => menu.IsBuiltIn && menu.Url == url);

        public async Task<IReadOnlyList<string>> NavigationAsync(string placement, string[] permissions)
        {
            var result = await new GetNavigationMenusQueryHandler(Navigation, Policy, NullLogger<GetNavigationMenusQueryHandler>.Instance)
                .Handle(new GetNavigationMenusQuery(placement, permissions, "user"), CancellationToken.None);
            return [.. result.Data!.SelectMany(static menu => menu.Children.Prepend(menu)).Select(static menu => menu.Url)];
        }

        public Task<AppResponse<MenuResponse>> UpdateAsync(UpdateMenuRequest request)
            => new UpdateMenuCommandHandler(Unit, Navigation, Choices, Policy, NullLogger<UpdateMenuCommandHandler>.Instance)
                .Handle(new UpdateMenuCommand(request.Id, request, "test"), CancellationToken.None);

        public async Task<IReadOnlyList<PermissionResponse>> PermissionsAsync()
        {
            var items = new List<PermissionResponse>();
            Guid? cursor = null;
            do
            {
                var page = (await new SearchPermissionsQueryHandler(Unit, Policy, NullLogger<SearchPermissionsQueryHandler>.Instance)
                    .Handle(new SearchPermissionsQuery(new PermissionSearchRequest(Cursor: cursor), "user"), CancellationToken.None)).Data!;
                items.AddRange(page.Items);
                cursor = page.HasNextPage ? page.NextCursor : null;
            }
            while (cursor is not null);

            return items;
        }

        public async Task<IamReferenceDataResponse> ChoicesAsync()
            => (await new GetIamReferenceDataQueryHandler(Choices, Policy, NullLogger<GetIamReferenceDataQueryHandler>.Instance)
                .Handle(new GetIamReferenceDataQuery(), CancellationToken.None)).Data!;

        public ValueTask DisposeAsync() => _db.DisposeAsync();
    }
}
