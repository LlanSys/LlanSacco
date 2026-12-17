using LS.Application.Features.IAM.Menus;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.SharedKernel.Features.IAM.Menus;

namespace LS.Tests.Unit.Features.IAM;

public sealed class NavigationRulesTests
{
    [Theory]
    [InlineData("/admin/menus", "users.view", false)]
    [InlineData("/admin/access-catalog", "roles.view", false)]
    [InlineData("/admin/menus", "menus.view", true)]
    [InlineData("/admin/iam", "users.view", true)]
    [InlineData("/admin/iam", "roles.view", true)]
    [InlineData("/admin/iam", "roles.manage_permissions", true)]
    [InlineData("/admin/iam", "users.edit", false)]
    [InlineData("/admin/employees", "employees.view", true)]
    [InlineData("/admin/employees", "departments.view", false)]
    [InlineData("/admin/departments", "departments.view", true)]
    [InlineData("/admin/sign-in", "sign_in.view", true)]
    [InlineData("/admin/sign-in", "users.view", false)]
    [InlineData("/admin", "sign_in.view", true)]
    [InlineData("/admin", "employees.view", true)]
    [InlineData("/admin", "control_plane.view_tenants", false)]
    [InlineData("/Admin/Menus/?tab=1", "menus.view", true)]
    [InlineData("/admin", "branches.view", true)]
    [InlineData("/admin/org-settings", "tenant-settings.view", true)]
    [InlineData("/loans/applications", "anything", false)]
    [InlineData("/loans/applications", "applications.view", true)]
    [InlineData("/accounting", "members.view", false)]
    [InlineData("/accounting", "gl-mappings.view", true)]
    [InlineData("/accounting/journal-entry", "transactions.create", false)]
    [InlineData("/banking", "banking-accounts.view", true)]
    [InlineData("/banking", "members.view", false)]
    [InlineData("/hr", "hr.payroll.view", true)]
    [InlineData("/hr", "checkoff.view", false)]
    [InlineData("/checkoff/batches", "checkoff.view", true)]
    [InlineData("/loans", "repayments.create", false)]
    [InlineData("/dashboard", "anything", true)]
    [InlineData("/custom/link", "anything", true)]
    public void Shipped_pages_require_the_permission_that_loads_them(string path, string permission, bool allowed) => Assert.Equal(allowed, PageAccess.CanOpen(path, [permission]));

    [Fact]
    public void A_page_that_needs_several_permissions_opens_only_with_all_of_them()
    {
        Assert.True(PageAccess.CanOpen("/accounting/journal-entry", ["transactions.create", "transactions.view"]));
        Assert.False(PageAccess.CanOpen("/accounting/journal-entry", ["transactions.view"]));
        Assert.Throws<ArgumentException>(() => PageAccess.Policy("/accounting/unknown"));
    }

    [Fact]
    public void A_teller_sees_banking_and_membership_but_no_other_section()
    {
        string[] teller = ["members.view", "banking-accounts.view", "banking-transactions.post", "repayments.create"];
        string[] sections = ["/accounting", "/admin", "/banking", "/hr", "/loans", "/membership"];

        Assert.Equal(["/banking", "/membership"], sections.Where(section => PageAccess.CanOpen(section, teller)));
    }

    [Fact]
    public void A_child_is_hidden_when_any_ancestor_is_not_permitted()
    {
        var root = Menu("root", null);
        var middle = Menu("middle", root.Id);
        var leaf = Menu("leaf", middle.Id);
        var sibling = Menu("sibling", root.Id);

        var visible = NavigationHierarchy.Visible([root, middle, leaf, sibling], menu => menu.Key != "middle");

        Assert.Equal(["root", "sibling"], visible.Select(static menu => menu.Key).Order().ToArray());
    }

    [Fact]
    public void Orphans_and_cycles_are_not_visible()
    {
        var orphan = Menu("orphan", Guid.CreateVersion7());
        var first = Menu("first", null);
        var second = Menu("second", first.Id);
        first.Update(second.Id, null, "first", "first", "", "/first", "icon", "Sidebar", null, null, 1, true, "test");

        var visible = NavigationHierarchy.Visible([orphan, first, second], static _ => true);

        Assert.Empty(visible);
    }

    private static MenuItem Menu(string key, Guid? parentId)
        => MenuItem.Create(parentId, null, key, key, "", "/" + key, "icon", "Sidebar", null, null, 1, "test");
}
