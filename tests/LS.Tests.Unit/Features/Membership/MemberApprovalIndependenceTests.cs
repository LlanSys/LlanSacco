using LS.Application.Features.Membership.Commands;
using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Features.Membership.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Membership.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Membership;

public sealed class MemberApprovalIndependenceTests
{
    private readonly IMembershipUnitOfWork _uow = Substitute.For<IMembershipUnitOfWork>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
    private readonly Member _member = Member.Create(
        Guid.CreateVersion7(), "M-1", "Ada", "Achieng", "ada@jamii.example", "+254700000001", "ID1", new DateOnly(1990, 1, 1), default, "registrar");

    public MemberApprovalIndependenceTests()
    {
        _member.Status = MemberStatus.PendingApproval;
        _member.KycStatus = KycStatus.Verified;
        _uow.MemberRepository.FindByIdAsync(_member.Id, Arg.Any<CancellationToken>()).Returns(_member);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Whoever_registered_the_member_can_neither_approve_nor_reject_them(bool approve)
    {
        _actor.ActorId.Returns("registrar");

        var result = await DecideAsync(approve);

        Assert.Equal(ErrorType.BusinessRule, result.Error?.Type);
        Assert.Equal(MemberStatus.PendingApproval, _member.Status);
        await _uow.DidNotReceiveWithAnyArgs().CompleteAsync(default);
    }

    [Theory]
    [InlineData(true, MemberStatus.Active)]
    [InlineData(false, MemberStatus.Rejected)]
    public async Task Another_officer_decides(bool approve, MemberStatus expected)
    {
        _actor.ActorId.Returns("compliance-officer");

        Assert.True((await DecideAsync(approve)).IsSuccess);
        Assert.Equal(expected, _member.Status);
    }

    private Task<AppResponse<bool>> DecideAsync(bool approve) => approve
        ? new ApproveMemberCommandHandler(_uow, _actor).Handle(new ApproveMemberCommand(new(_member.Id, "Checked")), CancellationToken.None)
        : new RejectMemberCommandHandler(_uow, _actor).Handle(new RejectMemberCommand(new(_member.Id, "Incomplete")), CancellationToken.None);
}
