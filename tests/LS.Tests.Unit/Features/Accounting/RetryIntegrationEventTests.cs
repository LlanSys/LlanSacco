using LS.Application.Features.Banking.Ledger;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Loans;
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
    public async Task A_failed_journal_request_is_sent_again_and_marked_retrying(string status)
    {
        var journal = Journal();
        var error = Error(journal, status);

        Assert.True((await Handle(error)).IsSuccess);
        Assert.Equal(AccountingIntegrationStatuses.Retrying, error.Status);
        Assert.Equal(journal.SourceId, error.SourceEventId);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<JournalPostingRequestedIntegrationEvent>(e => e.Reference == "SAV-1" && e.Lines.Single().Credit == 100),
            Arg.Any<CancellationToken>());

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<LedgerEventReissueRequestedIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(LoanLedgerEvents.Disbursed)]
    [InlineData(LoanLedgerEvents.Repaid)]
    [InlineData(LoanLedgerEvents.Recovered)]
    public async Task An_older_loan_event_is_rebuilt_by_loans(string eventType)
    {
        var sourceId = Guid.CreateVersion7();
        var error = Error(Journal());
        error.EventType = eventType;

        Assert.False((await Handle(error)).IsSuccess); // nothing says which loan it was
        error.SourceEventId = sourceId;

        Assert.True((await Handle(error)).IsSuccess);
        Assert.Equal(AccountingIntegrationStatuses.Retrying, error.Status);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<LedgerEventReissueRequestedIntegrationEvent>(r => r.TenantId == _tenantId && r.SourceEventId == sourceId
                && r.EventType == eventType && r.RequestedBy == "finance-user"),
            Arg.Any<CancellationToken>());

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<JournalPostingRequestedIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resolved_or_recently_retried_events_are_not_sent_again()
    {
        var resolved = Error(Journal(), AccountingIntegrationStatuses.Resolved);
        var inFlight = Error(Journal(), AccountingIntegrationStatuses.Retrying);
        inFlight.UpdatedAt = DateTimeOffset.UtcNow;

        Assert.False((await Handle(resolved)).IsSuccess);
        Assert.False((await Handle(inFlight)).IsSuccess);
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync<object>(default!, default);
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_stale_retry_whose_outcome_never_arrived_can_be_sent_again()
    {
        var stale = Error(Journal(), AccountingIntegrationStatuses.Retrying);
        stale.UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-10);

        Assert.True((await Handle(stale)).IsSuccess);
        await _publisher.Received(1).PublishAsync(Arg.Any<JournalPostingRequestedIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failed_publish_commits_nothing()
    {
        var error = Error(Journal());
        _publisher.PublishAsync(Arg.Any<JournalPostingRequestedIntegrationEvent>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("outbox unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Handle(error));

        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Status_change_and_message_commit_together()
    {
        var error = Error(Journal());

        await Handle(error);

        Received.InOrder(() =>
        {
            _uow.AccountingIntegrationErrorRepository.UpdateAsync(error, Arg.Any<CancellationToken>());
            _publisher.PublishAsync(Arg.Any<JournalPostingRequestedIntegrationEvent>(), Arg.Any<CancellationToken>());
            _uow.CompleteAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Unknown_event_types_are_refused()
    {
        var error = Error(Journal());
        error.EventType = "SomethingElseIntegrationEvent";

        Assert.False((await Handle(error)).IsSuccess);
        Assert.Equal(AccountingIntegrationStatuses.Failed, error.Status);
    }

    private JournalPostingRequestedIntegrationEvent Journal()
    {
        var id = Guid.CreateVersion7();
        return new(_tenantId, id, "SAV-1", "Savings deposit", [new JournalPostingLine(BankingLedgerSubjects.SavingsProduct, id, "2010", 0, 100, "Added")], BankingLedgerSubjects.ModuleKey);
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
        return new RetryIntegrationEventCommandHandler(_uow, _publisher, _actor, [new LoanLedgerEvents()], NullLogger<RetryIntegrationEventCommandHandler>.Instance)
            .Handle(new RetryIntegrationEventCommand(error.Id), CancellationToken.None);
    }
}
