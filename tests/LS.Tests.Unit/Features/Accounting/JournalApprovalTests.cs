using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Accounting;

/// <summary>Whoever prepares a manual journal cannot approve or reject it alone.</summary>
public class JournalApprovalTests
{
    private readonly IAccountingUnitOfWork _uow = Substitute.For<IAccountingUnitOfWork>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
    private readonly IBranchDirectory _branches = Substitute.For<IBranchDirectory>();
    private readonly IActorPermissions _permissions = Substitute.For<IActorPermissions>();
    private readonly Guid _branchId = Guid.CreateVersion7();
    private readonly Journal _journal;

    public JournalApprovalTests()
    {
        _journal = Journal.Create(
            Guid.CreateVersion7(),
            "JV-001",
            "Accrued audit fee",
            new DateTimeOffset(2026, 3, 31, 9, 0, 0, TimeSpan.Zero),
            "accountant");

        _journal.Status = JournalStatus.PendingApproval;
        _journal.RequiredApprovals = 1;
        _journal.RequiredSeniorApprovals = 0;
        _journal.Lines =
        [
            JournalLine.Create(_journal.TenantId, _journal.Id, Guid.CreateVersion7(), null, 250, 0, "accountant", _branchId),
            JournalLine.Create(_journal.TenantId, _journal.Id, Guid.CreateVersion7(), null, 0, 250, "accountant")
        ];

        _uow.JournalRepository.HoldForApprovalAsync(_journal.Id, Arg.Any<CancellationToken>()).Returns(_journal);
        _uow.JournalRepository
            .TryReviewAsync(default, default, default!, default, default, default)
            .ReturnsForAnyArgs(true);

        _uow.ExecuteInTransactionAsync(Arg.Any<Func<Task<AppResponse<bool>>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<AppResponse<bool>>>>()());

        _uow.ExecuteInTransactionAsync(Arg.Any<Func<Task<AppResponse<JournalApprovalProgressResponse>>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<AppResponse<JournalApprovalProgressResponse>>>>()());

        _uow.JournalApprovalPolicyRepository.ListVersionsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _branches.GetUserBranchesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);

        _branches.FindUnusableAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    [Fact]
    public async Task A_journal_whose_branch_was_deactivated_while_pending_is_not_posted()
    {
        _actor.ActorId.Returns("finance-manager");
        _branches.FindUnusableAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_branchId]);

        var result = await ApproveAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.BusinessRule, result.Error?.Type);
        await _uow.JournalRepository.DidNotReceiveWithAnyArgs()
            .TryReviewAsync(default, default, default!, default, default, default);
    }

    [Theory]
    [InlineData("accountant")]
    [InlineData("ACCOUNTANT")]
    public async Task The_preparer_cannot_approve_the_journal(string approver)
    {
        _actor.ActorId.Returns(approver);

        var result = await ApproveAsync();

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        await AssertNotReviewedAsync();
    }

    [Fact]
    public async Task The_preparer_cannot_reject_the_journal()
    {
        _actor.ActorId.Returns("accountant");

        var result = await RejectAsync("Wrong account");

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        await AssertNotReviewedAsync();
    }

    [Fact]
    public async Task An_independent_approver_posts_the_journal()
    {
        _actor.ActorId.Returns("finance-manager");

        var result = await ApproveAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
        await _uow.LedgerLockRepository.Received(1).HoldForPostingAsync(Arg.Any<CancellationToken>());
        await _uow.JournalRepository.Received(1).TryReviewAsync(
            _journal.Id, JournalStatus.Posted, "finance-manager", Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("2026-03-31", false)] // the journal's own day
    [InlineData("2026-03-30", true)]
    public async Task Approval_is_refused_once_the_books_are_locked_on_the_journal_date(string lockedThrough, bool posted)
    {
        _actor.ActorId.Returns("finance-manager");
        _uow.LedgerLockRepository.GetLockedThroughAsync(Arg.Any<CancellationToken>())
            .Returns(DateOnly.Parse(lockedThrough, System.Globalization.CultureInfo.InvariantCulture));

        var result = await ApproveAsync();

        Assert.Equal(posted, result.IsSuccess);

        if (!posted)
        {
            Assert.Equal(ErrorType.BusinessRule, result.Error?.Type);
            Assert.Contains("locked", result.Error!.Message, StringComparison.Ordinal);
            await AssertNotReviewedAsync();
        }
    }

    [Theory]
    [InlineData(JournalStatus.Posted)]
    [InlineData(JournalStatus.Rejected)]
    public async Task Only_a_journal_awaiting_approval_can_be_reviewed(JournalStatus status)
    {
        _actor.ActorId.Returns("finance-manager");
        _journal.Status = status;

        Assert.Equal(ErrorType.Conflict, (await ApproveAsync()).Error?.Type);
        Assert.Equal(ErrorType.Conflict, (await RejectAsync("Duplicate")).Error?.Type);
        await AssertNotReviewedAsync();
    }

    [Fact]
    public async Task A_review_that_loses_to_another_reviewer_is_a_conflict()
    {
        _actor.ActorId.Returns("finance-manager");
        _uow.JournalRepository
            .TryReviewAsync(default, default, default!, default, default, default)
            .ReturnsForAnyArgs(false);

        Assert.Equal(ErrorType.Conflict, (await ApproveAsync()).Error?.Type);
        Assert.Equal(ErrorType.Conflict, (await RejectAsync("Duplicate")).Error?.Type);
    }

    [Fact]
    public async Task An_independent_reviewer_rejects_the_journal_with_a_reason()
    {
        _actor.ActorId.Returns("finance-manager");

        var result = await RejectAsync("  Posted to the wrong expense account.  ");

        Assert.True(result.IsSuccess, result.Error?.Message);
        await _uow.JournalRepository.Received(1).TryReviewAsync(
            _journal.Id,
            JournalStatus.Rejected,
            "finance-manager",
            Arg.Any<DateTimeOffset>(),
            "Posted to the wrong expense account.",
            Arg.Any<CancellationToken>());
    }

    private Task AssertNotReviewedAsync() =>
        _uow.JournalRepository.DidNotReceiveWithAnyArgs().TryReviewAsync(default, default, default!, default, default, default);

    private Task<AppResponse<JournalApprovalProgressResponse>> ApproveAsync() =>
        new ApproveJournalCommandHandler(_uow, _actor, _branches, _permissions, TimeProvider.System)
            .Handle(new ApproveJournalCommand(_journal.Id), CancellationToken.None);

    private Task<AppResponse<bool>> RejectAsync(string reason) =>
        new RejectJournalCommandHandler(_uow, _actor, _branches, _permissions, TimeProvider.System)
            .Handle(new RejectJournalCommand(_journal.Id, reason), CancellationToken.None);
}
