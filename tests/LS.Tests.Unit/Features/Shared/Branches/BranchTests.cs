using LS.Domain.Features.Shared.Branches.Entities;

namespace LS.Tests.Unit.Features.Shared.Branches;

public class BranchTests
{
    private static readonly Guid Tenant = Guid.CreateVersion7();

    [Fact]
    public void Codes_are_trimmed_and_upper_cased()
    {
        var branch = Branch.Create(Tenant, "  nrb-01 ", " Nairobi CBD ", isHeadOffice: false, "admin");

        Assert.Equal("NRB-01", branch.Code);
        Assert.Equal("Nairobi CBD", branch.Name);
        Assert.True(branch.IsActive);
    }

    [Fact]
    public void The_head_office_cannot_be_deactivated()
    {
        var headOffice = Branch.Create(Tenant, Branch.HeadOfficeCode, Branch.HeadOfficeName, isHeadOffice: true, "system");

        Assert.Throws<InvalidOperationException>(() => headOffice.Deactivate("admin"));
        Assert.True(headOffice.IsActive);
    }

    [Fact]
    public void An_inactive_branch_cannot_become_the_head_office()
    {
        var branch = Branch.Create(Tenant, "KSM", "Kisumu", isHeadOffice: false, "admin");
        branch.Deactivate("admin");

        Assert.Throws<InvalidOperationException>(() => branch.MakeHeadOffice("admin"));
        Assert.False(branch.IsHeadOffice);
    }

    [Fact]
    public void Removing_an_assignment_clears_its_primary_flag()
    {
        var assignment = StaffBranchAssignment.Create(Tenant, "teller", Guid.CreateVersion7(), isPrimary: true, "admin");

        assignment.MarkAsDeleted("admin");

        Assert.True(assignment.IsDeleted);
        Assert.False(assignment.IsPrimary);
        Assert.Equal("admin", assignment.DeletedBy);
    }
}
