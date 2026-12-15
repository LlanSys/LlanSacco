using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Commands;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Shared.Branches;

/// <summary>Branch scope decides which journals someone may approve, so nobody sets their own branches.</summary>
public class StaffBranchAssignmentGuardTests
{
    private readonly IStaffUserDirectory _staff = Substitute.For<IStaffUserDirectory>();

    public StaffBranchAssignmentGuardTests()
    {
        _staff.IsStaffUserAsync(default!, default).ReturnsForAnyArgs(true);
    }

    [Theory]
    [InlineData("branch-admin")]
    [InlineData("BRANCH-ADMIN")]
    public async Task Staff_cannot_change_their_own_branches(string userId)
    {
        var refusal = await StaffAssignmentGuard.CheckAsync(_staff, userId, "branch-admin", CancellationToken.None);

        Assert.Equal(ErrorType.Forbidden, refusal?.Type);
        await _staff.DidNotReceiveWithAnyArgs().IsStaffUserAsync(default!, default);
    }

    [Fact]
    public async Task Only_staff_accounts_of_the_workspace_can_be_assigned()
    {
        _staff.IsStaffUserAsync("member-account", Arg.Any<CancellationToken>()).Returns(false);

        var refusal = await StaffAssignmentGuard.CheckAsync(_staff, "member-account", "branch-admin", CancellationToken.None);

        Assert.Equal(ErrorType.NotFound, refusal?.Type);
    }

    [Fact]
    public async Task Another_staff_user_can_be_assigned() => Assert.Null(await StaffAssignmentGuard.CheckAsync(_staff, "teller", "branch-admin", CancellationToken.None));
}
