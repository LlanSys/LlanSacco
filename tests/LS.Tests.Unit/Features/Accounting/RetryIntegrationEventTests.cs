using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Loans.IntegrationEvents;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using System.Text.Json;

namespace LS.Tests.Unit.Features.Accounting;

public class RetryIntegrationEventTests
{
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly IAccountingUnitOfWork _uow = Substitute.For<IAccountingUnitOfWork>();
    private readonly IContextEventPublisher<IAccountingUnitOfWork> _publisher = Substitute.For<IContextEventPublisher<IAccountingUnitOfWork>>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();

    public RetryIntegrationEventTests() => _actor.ActorId.Returns("finance-user");

    [Theory]
    [InlineData(AccountingIntegrationStatuses.Failed)]
    [InlineData(AccountingIntegrationStatuses.PendingRetry)]
    public async Task Failed_event_with_product_is_republished_and_marked_retrying(string status)
    {
        var loanId = Guid.CreateVersion7();
        var error = Error(new LoanDisbursedIntegrationEvent(_tenantId, loanId, Guid.CreateVersion7(), 4000, 0, "LN-1", "x", LoanProductId: Guid.CreateVersion7()) { EventId = loanId }, status);

        var result = await Handle(error);

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountingIntegrationStatuses.Retrying, error.Status);
        Assert.Equal(loanId, error.SourceEventId);
        await _publisher.Received(1).PublishAsync(Arg.Is<LoanDisbursedIntegrationEvent>(e => e.EventId == loanId), Arg.Any<CancellationToken>());
        await _publisher.DidNotReceive().PublishAsync(Arg.Any<LedgerEventReissueRequestedIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Loan_event_saved_without_a_product_asks_loans_to_reissue_it()
    {
        var repaymentId = Guid.CreateVersion7();
        var error = Error(new LoanRepaymentIntegrationEvent(_tenantId, Guid.CreateVersion7(), repaymentId, 1000, 1000, 0, 0, 0, "RCP-1", "x") { EventId = repaymentId });

        var result = await Handle(error);

        Assert.True(result.IsSuccess);
        Assert.Equal(AccountingIntegrationStatuses.Retrying, error.Status);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<LedgerEventReissueRequestedIntegrationEvent>(r => r.TenantId == _tenantId && r.SourceEventId == repaymentId
                && r.EventType == nameof(LoanRepaymentIntegrationEvent) && r.RequestedBy == "finance-user"),
            Arg.Any<CancellationToken>());

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<LoanRepaymentIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resolved_or_recently_retried_events_are_not_sent_again()
    {
        var resolved = Error(Recovery(), AccountingIntegrationStatuses.Resolved);
        var inFlight = Error(Recovery(), AccountingIntegrationStatuses.Retrying);
        inFlight.UpdatedAt = DateTimeOffset.UtcNow;

        Assert.False((await Handle(resolved)).IsSuccess);
        Assert.False((await Handle(inFlight)).IsSuccess);
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync<object>(default!, default);
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_stale_retry_whose_outcome_never_arrived_can_be_sent_again()
    {
        var stale = Error(Recovery(), AccountingIntegrationStatuses.Retrying);
        stale.UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-10);

        Assert.True((await Handle(stale)).IsSuccess);
        await _publisher.Received(1).PublishAsync(Arg.Any<GuarantorRecoveryCompletedIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failed_publish_commits_nothing()
    {
        var error = Error(Recovery());
        _publisher.PublishAsync(Arg.Any<GuarantorRecoveryCompletedIntegrationEvent>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("outbox unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Handle(error));

        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Status_change_and_message_commit_together()
    {
        var error = Error(Recovery());

        await Handle(error);

        Received.InOrder(() =>
        {
            _uow.AccountingIntegrationErrorRepository.UpdateAsync(error, Arg.Any<CancellationToken>());
            _publisher.PublishAsync(Arg.Any<GuarantorRecoveryCompletedIntegrationEvent>(), Arg.Any<CancellationToken>());
            _uow.CompleteAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task A_failed_journal_request_is_sent_again()
    {
        var sourceId = Guid.CreateVersion7();
        var error = Error(new JournalPostingRequestedIntegrationEvent(
            _tenantId,
            sourceId,
            "SAV-1",
            "Savings deposit",
            [new JournalPostingLine(LedgerAccountSubjects.SavingsProduct, sourceId, "2010", 0, 100, "Added")]));

        Assert.True((await Handle(error)).IsSuccess);
        Assert.Equal(sourceId, error.SourceEventId);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<JournalPostingRequestedIntegrationEvent>(e => e.Reference == "SAV-1" && e.Lines.Single().Credit == 100),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_event_types_are_refused()
    {
        var error = Error(Recovery());
        error.EventType = "SomethingElseIntegrationEvent";

        Assert.False((await Handle(error)).IsSuccess);
        Assert.Equal(AccountingIntegrationStatuses.Failed, error.Status);
    }

    private GuarantorRecoveryCompletedIntegrationEvent Recovery()
    {
        var id = Guid.CreateVersion7();
        return new GuarantorRecoveryCompletedIntegrationEvent(_tenantId, Guid.CreateVersion7(), id, 2000, "GR-" + id.ToString("N"), "x") { EventId = id };
    }

    private AccountingIntegrationError Error<TEvent>(TEvent evt, string status = AccountingIntegrationStatuses.Failed) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = _tenantId,
        EventType = typeof(TEvent).Name,
        EventPayload = JsonSerializer.Serialize(evt),
        ErrorMessage = "The product ledger account is missing.",
        Status = status,
        CreatedBy = "System",
        CreatedAt = DateTimeOffset.UtcNow.AddHours(-1)
    };

    private Task<LS.SharedKernel.Dtos.Common.AppResponse<bool>> Handle(AccountingIntegrationError error)
    {
        _uow.AccountingIntegrationErrorRepository.FindByIdAsync(error.Id, Arg.Any<CancellationToken>()).Returns(error);
        return new RetryIntegrationEventCommandHandler(_uow, _publisher, _actor, NullLogger<RetryIntegrationEventCommandHandler>.Instance)
            .Handle(new RetryIntegrationEventCommand(error.Id), CancellationToken.None);
    }
}
