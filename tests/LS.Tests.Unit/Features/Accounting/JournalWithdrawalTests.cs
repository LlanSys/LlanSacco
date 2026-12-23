using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.Validators;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Accounting;

/// <summary>Only its preparer can recall a journal, only before it is reviewed, and always with a reason.</summary>
public class JournalWithdrawalTests
{
    private readonly IAccountingUnitOfWork _uow = Substitute.For<IAccountingUnitOfWork>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
    private readonly Journal _journal;

    public JournalWithdrawalTests()
    {
        _journal = Journal.Create(
            Guid.CreateVersion7(),
            "JV-001",
            "Accrued audit fee",
            new DateTimeOffset(2026, 3, 31, 9, 0, 0, TimeSpan.Zero),
            "accountant");

        _journal.Status = JournalStatus.PendingApproval;
        _uow.JournalRepository.FindByIdAsync(_journal.Id, Arg.Any<CancellationToken>()).Returns(_journal);
        _uow.JournalRepository.TryWithdrawAsync(default, default!, default, default!, default).ReturnsForAnyArgs(true);
        _uow.ExecuteInTransactionAsync(Arg.Any<Func<Task<AppResponse<bool>>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<AppResponse<bool>>>>()());
    }

    [Theory]
    [InlineData("accountant")]
    [InlineData("ACCOUNTANT")]
    public async Task The_preparer_withdraws_the_journal_with_a_trimmed_reason(string actor)
    {
        _actor.ActorId.Returns(actor);

        var result = await WithdrawAsync("  Wrong account.  ");

        Assert.True(result.IsSuccess, result.Error?.Message);
        await _uow.JournalRepository.Received(1).TryWithdrawAsync(
            _journal.Id, actor, Arg.Any<DateTimeOffset>(), "Wrong account.", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nobody_else_can_withdraw_the_journal()
    {
        _actor.ActorId.Returns("finance-manager");

        Assert.Equal(ErrorType.Forbidden, (await WithdrawAsync("Not mine")).Error?.Type);
        await AssertNotWithdrawnAsync();
    }

    [Theory]
    [InlineData(JournalStatus.Posted)]
    [InlineData(JournalStatus.Rejected)]
    [InlineData(JournalStatus.Withdrawn)]
    public async Task Only_a_journal_awaiting_approval_can_be_withdrawn(JournalStatus status)
    {
        _actor.ActorId.Returns("accountant");
        _journal.Status = status;

        Assert.Equal(ErrorType.Conflict, (await WithdrawAsync("Too late")).Error?.Type);
        await AssertNotWithdrawnAsync();
    }

    [Fact]
    public async Task A_withdrawal_that_loses_to_a_review_is_a_conflict()
    {
        _actor.ActorId.Returns("accountant");
        _uow.JournalRepository.TryWithdrawAsync(default, default!, default, default!, default).ReturnsForAnyArgs(false);

        Assert.Equal(ErrorType.Conflict, (await WithdrawAsync("Wrong account")).Error?.Type);
    }

    [Fact]
    public async Task An_unknown_journal_is_not_found()
    {
        _actor.ActorId.Returns("accountant");
        _uow.JournalRepository.FindByIdAsync(_journal.Id, Arg.Any<CancellationToken>()).Returns((Journal?)null);

        Assert.Equal(ErrorType.NotFound, (await WithdrawAsync("Wrong account")).Error?.Type);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void The_reason_is_required_and_has_at_most_500_characters(int length, bool valid)
    {
        var command = new WithdrawJournalCommand(_journal.Id, new string('x', length));

        Assert.Equal(valid, new WithdrawJournalCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void A_blank_reason_is_refused() =>
        Assert.False(new WithdrawJournalCommandValidator().Validate(new WithdrawJournalCommand(_journal.Id, "   ")).IsValid);

    private Task AssertNotWithdrawnAsync() =>
        _uow.JournalRepository.DidNotReceiveWithAnyArgs().TryWithdrawAsync(default, default!, default, default!, default);

    private Task<AppResponse<bool>> WithdrawAsync(string reason) =>
        new WithdrawJournalCommandHandler(_uow, _actor, TimeProvider.System)
            .Handle(new WithdrawJournalCommand(_journal.Id, reason), CancellationToken.None);
}
