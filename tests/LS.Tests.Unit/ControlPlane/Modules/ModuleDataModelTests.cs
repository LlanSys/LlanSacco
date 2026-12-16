using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.Domain.Features.IAM.Users.Entities;

namespace LS.Tests.Unit.ControlPlane.Modules;

public sealed class ModuleDataModelTests
{
    [Theory]
    [InlineData("Core")]
    [InlineData(" IAM ")]
    public void Essential_modules_cannot_be_disabled_or_retired(string key)
    {
        var module = NewModule(key);

        Assert.True(module.IsEssential);
        Assert.False(module.ChangeAvailability(DateTimeOffset.UnixEpoch, active: false, retire: false, "vendor"));
        Assert.False(module.ChangeAvailability(DateTimeOffset.UnixEpoch, active: true, retire: true, "vendor"));
        Assert.True(module.IsActive);
        Assert.False(module.IsRetired);
        Assert.Null(module.UpdatedBy);
    }

    [Fact]
    public void Disabling_is_reversible_but_retirement_is_final()
    {
        var module = NewModule("loans");

        Assert.True(module.ChangeAvailability(DateTimeOffset.UnixEpoch, active: false, retire: false, "vendor"));
        Assert.False(module.IsActive);
        Assert.True(module.ChangeAvailability(DateTimeOffset.UnixEpoch, active: true, retire: false, "vendor"));
        Assert.True(module.IsActive);
        Assert.True(module.ChangeAvailability(DateTimeOffset.UnixEpoch, active: true, retire: true, "vendor"));
        Assert.True(module.IsRetired);
        Assert.False(module.IsActive);
        Assert.False(module.ChangeAvailability(DateTimeOffset.UnixEpoch, active: true, retire: false, "vendor"));
        Assert.False(module.IsActive);
    }

    [Fact]
    public void Control_plane_module_entities_store_their_keys_trimmed_and_lowercase()
    {
        var module = NewModule(" Loans ");
        module.DependencyKeys = [" Banking", "Membership"];
        var entry = new ModuleCatalogueEntry
        {
            ModuleKey = "Loans",
            Key = " Loans.Applications ",
            Title = "Loan Applications",
            ParentKey = "Loans.Home",
            FeatureFlag = " ",
            PermissionKeys = ["Loans.View ", "loans.view", " "],
            OptionalPermissionKeys = [" Members.View"],
            RoleNames = ["Loan Officer"],
            CreatedBy = "vendor"
        };
        var flag = new ModuleFeatureFlag { ModuleKey = "LOANS", Key = " Quick-Apply ", Name = "Quick apply", CreatedBy = "vendor" };

        Assert.Equal("loans", module.Key);
        Assert.Equal(["banking", "membership"], module.DependencyKeys);
        Assert.Equal("loans", entry.ModuleKey);
        Assert.Equal("loans.applications", entry.Key);
        Assert.Equal("loans.home", entry.ParentKey);
        Assert.Null(entry.FeatureFlag);
        Assert.Equal(["loans.view"], entry.PermissionKeys);
        Assert.Equal(["members.view"], entry.OptionalPermissionKeys);
        Assert.Equal(["Loan Officer"], entry.RoleNames);
        Assert.Equal("Loan Applications", entry.Title);
        Assert.Equal("loans", flag.ModuleKey);
        Assert.Equal("quick-apply", flag.Key);
    }

    [Fact]
    public void Iam_module_fields_store_their_keys_trimmed_and_lowercase()
    {
        var permission = Permission.Create(null, "Loans", "loans", "view", "View loans", "fixture");
        Assert.Null(permission.ModuleKey);
        permission.SetModule(" Loans ");
        Assert.Equal("loans", permission.ModuleKey);
        permission.SetModule(null);
        Assert.Null(permission.ModuleKey);

        var role = new AppRole { ModuleKey = "Loans", TemplateKey = " Loan-Officer ", PendingOptionalPermissionKeys = ["Members.View "] };
        Assert.Equal("loans", role.ModuleKey);
        Assert.Equal("loan-officer", role.TemplateKey);
        Assert.Equal(0, role.TemplateVersion);
        Assert.Equal(["members.view"], role.PendingOptionalPermissionKeys);

        var page = new NavigationOverride { PageKey = " Loans.Home", Title = "Loans", PermissionKeys = ["Loans.View"], CreatedBy = "fixture" };
        Assert.Equal("loans.home", page.PageKey);
        Assert.Equal(["loans.view"], page.PermissionKeys);
    }

    private static ModuleDefinition NewModule(string key) => new() { Key = key, Name = "Module", CreatedBy = "vendor" };
}
