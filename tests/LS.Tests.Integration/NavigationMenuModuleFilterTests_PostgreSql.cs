using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.IAM.Menus;
using LS.Application.Features.IAM.Menus.Queries;
using LS.Application.Features.IAM.ReferenceData;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Menus.Repositories;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace LS.Tests.Integration;

/// <summary>
/// Menus a workspace added itself are shown only while the module they require is enabled, whatever case either is
/// written in, and only to people who may open them.
/// </summary>
public sealed class NavigationMenuModuleFilterTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class TestActor : ICurrentActorProvider
    {
        public string ActorId => "TestActor";
    }

    private static FixedModulePolicy Modules(params string[] modules)
        => new(modules, ("loans.view", "loans"), ("employees.view", "hr"));

    private static EffectiveNavigation Navigation(IamDBContext context, FixedModulePolicy policy)
    {
        var unitOfWork = Substitute.For<IIamUnitOfWork>();
        unitOfWork.MenuRepository.Returns(new IamMenuRepository(context));
        unitOfWork.NavigationOverrideRepository.Returns(new NavigationOverrideRepository(context));

        return new EffectiveNavigation(unitOfWork, policy, Substitute.For<IWorkspaceReferenceData>());
    }

    [Fact]
    public async Task Navigation_matches_required_modules_case_insensitively()
    {
        var tenantId = Guid.CreateVersion7();
        var options = new DbContextOptionsBuilder<IamDBContext>().UseNpgsql(fixture.GetConnectionString()).Options;
        await using var context = new IamDBContext(options, new FixedTenant(tenantId), new TestActor());
        await context.Database.EnsureCreatedAsync();

        var placement = $"sidebar-{tenantId:N}";
        context.MenuItems.AddRange(
            MenuItem.Create(null, null, $"lower-{tenantId:N}", "Lower", "", "/lower", "icon", placement, null, "core", 1, "test"),
            MenuItem.Create(null, null, $"upper-{tenantId:N}", "Upper", "", "/upper", "icon", placement, null, "CORE", 2, "test"),
            MenuItem.Create(null, null, $"other-{tenantId:N}", "Other", "", "/other", "icon", placement, null, "payroll", 3, "test"),
            MenuItem.Create(null, null, $"open-{tenantId:N}", "Open", "", "/open", "icon", placement, null, null, 4, "test"));
        await context.SaveChangesAsync();

        var handler = new GetNavigationMenusQueryHandler(
            Navigation(context, Modules("Core")), Modules("Core"), NullLogger<GetNavigationMenusQueryHandler>.Instance);

        var result = await handler.Handle(new GetNavigationMenusQuery(placement, [], "user"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var keys = result.Data!.Select(static menu => menu.Key).ToList();
        Assert.Equal([$"lower-{tenantId:N}", $"upper-{tenantId:N}", $"open-{tenantId:N}"], keys);
    }

    [Fact]
    public async Task Navigation_hides_children_of_hidden_parents_and_enforces_admin_page_floors()
    {
        var tenantId = Guid.CreateVersion7();
        var options = new DbContextOptionsBuilder<IamDBContext>().UseNpgsql(fixture.GetConnectionString()).Options;
        await using var context = new IamDBContext(options, new FixedTenant(tenantId), new TestActor());
        await context.Database.EnsureCreatedAsync();

        var placement = $"sidebar-{tenantId:N}";
        var lockedParent = MenuItem.Create(null, null, $"locked-{tenantId:N}", "Locked", "", "/locked", "icon", placement, "loans.view", null, 1, "test");
        var admin = MenuItem.Create(null, null, $"admin-{tenantId:N}", "Admin", "", "/admin", "icon", placement, null, null, 2, "test");
        var open = MenuItem.Create(null, null, $"open-{tenantId:N}", "Open", "", "/open", "icon", placement, null, null, 3, "test");
        context.MenuItems.AddRange(lockedParent, admin, open);
        await context.SaveChangesAsync();
        context.MenuItems.Add(MenuItem.Create(lockedParent.Id, null, $"child-{tenantId:N}", "Child", "", "/locked/child", "icon", placement, null, null, 1, "test"));
        await context.SaveChangesAsync();

        var handler = new GetNavigationMenusQueryHandler(
            Navigation(context, Modules("core", "hr", "loans")), Modules("core", "hr", "loans"), NullLogger<GetNavigationMenusQueryHandler>.Instance);
        var coreOnly = new GetNavigationMenusQueryHandler(
            Navigation(context, Modules("core")), Modules("core"), NullLogger<GetNavigationMenusQueryHandler>.Instance);

        async Task<string[]> TopLevelAsync(GetNavigationMenusQueryHandler reader, params string[] permissions)
        {
            var result = await reader.Handle(new GetNavigationMenusQuery(placement, permissions, "user"), CancellationToken.None);
            Assert.True(result.IsSuccess);
            return result.Data!.Select(static menu => menu.Key).ToArray();
        }

        // No loans.view: the locked parent and its child are hidden. No admin read permission: /admin is hidden.
        Assert.Equal([$"open-{tenantId:N}"], await TopLevelAsync(handler));

        // An admin read permission opens /admin.
        Assert.Equal([$"admin-{tenantId:N}", $"open-{tenantId:N}"], await TopLevelAsync(handler, "employees.view"));

        // The same permissions open nothing while their modules are off.
        Assert.Equal([$"open-{tenantId:N}"], await TopLevelAsync(coreOnly, "employees.view", "loans.view"));

        // Someone who holds everything needed sees every menu, with the child under its parent.
        var all = await handler.Handle(new GetNavigationMenusQuery(placement, ["employees.view", "loans.view"], "user"), CancellationToken.None);
        Assert.Equal([$"locked-{tenantId:N}", $"admin-{tenantId:N}", $"open-{tenantId:N}"], all.Data!.Select(static menu => menu.Key).ToArray());
        Assert.Equal($"child-{tenantId:N}", Assert.Single(all.Data![0].Children).Key);
    }
}
