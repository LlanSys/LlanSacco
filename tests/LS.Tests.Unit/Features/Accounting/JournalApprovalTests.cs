using LS.Application.Features.Accounting.Commands;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Accounting;

/// <summary>Whoever prepares a manual journal cannot approve or reject it alone.</summary>
public class JournalApprovalTests
{
    private readonly IAccountingUnitOfWork _uow = Substitute.For<IAccountingUnitOfWork>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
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
        _uow.JournalRepository.FindByIdAsync(_journal.Id, Arg.Any<CancellationToken>()).Returns(_journal);
        _uow.ExecuteInTransactionAsync(Arg.Any<Func<Task<AppResponse<bool>>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<AppResponse<bool>>>>()());
    }

    [Theory]
    [InlineData("accountant")]
    [InlineData("ACCOUNTANT")]
    public async Task The_preparer_cannot_approve_the_journal(string approver)
    {
        _actor.ActorId.Returns(approver);

        var result = await ApproveAsync();

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(JournalStatus.PendingApproval, _journal.Status);
        Assert.Null(_journal.ReviewedBy);
        await _uow.JournalRepository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task The_preparer_cannot_reject_the_journal()
    {
        _actor.ActorId.Returns("accountant");

        var result = await RejectAsync("Wrong account");

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(JournalStatus.PendingApproval, _journal.Status);
        await _uow.DidNotReceiveWithAnyArgs().CompleteAsync(default);
    }

    [Fact]
    public async Task An_independent_approver_posts_the_journal()
    {
        _actor.ActorId.Returns("finance-manager");

        var result = await ApproveAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(JournalStatus.Posted, _journal.Status);
        Assert.Equal("finance-manager", _journal.ReviewedBy);
        Assert.NotNull(_journal.ReviewedAt);
        await _uow.LedgerLockRepository.Received(1).HoldForPostingAsync(Arg.Any<CancellationToken>());
        await _uow.JournalRepository.Received(1).UpdateAsync(_journal, Arg.Any<CancellationToken>());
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
        Assert.Equal(posted ? JournalStatus.Posted : JournalStatus.PendingApproval, _journal.Status);

        if (!posted)
        {
            Assert.Equal(ErrorType.BusinessRule, result.Error?.Type);
            Assert.Contains("locked", result.Error!.Message, StringComparison.Ordinal);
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
        Assert.Equal(status, _journal.Status);
    }

    [Fact]
    public async Task An_independent_reviewer_rejects_the_journal_with_a_reason()
    {
        _actor.ActorId.Returns("finance-manager");

        var result = await RejectAsync("  Posted to the wrong expense account.  ");

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(JournalStatus.Rejected, _journal.Status);
        Assert.Equal("finance-manager", _journal.ReviewedBy);
        Assert.Equal("Posted to the wrong expense account.", _journal.RejectionReason);
        await _uow.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    private Task<AppResponse<bool>> ApproveAsync() =>
        new ApproveJournalCommandHandler(_uow, _actor, TimeProvider.System)
            .Handle(new ApproveJournalCommand(_journal.Id), CancellationToken.None);

    private Task<AppResponse<bool>> RejectAsync(string reason) =>
        new RejectJournalCommandHandler(_uow, _actor, TimeProvider.System)
            .Handle(new RejectJournalCommand(_journal.Id, reason), CancellationToken.None);
}
