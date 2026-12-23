using LS.Application.Features.IAM.Permissions.Mappings;
using LS.Domain.Features.ControlPlane.Modules.Entities;

namespace LS.Tests.Unit.Features.IAM;

public class PermissionMappingTests
{
    [Theory]
    [InlineData("transactions.approve", "transactions", "approve")]
    [InlineData("transactions.approve.senior", "transactions", "approve.senior")]
    [InlineData("checkoff.reverse.approve", "checkoff", "reverse.approve")]
    [InlineData("hr.payroll.run", "hr.payroll", "run")]
    public void A_built_in_permission_is_split_into_its_resource_and_action(string key, string resource, string action)
    {
        var entry = new ModuleCatalogueEntry { ModuleKey = "accounting", Key = key, Title = key, CreatedBy = "System" };

        var permission = entry.ToPermissionResponse();

        Assert.Equal((resource, action), (permission.Resource, permission.Action));
    }
}
