using System.Text.Json;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Banking.Deposits.Commands;
using LS.Application.Features.Banking.Deposits.Jobs;
using LS.Application.Features.Banking.Dividends;
using LS.Application.Features.Banking.Dividends.Commands;
using LS.Application.Features.Banking.Dividends.Queries;
using LS.Application.Features.Banking.FOSA.Commands;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Banking.Ledger.Commands;
using LS.Application.Features.Banking.Ledger.Queries;
using LS.Application.Features.Banking.Reversals;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Settings.Commands;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts.Implementations;
using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;
using LS.Application.Features.Banking.Savings.Jobs;
using LS.Application.Features.Banking.Shares.Commands;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Features.Banking.FOSA.ValueObjects;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.ControlPlane.Tenants.Jobs;
using LS.Infrastructure.Messaging.Consumers.Accounting;
using LS.Persistence.Common;
using LS.Persistence.Features.Accounting;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Accounting.Repositories;
using LS.Persistence.Features.Banking.DataContext;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Features.Banking.Deposits.Dtos;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>Runs real savings, deposit, teller and share commands, delivers what they publish to Accounting, and reads the resulting ledger.</summary>
public sealed partial class SavingsLedgerPostingTests(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    // The tenant the standard chart of accounts is seeded for.
    private Guid _tenantId = new("0194f700-0000-7000-8000-000000000001");

    private readonly string _database = "savings_ledger_" + Guid.CreateVersion7().ToString("N");
    private readonly List<JournalPostingRequestedIntegrationEvent> _published = [];
    private readonly SavingsProduct _savings = SavingsProduct.Create("Ordinary", "ORD", 0, 0, true, 25, null, null, false, ActorId);
    private readonly SavingsProduct _deposits = SavingsProduct.Create("Deposits", "DEP", 0, 0, false, 0, null, null, true, ActorId);
    private readonly ShareProduct _shares = ShareProduct.Create("Shares", "SHR", 100, 1, ActorId);
    private readonly Guid _member = Guid.CreateVersion7();
    private const int StandardAccountCount = 34;
    private Dictionary<string, decimal> _seeded = [];
    private ServiceProvider _services = null!;
    private string _actor = ActorId;
    private readonly AsyncLocal<string?> _actingAs = new();
    private bool _hasLoan;
    private bool _canPayIn = true;
    private readonly HashSet<Guid> _nonResidents = [];
    private DateTimeOffset _now = DateTimeOffset.UtcNow;

    private const string ActorId = "00000000-0000-0000-0000-000000000001";
    private const string Approver = "00000000-0000-0000-0000-000000000003";

    public async Task InitializeAsync()
    {
        _services = BuildServices();
        await using var scope = _services.CreateAsyncScope();
        var banking = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        await banking.Database.EnsureCreatedAsync();
        banking.AddRange(_savings, _deposits, _shares);
        await banking.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Database.EnsureCreatedAsync();
        _seeded = await DifferencesAsync();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();

        // Every test has its own databases, so its idle connections are closed: together they would exceed the server's limit.
        foreach (var suffix in new[] { "_banking", "_accounting" })
        {
            await using var connection = new Npgsql.NpgsqlConnection(ConnectionString(suffix));
            Npgsql.NpgsqlConnection.ClearPool(connection);
        }
    }

    [Fact]
    public async Task Deposits_and_withdrawals_keep_the_ledger_equal_to_member_balances()
    {
        await DepositAsync(_savings, 1000);
        await DepositAsync(_deposits, 500);
        await WithdrawAsync(_savings, 300);
        await DeliverAllAsync();
        await DeliverAllAsync(); // a redelivery posts nothing more

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(3, (await MemberMoneyJournalsAsync()).Count);

        await using var scope = _services.CreateAsyncScope();
        var balances = await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .ToDictionaryAsync(account => account.SavingsProductId, account => account.Balance);

        Assert.Equal(675m, balances[_savings.Id]);
        Assert.Equal(-balances[_savings.Id], await NetAsync("2010"));
        Assert.Equal(-balances[_deposits.Id], await NetAsync("2000"));
        Assert.Equal(1200m, await NetAsync("1010"));
        Assert.Equal(-25m, await NetAsync("4100"));
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task The_balance_check_shows_what_has_not_reached_the_ledger()
    {
        await MapAsync(BankingLedgerSubjects.SavingsProduct, _savings.Id, "2100");
        await DepositAsync(_savings, 1000);
        await PurchaseSharesAsync(300, "SH-1");
        var missing = await DifferencesAsync();
        Assert.Equal(_seeded.GetValueOrDefault("2100") - 1000m, missing["2100"]);
        Assert.Equal(_seeded.GetValueOrDefault("3000") - 300m, missing.GetValueOrDefault("3000"));

        await DeliverAllAsync();
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task A_locked_year_takes_no_entries_until_it_is_reopened()
    {
        _now = At(new DateOnly(2026, 2, 1));
        Assert.False((await LockAsync(2026)).IsSuccess); // not over yet
        Assert.True((await LockAsync(2025)).IsSuccess);
        Assert.False((await LockAsync(2025)).IsSuccess);
        Assert.False((await LockAsync(2024)).IsSuccess); // locked along with 2025

        Assert.False(await PostManuallyAsync("OLD", new DateOnly(2024, 6, 1)));
        Assert.False(await PostManuallyAsync("YE", new DateOnly(2025, 12, 31)));
        Assert.True(await PostManuallyAsync("NEW", new DateOnly(2026, 1, 1)));
        Assert.False((await SendAsync(new PostPastTransactionsCommand(At(new DateOnly(2025, 12, 31))))).IsSuccess);
        Assert.False((await SendAsync(new UpdateBankingSettingsCommand(new(15, 6, 5)))).IsSuccess); // moving the year end
        Assert.True((await SendAsync(new UpdateBankingSettingsCommand(new(10, 12, 5)))).IsSuccess);

        Assert.False((await SendAsync(new ReopenFinancialYearCommand(new(2024, "Error")))).IsSuccess); // 2025 comes first
        Assert.True((await SendAsync(new ReopenFinancialYearCommand(new(2025, "Audit correction")))).IsSuccess);
        Assert.True(await PostManuallyAsync("YE", new DateOnly(2025, 12, 31)));
        Assert.False(await PostManuallyAsync("OLD", new DateOnly(2024, 6, 1))); // earlier years stay locked

        Assert.True((await LockAsync(2025)).IsSuccess);
        Assert.False(await PostManuallyAsync("YE-2", new DateOnly(2025, 12, 31)));
        Assert.True(await PostManuallyAsync("YE", new DateOnly(2025, 12, 31))); // a repeat of an entry already there

        var years = (await SendAsync(new GetFinancialYearsQuery())).Data!;
        Assert.Equal(new DateOnly(2025, 12, 31), years.LockedThrough);
        Assert.Equal(2025, years.NewestLockedYear);
        Assert.Empty(years.OpenYears);
        Assert.Equal([false, true, false], years.History.Select(change => change.IsReopening));
    }

    [Fact]
    public async Task A_manual_journal_reaches_the_books_only_when_someone_else_approves_it()
    {
        var day = new DateOnly(2025, 6, 30);
        var before = await ReportedCashAsync(day);
        var submitted = await SubmitManuallyAsync("JV-APPROVE", At(day), 250);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        Assert.Equal(before, await ReportedCashAsync(day)); // awaiting approval: not in the books

        var pending = Assert.Single((await SendAsync(new GetPendingJournalsQuery())).Data!);
        Assert.Equal((submitted.Data, 250m, ActorId, true), (pending.Id, pending.Amount, pending.PreparedBy, pending.PreparedByYou));
        Assert.Equal(["1010", "4300"], pending.Lines.Select(line => line.AccountCode));

        var refused = await SendAsync(new ApproveJournalCommand(submitted.Data));
        Assert.Equal(ErrorType.Forbidden, refused.Error?.Type);
        Assert.Equal(JournalStatus.PendingApproval, await JournalStatusAsync(submitted.Data));

        _actor = Approver;
        Assert.False(Assert.Single((await SendAsync(new GetPendingJournalsQuery())).Data!).PreparedByYou);
        var approved = await SendAsync(new ApproveJournalCommand(submitted.Data));
        Assert.True(approved.IsSuccess, approved.Error?.Message);

        Assert.Equal((before.Trial + 250, before.Sheet + 250), await ReportedCashAsync(day));
        Assert.Empty((await SendAsync(new GetPendingJournalsQuery())).Data!);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new ApproveJournalCommand(submitted.Data))).Error?.Type);

        await using var scope = _services.CreateAsyncScope();
        var journal = await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Journals.SingleAsync(j => j.Id == submitted.Data);
        Assert.Equal((ActorId, Approver), (journal.CreatedBy, journal.ReviewedBy));
    }

    [Fact]
    public async Task A_rejected_journal_keeps_its_reason_and_never_reaches_the_books()
    {
        var day = new DateOnly(2025, 6, 30);
        var before = await ReportedCashAsync(day);
        var submitted = await SubmitManuallyAsync("JV-REJECT", At(day), 400);

        Assert.Equal(ErrorType.Forbidden, (await SendAsync(new RejectJournalCommand(submitted.Data, "My own mistake"))).Error?.Type);

        _actor = Approver;
        var rejected = await SendAsync(new RejectJournalCommand(submitted.Data, "Posted to the wrong income account."));
        Assert.True(rejected.IsSuccess, rejected.Error?.Message);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new ApproveJournalCommand(submitted.Data))).Error?.Type);

        Assert.Equal(before, await ReportedCashAsync(day));
        Assert.Empty((await SendAsync(new GetPendingJournalsQuery())).Data!);

        await using (var scope = _services.CreateAsyncScope())
        {
            var journal = await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Journals.SingleAsync(j => j.Id == submitted.Data);
            Assert.Equal(
                (JournalStatus.Rejected, Approver, "Posted to the wrong income account."),
                (journal.Status, journal.ReviewedBy, journal.RejectionReason));
        }

        _actor = ActorId;
        Assert.Equal(ErrorType.Conflict, (await SubmitManuallyAsync("JV-REJECT", At(day), 400)).Error?.Type); // a new reference is needed
    }

    [Fact]
    public async Task A_journal_awaiting_approval_holds_up_the_year_lock_and_is_refused_once_the_year_is_locked()
    {
        _now = At(new DateOnly(2026, 2, 1));
        var submitted = await SubmitManuallyAsync("JV-LATE", At(new DateOnly(2025, 12, 31)));
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        Assert.Contains("awaiting approval", (await LockAsync(2025)).Error!.Message, StringComparison.Ordinal);

        // Locked all the same, as if the lock had been taken while the journal was being submitted.
        await using (var scope = _services.CreateAsyncScope())
        {
            var accounting = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
            accounting.Add(new LedgerLock { TenantId = _tenantId, Year = 2025, LockedThrough = new DateOnly(2025, 12, 31), CreatedBy = ActorId });
            await accounting.SaveChangesAsync();
        }

        _actor = Approver;
        var refused = await SendAsync(new ApproveJournalCommand(submitted.Data));
        Assert.Equal(ErrorType.BusinessRule, refused.Error?.Type);
        Assert.Contains("locked", refused.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(JournalStatus.PendingApproval, await JournalStatusAsync(submitted.Data));
    }

    [Fact]
    public async Task Two_reviewers_acting_at_once_cannot_both_succeed()
    {
        var submitted = await SubmitManuallyAsync("JV-RACE", At(new DateOnly(2025, 6, 30)), 75);
        _actor = Approver;

        var approval = SendAsync(new ApproveJournalCommand(submitted.Data));
        var rejection = SendAsync(new RejectJournalCommand(submitted.Data, "Duplicate of JV-RACE-0"));
        ErrorType?[] results = [(await approval).Error?.Type, (await rejection).Error?.Type];

        Assert.Single(results, error => error is null);
        Assert.Equal(ErrorType.Conflict, Assert.Single(results, error => error is not null));
        Assert.Equal(
            results[0] is null ? JournalStatus.Posted : JournalStatus.Rejected,
            await JournalStatusAsync(submitted.Data));
    }

    [Fact]
    public async Task A_correction_is_linked_to_the_rejected_journal_it_replaces()
    {
        var day = At(new DateOnly(2025, 6, 30));
        var original = await SubmitManuallyAsync("JV-ORIG", day, 400);
        Assert.Equal(ErrorType.Conflict, (await SubmitManuallyAsync("JV-EARLY", day, 400, original.Data)).Error?.Type); // not rejected yet

        _actor = Approver;
        Assert.True((await SendAsync(new RejectJournalCommand(original.Data, "Wrong income account."))).IsSuccess);

        _actor = ActorId;
        var correction = await SubmitManuallyAsync("JV-ORIG-2", day, 400, original.Data);
        Assert.True(correction.IsSuccess, correction.Error?.Message);
        Assert.Equal(ErrorType.Conflict, (await SubmitManuallyAsync("JV-ORIG-3", day, 400, original.Data)).Error?.Type); // corrected once
        Assert.Equal(ErrorType.NotFound, (await SubmitManuallyAsync("JV-NONE", day, 400, Guid.CreateVersion7())).Error?.Type);

        Assert.Equal("JV-ORIG", Assert.Single((await SendAsync(new GetPendingJournalsQuery())).Data!).CorrectsReference);
        var mine = (await SendAsync(new GetMySubmittedJournalsQuery())).Data!;
        Assert.Equal(["JV-ORIG-2", "JV-ORIG"], mine.Select(journal => journal.ReferenceNumber));
        Assert.Equal(("JV-ORIG", (string?)null), (mine[0].CorrectsReference, mine[0].CorrectedByReference));
        Assert.Equal(("Rejected", "Wrong income account.", "JV-ORIG-2"), (mine[1].Status, mine[1].RejectionReason, mine[1].CorrectedByReference));
    }

    [Fact]
    public async Task Only_the_preparer_withdraws_a_pending_journal_and_it_never_reaches_the_books()
    {
        var day = new DateOnly(2025, 6, 30);
        var before = await ReportedCashAsync(day);
        var submitted = await SubmitManuallyAsync("JV-WITHDRAW", At(day), 400);

        _actor = Approver;
        Assert.Equal(ErrorType.Forbidden, (await SendAsync(new WithdrawJournalCommand(submitted.Data, "Not mine"))).Error?.Type);
        Assert.Equal(JournalStatus.PendingApproval, await JournalStatusAsync(submitted.Data));

        _actor = ActorId;
        var withdrawn = await SendAsync(new WithdrawJournalCommand(submitted.Data, "  Wrong income account.  "));
        Assert.True(withdrawn.IsSuccess, withdrawn.Error?.Message);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new WithdrawJournalCommand(submitted.Data, "Again"))).Error?.Type);
        Assert.Equal(ErrorType.Conflict, (await SubmitManuallyAsync("JV-WITHDRAW", At(day), 400)).Error?.Type); // its reference is used up

        _actor = Approver;
        Assert.Empty((await SendAsync(new GetPendingJournalsQuery())).Data!);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new ApproveJournalCommand(submitted.Data))).Error?.Type);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new RejectJournalCommand(submitted.Data, "Too late"))).Error?.Type);
        Assert.Equal(before, await ReportedCashAsync(day));

        await using var scope = _services.CreateAsyncScope();
        var journal = await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Journals.SingleAsync(j => j.Id == submitted.Data);
        Assert.Equal((JournalStatus.Withdrawn, "Wrong income account."), (journal.Status, journal.WithdrawalReason));
        Assert.Equal((ActorId, ActorId), (journal.CreatedBy, journal.UpdatedBy));
        Assert.NotNull(journal.WithdrawnAt);
        Assert.Null(journal.ReviewedBy); // a withdrawal is not a review
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_withdrawal_and_an_approval_at_once_cannot_both_succeed(bool approvalIsFirst)
    {
        var submitted = await SubmitManuallyAsync("JV-RECALL", At(new DateOnly(2025, 6, 30)), 75);

        await using var scope = _services.CreateAsyncScope();
        var accounting = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var journals = new JournalRepository(accounting);

        // The first change is made but not committed, so the second still reads the journal as pending and then waits.
        await using var transaction = await accounting.Database.BeginTransactionAsync();
        Assert.True(approvalIsFirst
            ? await journals.TryReviewAsync(submitted.Data, JournalStatus.Posted, Approver, _now, null, CancellationToken.None)
            : await journals.TryWithdrawAsync(submitted.Data, ActorId, _now, "Duplicate", CancellationToken.None));

        async Task<ErrorType?> SecondAsync() => approvalIsFirst
            ? (await SendAsAsync(ActorId, new WithdrawJournalCommand(submitted.Data, "Duplicate"))).Error?.Type
            : (await SendAsAsync(Approver, new ApproveJournalCommand(submitted.Data))).Error?.Type;

        var second = SecondAsync();

        await WaitForBlockedStatementAsync(second);
        await transaction.CommitAsync();

        Assert.Equal(ErrorType.Conflict, await second);
        Assert.Equal(approvalIsFirst ? JournalStatus.Posted : JournalStatus.Withdrawn, await JournalStatusAsync(submitted.Data));
    }

    [Fact]
    public async Task A_withdrawn_journal_no_longer_holds_up_the_year_lock()
    {
        _now = At(new DateOnly(2026, 2, 1));
        var submitted = await SubmitManuallyAsync("JV-LATE-RECALL", At(new DateOnly(2025, 12, 31)));
        Assert.Contains("awaiting approval", (await LockAsync(2025)).Error!.Message, StringComparison.Ordinal);

        Assert.True((await SendAsync(new WithdrawJournalCommand(submitted.Data, "Belongs to next year"))).IsSuccess);

        // Anything else the year still needs is not about this journal.
        var locked = await LockAsync(2025);
        Assert.DoesNotContain("awaiting approval", locked.Error?.Message ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_journal_stuck_in_a_locked_year_can_still_be_withdrawn()
    {
        _now = At(new DateOnly(2026, 2, 1));
        var submitted = await SubmitManuallyAsync("JV-STUCK", At(new DateOnly(2025, 12, 31)));

        await using (var scope = _services.CreateAsyncScope())
        {
            var accounting = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
            accounting.Add(new LedgerLock { TenantId = _tenantId, Year = 2025, LockedThrough = new DateOnly(2025, 12, 31), CreatedBy = ActorId });
            await accounting.SaveChangesAsync();
        }

        var withdrawn = await SendAsync(new WithdrawJournalCommand(submitted.Data, "The year is closed"));
        Assert.True(withdrawn.IsSuccess, withdrawn.Error?.Message);
        Assert.Equal(JournalStatus.Withdrawn, await JournalStatusAsync(submitted.Data));
    }

    [Fact]
    public async Task A_withdrawn_journal_is_corrected_once_under_a_new_reference()
    {
        var day = At(new DateOnly(2025, 6, 30));
        var original = await SubmitManuallyAsync("JV-RECALLED", day, 400);
        Assert.True((await SendAsync(new WithdrawJournalCommand(original.Data, "Wrong amount"))).IsSuccess);

        var correction = await SubmitManuallyAsync("JV-RECALLED-2", day, 450, original.Data);
        Assert.True(correction.IsSuccess, correction.Error?.Message);
        Assert.Equal(ErrorType.Conflict, (await SubmitManuallyAsync("JV-RECALLED-3", day, 450, original.Data)).Error?.Type);

        var mine = (await SendAsync(new GetMySubmittedJournalsQuery())).Data!;
        Assert.Equal(["JV-RECALLED-2", "JV-RECALLED"], mine.Select(journal => journal.ReferenceNumber));
        Assert.Equal("JV-RECALLED", mine[0].CorrectsReference);
        Assert.Equal(("Withdrawn", "Wrong amount", "JV-RECALLED-2"), (mine[1].Status, mine[1].WithdrawalReason, mine[1].CorrectedByReference));
        Assert.NotNull(mine[1].WithdrawnAt);
    }

    [Fact]
    public async Task An_approved_reversal_returns_every_balance_and_report_to_what_it_was()
    {
        var day = new DateOnly(2025, 6, 30);
        var cash = await ReportedCashAsync(day);
        var income = (await SendAsync(new GetIncomeStatementQuery(new(2025, 1, 1), day))).Data!.NetSurplus;
        var differences = await DifferencesAsync();
        var original = await PostedManuallyAsync("JV-REVERSE", day, 250);
        Assert.Equal((cash.Trial + 250, cash.Sheet + 250), await ReportedCashAsync(day));

        var reversal = await ReverseAsync(original, "JV-REVERSE-REV", day);
        Assert.True(reversal.IsSuccess, reversal.Error?.Message);
        Assert.Equal((cash.Trial + 250, cash.Sheet + 250), await ReportedCashAsync(day)); // awaiting approval: not in the books
        Assert.Equal(
            ("JV-REVERSE-REV", "PendingApproval", null),
            await RegisterEntryAsync("JV-REVERSE") is var pending ? (pending.ReversedByReference, pending.ReversalStatus, pending.SuggestedReversalReference) : default);

        Assert.Equal("JV-REVERSE", Assert.Single((await SendAsync(new GetPendingJournalsQuery())).Data!).ReversalOfReference);

        Assert.Equal(ErrorType.Forbidden, (await SendAsync(new ApproveJournalCommand(reversal.Data))).Error?.Type); // the reverser
        Assert.True((await SendAsAsync(Approver, new ApproveJournalCommand(reversal.Data))).IsSuccess);

        Assert.Equal(cash, await ReportedCashAsync(day));
        Assert.Equal(income, (await SendAsync(new GetIncomeStatementQuery(new(2025, 1, 1), day))).Data!.NetSurplus);
        Assert.Equal(differences, await DifferencesAsync());
        Assert.Equal(JournalStatus.Posted, await JournalStatusAsync(original)); // both stay in the books

        var first = await RegisterEntryAsync("JV-REVERSE");
        var second = await RegisterEntryAsync("JV-REVERSE-REV");
        Assert.Equal(
            ("Manual", "JV-REVERSE-REV", "Posted", "Achieng Demo", "Baraka Demo"),
            (first.Kind, first.ReversedByReference, first.ReversalStatus, first.PreparedBy, first.ApprovedBy));

        Assert.Equal(("Reversal", "JV-REVERSE", "Reversal of JV-REVERSE: Entered twice"), (second.Kind, second.ReversalOfReference, second.Description));
        Assert.Equal(
            first.Lines.Select(line => (line.AccountCode, line.Debit, line.Credit)).Order(),
            second.Lines.Select(line => (line.AccountCode, line.Credit, line.Debit)).Order());
    }

    [Fact]
    public async Task A_journal_has_one_reversal_at_a_time_and_a_refused_one_can_be_tried_again()
    {
        var day = new DateOnly(2025, 6, 30);
        var original = await PostedManuallyAsync("JV-RETRY", day);
        var rejected = (await ReverseAsync(original, "JV-RETRY-REV")).Data;
        Assert.Equal(rejected, (await ReverseAsync(original, "JV-RETRY-REV")).Data); // a double click submits once
        Assert.Equal(ErrorType.Conflict, (await ReverseAsync(original, "JV-RETRY-OTHER")).Error?.Type);

        Assert.True((await SendAsAsync(Approver, new RejectJournalCommand(rejected, "Not needed"))).IsSuccess);
        _actingAs.Value = null;
        Assert.Equal("JV-RETRY-REV2", (await RegisterEntryAsync("JV-RETRY")).SuggestedReversalReference);

        // It is reversed again from the original, never corrected, which would lose the link.
        Assert.Equal(ErrorType.Conflict, (await SubmitManuallyAsync("JV-RETRY-FIX", At(day), corrects: rejected)).Error?.Type);

        var withdrawn = (await ReverseAsync(original, "JV-RETRY-REV2")).Data;
        Assert.True((await SendAsync(new WithdrawJournalCommand(withdrawn, "Wrong date"))).IsSuccess);

        var last = await ReverseAsync(original, "JV-RETRY-REV3");
        Assert.True(last.IsSuccess, last.Error?.Message);
        Assert.True((await SendAsAsync(Approver, new ApproveJournalCommand(last.Data))).IsSuccess);
        Assert.Equal(ErrorType.Conflict, (await ReverseAsync(original, "JV-RETRY-REV4")).Error?.Type);
    }

    [Fact]
    public async Task Only_posted_journals_that_staff_entered_are_reversed()
    {
        await DepositAsync(_savings, 1000);
        await DeliverAllAsync();
        var day = new DateOnly(2025, 6, 30);
        var deposit = Assert.Single(await MemberMoneyJournalsAsync());
        Assert.Equal("banking", deposit.SourceModule);

        var system = await ReverseAsync(deposit.Id, "SAV-REV");
        Assert.Equal(ErrorType.BusinessRule, system.Error?.Type);
        Assert.Equal("This journal was posted by Banking, so only Banking can reverse it.", system.Error?.Message);

        var opening = Assert.Single((await RegisterAsync(new() { Kind = JournalRegisterKind.Opening })).Items);
        Assert.Equal(ErrorType.BusinessRule, (await ReverseAsync(opening.Id, "OB-REV")).Error?.Type);

        var pending = (await SubmitManuallyAsync("JV-PENDING", At(day))).Data;
        Assert.Equal(ErrorType.Conflict, (await ReverseAsync(pending, "JV-PENDING-REV")).Error?.Type);

        var reversal = (await ReverseAsync(await PostedManuallyAsync("JV-ONCE", day), "JV-ONCE-REV")).Data;
        Assert.True((await SendAsAsync(Approver, new ApproveJournalCommand(reversal))).IsSuccess);
        Assert.Equal(ErrorType.BusinessRule, (await ReverseAsync(reversal, "JV-ONCE-REV-REV")).Error?.Type);

        Assert.Equal(ErrorType.NotFound, (await ReverseAsync(Guid.CreateVersion7(), "JV-NONE")).Error?.Type);
    }

    [Fact]
    public async Task A_reversal_is_dated_in_an_open_year_and_never_before_its_original()
    {
        _now = At(new DateOnly(2026, 2, 10));
        var original = await PostedManuallyAsync("JV-DATED", new DateOnly(2025, 6, 30));
        Assert.Equal(ErrorType.Validation, (await ReverseAsync(original, "JV-DATED-REV", new DateOnly(2025, 6, 29))).Error?.Type);

        await SetUpAsync();
        var locked = await LockAsync(2025);
        Assert.True(locked.IsSuccess, locked.Error?.Message);
        Assert.Equal(ErrorType.BusinessRule, (await ReverseAsync(original, "JV-DATED-REV", new DateOnly(2025, 6, 30))).Error?.Type);

        // Left out, the date is today in Kenya, so a journal of a locked year is reversed in the open one.
        var reversal = await ReverseAsync(original, "JV-DATED-REV");
        Assert.True(reversal.IsSuccess, reversal.Error?.Message);
        Assert.True((await SendAsAsync(Approver, new ApproveJournalCommand(reversal.Data))).IsSuccess);
        Assert.Equal(new DateOnly(2026, 2, 10), Domain.Shared.ValueObjects.KenyaTime.DateOf((await RegisterEntryAsync("JV-DATED-REV")).TransactionDate));
    }

    [Fact]
    public async Task Two_people_reversing_at_once_cannot_both_succeed()
    {
        var original = await PostedManuallyAsync("JV-RACE", new DateOnly(2025, 6, 30));

        await using var scope = _services.CreateAsyncScope();
        var accounting = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();

        // The first reversal is saved but not committed, so the second does not see it and waits on the unique index.
        await using var transaction = await accounting.Database.BeginTransactionAsync();
        var first = Journal.Create(_tenantId, "JV-RACE-A", "First", _now, ActorId);
        first.Status = JournalStatus.PendingApproval;
        first.ReversalOfJournalId = original;
        accounting.Add(first);
        await accounting.SaveChangesAsync();

        var second = SendAsAsync(Approver, new ReverseJournalCommand(original, new ReverseJournalRequest("JV-RACE-B", "Second")));
        await WaitForBlockedStatementAsync(second);
        await transaction.CommitAsync();

        Assert.Equal(ErrorType.Conflict, (await second).Error?.Type);
        Assert.Equal("JV-RACE-A", (await RegisterEntryAsync("JV-RACE")).ReversedByReference);
    }

    [Fact]
    public async Task The_register_pages_and_filters_posted_journals()
    {
        await DepositAsync(_savings, 1000);
        _actingAs.Value = ICurrentActorProvider.SystemActor; // as the message consumer runs
        await DeliverAllAsync();
        _actingAs.Value = null;
        var ids = new List<Guid>();

        for (var day = 1; day <= 5; day++)
        {
            ids.Add(await PostedManuallyAsync($"JV-PAGE-{day}", new DateOnly(2025, 6, day)));
        }

        await SubmitManuallyAsync("JV-PAGE-WAITING", At(new DateOnly(2025, 6, 6))); // not posted, so not listed
        var branch = Guid.CreateVersion7();

        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Set<JournalLine>()
                .Where(line => line.JournalId == ids[2] && line.Debit > 0)
                .ExecuteUpdateAsync(set => set.SetProperty(line => line.BranchId, branch));

            // Entered by staff before journals needed approval, so nobody reviewed it.
            var old = Journal.Create(_tenantId, "JV-OLD", "Before approvals", At(new DateOnly(2025, 1, 10)), ActorId);
            old.Status = JournalStatus.Posted;
            scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Add(old);
            await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().SaveChangesAsync();
        }

        async Task<string[]> FindAsync(JournalRegisterRequest request) =>
            [.. (await RegisterAsync(request)).Items.Select(journal => journal.ReferenceNumber)];

        var first = await RegisterAsync(new() { Search = "jv-page", PageSize = 2 });
        Assert.Equal((5, 3, true, true), (first.TotalRecords, first.TotalPages, first.IsFirstPage, first.HasNextPage));
        Assert.Equal(["JV-PAGE-5", "JV-PAGE-4"], first.Items.Select(journal => journal.ReferenceNumber));
        var last = await RegisterAsync(new() { Search = "jv-page", PageSize = 2, Page = 3 });
        Assert.Equal((false, false), (last.IsFirstPage, last.HasNextPage));
        Assert.Equal(["JV-PAGE-1"], last.Items.Select(journal => journal.ReferenceNumber));

        Assert.Equal(["JV-PAGE-3", "JV-PAGE-2"], await FindAsync(new() { From = new(2025, 6, 2), To = new(2025, 6, 3) }));
        Assert.Equal(["JV-PAGE-3"], await FindAsync(new() { BranchId = branch }));

        var reversal = (await ReverseAsync(ids[0], "JV-PAGE-1-REV", new DateOnly(2025, 6, 7))).Data;
        Assert.True((await SendAsAsync(Approver, new ApproveJournalCommand(reversal))).IsSuccess);

        // Every journal is of exactly one kind, and the filter agrees with the kind shown.
        var all = (await RegisterAsync(new() { PageSize = 100 })).Items;
        var byKind = new List<string>();

        foreach (var kind in Enum.GetValues<JournalRegisterKind>())
        {
            var found = (await RegisterAsync(new() { Kind = kind, PageSize = 100 })).Items;
            Assert.NotEmpty(found);
            Assert.All(found, journal => Assert.Equal(kind.ToString(), journal.Kind));
            byKind.AddRange(found.Select(journal => journal.ReferenceNumber));
        }

        Assert.Equal(all.Select(journal => journal.ReferenceNumber).Order(StringComparer.Ordinal), byKind.Order(StringComparer.Ordinal));
        var system = Assert.Single(all, journal => journal.Kind == "System");
        Assert.Equal(("Banking", "System", null), (system.PostedByArea, system.PreparedBy, system.SuggestedReversalReference));
        var before = Assert.Single(all, journal => journal.ReferenceNumber == "JV-OLD");
        Assert.Equal(("Manual", null, null), (before.Kind, before.ApprovedBy, before.SuggestedReversalReference));
        Assert.Equal(ErrorType.BusinessRule, (await ReverseAsync(before.Id, "JV-OLD-REV")).Error?.Type);
    }

    [Fact]
    public async Task A_preparer_sees_only_the_journals_they_submitted()
    {
        var day = At(new DateOnly(2025, 6, 30));
        Assert.True(await PostManuallyAsync("JV-POSTED", day));
        var rejected = await SubmitManuallyAsync("JV-REJECTED", day);
        Assert.True((await SubmitManuallyAsync("JV-PENDING", day)).IsSuccess);
        _actor = Approver;
        Assert.True((await SendAsync(new RejectJournalCommand(rejected.Data, "Not supported by a voucher."))).IsSuccess);
        Assert.True((await SubmitManuallyAsync("JV-SOMEONE-ELSE", day)).IsSuccess);

        // A system posting made in the preparer's name is not a submitted journal.
        await using (var scope = _services.CreateAsyncScope())
        {
            var accounts = await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Accounts
                .Where(account => account.AccountCode == "1010" || account.AccountCode == "4300")
                .OrderBy(account => account.AccountCode)
                .Select(account => account.Id)
                .ToArrayAsync();

            Assert.True((await scope.ServiceProvider.GetRequiredService<ILedgerService>().PostJournalAsync(
                "SYS-001",
                "Teller deposit",
                day,
                [new() { AccountId = accounts[0], Debit = 5 }, new() { AccountId = accounts[1], Credit = 5 }],
                ActorId)).IsSuccess);
        }

        _actor = ActorId;
        var mine = (await SendAsync(new GetMySubmittedJournalsQuery())).Data!;
        Assert.Equal(
            [("JV-PENDING", "PendingApproval"), ("JV-REJECTED", "Rejected"), ("JV-POSTED", "Posted")],
            mine.Select(journal => (journal.ReferenceNumber, journal.Status)));

        Assert.Equal("Not supported by a voucher.", mine[1].RejectionReason);
    }

    [Fact]
    public async Task Reports_cover_whole_days_in_Kenya()
    {
        var day = new DateOnly(2025, 12, 31);
        var midnight = new DateTimeOffset(2025, 12, 30, 21, 0, 0, TimeSpan.Zero); // the day's start in Kenya
        Assert.True(await PostManuallyAsync("BEFORE", midnight.AddMicroseconds(-1)));
        var earlier = await ReportedCashAsync(day.AddDays(-1));

        Assert.True(await PostManuallyAsync("FIRST", midnight));
        Assert.True(await PostManuallyAsync("LAST", midnight.AddDays(1).AddMicroseconds(-1)));
        Assert.True(await PostManuallyAsync("AFTER", midnight.AddDays(1)));

        Assert.Equal(earlier, await ReportedCashAsync(day.AddDays(-1)));
        Assert.Equal((earlier.Trial + 20, earlier.Sheet + 20), await ReportedCashAsync(day));
        Assert.Equal(20, (await SendAsync(new GetIncomeStatementQuery(day, day))).Data!.NetSurplus);

        _now = midnight; // already 31 December in Kenya
        Assert.Equal(await ReportedCashAsync(day), await ReportedCashAsync(null));
    }

    private async Task<(decimal Trial, decimal Sheet)> ReportedCashAsync(DateOnly? asOf)
    {
        var trial = (await SendAsync(new GetTrialBalanceQuery(asOf))).Data!;
        var sheet = (await SendAsync(new GetBalanceSheetQuery(asOf))).Data!;
        return (
            trial.Rows.Where(row => row.AccountCode == "1010").Sum(row => row.Debit - row.Credit),
            sheet.Assets.Where(row => row.AccountCode == "1010").Sum(row => row.Balance));
    }

    [Fact]
    public async Task A_year_with_unfinished_work_cannot_be_locked()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await SetActiveAsync("1010", false);
        await DeliverAllAsync();
        _now = At(new DateOnly(2026, 2, 1));
        Assert.Contains("failed", (await LockAsync(2025)).Error!.Message, StringComparison.Ordinal);

        await SetActiveAsync("1010", true);
        await DeliverAllAsync();
        var runId = await PrepareAsync(2025, 8, 5, new DateOnly(2026, 2, 1));
        Assert.Contains("waiting for approval", (await LockAsync(2025)).Error!.Message, StringComparison.Ordinal);

        Assert.True((await SendAsync(new CancelSavingsInterestCommand(runId))).IsSuccess);
        Assert.True((await LockAsync(2025)).IsSuccess);

        // Approval would post in the locked year.
        runId = await PrepareAsync(2025, 8, 5, new DateOnly(2026, 2, 1));
        _actor = "00000000-0000-0000-0000-000000000002";
        Assert.Contains("locked", (await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM")))).Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_year_without_prepared_interest_is_only_warned_about()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await RunInterestAsync(new DateOnly(2025, 3, 3));
        _now = At(new DateOnly(2026, 2, 1));

        var years = (await SendAsync(new GetFinancialYearsQuery())).Data!;
        Assert.Equal([2024, 2025], years.OpenYears.Select(year => year.Year));
        Assert.Empty(years.OpenYears[0].Warnings);
        Assert.Contains("has not been prepared", Assert.Single(years.OpenYears[1].Warnings), StringComparison.Ordinal);
        Assert.True((await LockAsync(2025)).IsSuccess);
    }

    [Fact]
    public async Task An_entry_made_while_a_year_is_being_locked_waits_and_is_refused()
    {
        await using var scope = _services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IAccountingUnitOfWork>();
        Task<bool>? entry = null;

        await unitOfWork.ExecuteInTransactionAsync(
            async () =>
            {
                await unitOfWork.LedgerLockRepository.HoldForChangeAsync(default);
                entry = PostManuallyAsync("RACE", new DateOnly(2025, 12, 31));
                Assert.NotSame(entry, await Task.WhenAny(entry, Task.Delay(TimeSpan.FromSeconds(1))));
                return await unitOfWork.LedgerLockRepository.CreateAsync(
                    new LedgerLock { TenantId = _tenantId, Year = 2025, LockedThrough = new DateOnly(2025, 12, 31), CreatedBy = ActorId });
            },
            default);

        Assert.False(await entry!);
    }

    [Fact]
    public async Task Mapped_accounts_replace_the_standard_ones()
    {
        await MapAsync(BankingLedgerSubjects.SavingsProduct, _savings.Id, "2020");
        await MapAsync(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, "1020");
        await MapAsync(LedgerAccountSubjects.FeeIncome, Guid.Empty, "4300");
        await DepositAsync(_savings, 1000);
        await WithdrawAsync(_savings, 300);
        await DeliverAllAsync();

        Assert.Equal(-675m, await NetAsync("2020"));
        Assert.Equal(700m, await NetAsync("1020"));
        Assert.Equal(-25m, await NetAsync("4300"));
        Assert.Equal(0m, await NetAsync("2010"));
    }

    [Fact]
    public async Task Fixed_deposit_interest_is_owed_until_maturity_and_then_joins_the_deposit()
    {
        var opened = new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var account = await OpenFixedDepositAsync(new() { Name = "Fixed", Code = "FIX", InterestRate = 12m, Type = DepositType.Recurring, CreatedBy = ActorId }, opened.AddDays(10));
        _now = opened;
        await MoveDepositAsync(account, 10000);

        await RunDepositJobsAsync(opened);
        await RunDepositJobsAsync(opened); // nothing new
        await RunDepositJobsAsync(opened.AddDays(5)); // catches up the missed days
        _now = opened.AddDays(6);
        await MoveDepositAsync(account, 5000); // earns only from this day
        await DeliverAllAsync();

        Assert.Equal(19.73m, await NetAsync("5200")); // six days on 10,000
        Assert.Equal(-19.73m, await NetAsync("2410"));
        Assert.Equal(-15000m, await NetAsync("2020"));
        await AssertLedgerAgreesAsync();

        // The daily job never ran again before maturity: ten days in all, the last four on 15,000.
        await RunDepositJobsAsync(opened.AddDays(20));
        await RunDepositJobsAsync(opened.AddDays(21));
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(39.45m, await NetAsync("5200"));
        Assert.Equal(0m, await NetAsync("2410"));
        Assert.Equal(15000m, await NetAsync("1010"));
        Assert.Equal(-5.92m, await NetAsync("2300")); // 15% of the interest
        Assert.Equal(-(await DepositAsync(account)).Balance, await NetAsync("2020"));

        _now = opened.AddDays(30);
        await MoveDepositAsync(account, -15033.53m);
        await DeliverAllAsync();
        Assert.Equal(0m, await NetAsync("2020"));
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task A_fixed_deposit_takes_one_payment_of_at_least_the_minimum_and_its_term_starts_then()
    {
        var product = new DepositProduct { Name = "Fixed", Code = "FIX", MinimumDeposit = 5000, TermMonths = 6, CreatedBy = ActorId };
        var account = await OpenFixedDepositAsync(product, _now);
        _now = new DateTimeOffset(2030, 1, 31, 9, 0, 0, TimeSpan.Zero);

        Assert.False((await SendAsync(new DepositToAccountCommand(account, new(4999.99m, null)))).IsSuccess);
        await MoveDepositAsync(account, 5000);
        Assert.False((await SendAsync(new DepositToAccountCommand(account, new(5000, null)))).IsSuccess);

        var saved = await DepositAsync(account);
        Assert.Equal(5000m, saved.Balance);
        Assert.Equal(new DateTimeOffset(2030, 7, 31, 9, 0, 0, TimeSpan.Zero), saved.MaturityDate);
    }

    [Fact]
    public async Task A_member_who_is_not_approved_cannot_pay_in_or_open_accounts_but_can_withdraw()
    {
        await DepositAsync(_savings, 1000);
        var product = new DepositProduct { Name = "Recurring", Code = "REC", Type = DepositType.Recurring, CreatedBy = ActorId };
        var deposit = await OpenFixedDepositAsync(product, _now.AddYears(1));
        var shares = _shares.Id;
        _canPayIn = false;
        _published.Clear();

        Assert.Contains("approved", (await SendAsync(new DepositSavingsCommand(new(_member, _savings.Id, 100, null, null)))).Error!.Message);
        Assert.Contains("approved", (await SendAsync(new PurchaseSharesCommand(_member, shares, 500, null))).Error!.Message);
        Assert.Contains("approved", (await SendAsync(new TransferSharesCommand(_member, Guid.CreateVersion7(), shares, 1, null))).Error!.Message);
        Assert.Contains("approved", (await SendAsync(new OpenFosaAccountCommand(_member))).Error!.Message);
        Assert.Contains("approved", (await SendAsync(new OpenDepositAccountCommand(new(_member, product.Id)))).Error!.Message);
        Assert.Contains("approved", (await SendAsync(new DepositToAccountCommand(deposit, new(100, null)))).Error!.Message);
        Assert.Empty(_published);

        await WithdrawAsync(_savings, 100);
    }

    [Fact]
    public async Task A_matured_recurring_deposit_takes_no_more_money()
    {
        var opened = new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var product = new DepositProduct { Name = "Recurring", Code = "REC", Type = DepositType.Recurring, CreatedBy = ActorId };
        var account = await OpenFixedDepositAsync(product, opened);
        _now = opened;

        Assert.False((await SendAsync(new DepositToAccountCommand(account, new(100, null)))).IsSuccess);
    }

    [Fact]
    public async Task A_closed_account_is_paid_out_and_still_earns_for_the_days_it_held_money()
    {
        await DepositAsync(_deposits, 36500, on: new DateOnly(2025, 1, 1));

        await using (var scope = _services.CreateAsyncScope())
        {
            var id = (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts.SingleAsync()).Id;

            _hasLoan = true;
            Assert.False((await SendAsync(new CloseSavingsAccountCommand(id, new("Left")))).IsSuccess);
            _hasLoan = false;

            Assert.Equal(36500m, (await SendAsync(new CloseSavingsAccountCommand(id, new("Left")))).Data);
            Assert.False((await SendAsync(new CloseSavingsAccountCommand(id, new("Left")))).IsSuccess);
            var left = At(new DateOnly(2025, 1, 11)); // earned 1 to 10 January
            await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsTransactions
                .Where(t => t.Type == SavingsTransactionType.Withdrawal)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.CreatedAt, left));

            _now = At(new DateOnly(2026, 1, 5));
            var run = await SendAsync(new PrepareSavingsInterestCommand(new(_deposits.Id, 2025, 10)));
            Assert.True(run.IsSuccess, run.Error?.Message);
            _actor = Guid.CreateVersion7().ToString();
            Assert.True((await SendAsync(new ApproveSavingsInterestCommand(run.Data, new("AGM 1")))).IsSuccess);
            Assert.True((await SendAsync(new PaySavingsInterestCommand(run.Data))).IsSuccess);

            Assert.Equal(85m, (await SendAsync(new CloseSavingsAccountCommand(id, new("Final interest")))).Data); // 100 less 15% tax
        }

        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        Assert.Equal(0m, await NetAsync("2000"));
        Assert.Equal(-15m, await NetAsync("2300"));
    }

    [Fact]
    public async Task Saved_settings_set_the_tax_and_the_year_until_interest_is_prepared()
    {
        await DepositAsync(_savings, 36500, on: new DateOnly(2025, 1, 1));
        Assert.True((await SendAsync(new UpdateBankingSettingsCommand(new(5, 6, 5)))).IsSuccess);
        _now = At(new DateOnly(2025, 6, 30));
        Assert.False((await SendAsync(new PrepareSavingsInterestCommand(new(_savings.Id, 2025, 10)))).IsSuccess); // the year ends today
        _now = At(new DateOnly(2025, 7, 1));
        var run = await SendAsync(new PrepareSavingsInterestCommand(new(_savings.Id, 2025, 10)));
        Assert.True(run.IsSuccess, run.Error?.Message);

        await using var scope = _services.CreateAsyncScope();
        var saved = await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsInterestRuns.SingleAsync();
        Assert.Equal((1810m, 90.5m), (saved.TotalInterest, saved.TotalTax)); // 181 days
        Assert.False((await SendAsync(new UpdateBankingSettingsCommand(new(5, 12, 5)))).IsSuccess);
        Assert.True((await SendAsync(new UpdateBankingSettingsCommand(new(15, 6, 5)))).IsSuccess);
    }

    [Fact]
    public async Task An_opening_balance_loaded_late_earns_from_the_day_after_cutover()
    {
        var cutoff = new DateTimeOffset(2024, 12, 31, 12, 0, 0, TimeSpan.Zero);
        Assert.True((await SendAsync(new RecordOpeningSavingsBalanceCommand(_member, _savings.Id, 10000, cutoff, "OB-1"))).IsSuccess);
        await PrepareAsync(2025, 10, 0, new DateOnly(2026, 1, 5));

        await using var scope = _services.CreateAsyncScope();
        Assert.Equal(1000m, (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsInterestRuns.SingleAsync()).TotalInterest);
    }

    [Fact]
    public async Task Cash_goes_from_the_bank_to_a_vault_to_the_tellers_own_till()
    {
        var teller = Guid.CreateVersion7();
        var vault = (await SendAsync(new CreateVaultCommand(new("Main")))).Data;
        var till = (await SendAsync(new CreateTillCommand(new("Till 1", 5000)))).Data;
        Assert.False((await SendAsync(new CreateTillCommand(new("Till 1", 5000)))).IsSuccess);

        Task<AppResponse<bool>> Move(string type, decimal amount, Guid? id = null) =>
            SendAsync(new MoveCashCommand(new(id ?? Guid.CreateVersion7(), type, vault, till, amount, "REF")));

        var collect = Guid.CreateVersion7();
        Assert.True((await Move("BankToVault", 9000, collect)).IsSuccess);
        Assert.True((await Move("BankToVault", 9000, collect)).IsSuccess); // a repeat moves nothing more
        Assert.False((await Move("BankToVault", 1, collect)).IsSuccess);
        Assert.False((await Move("OpeningCash", 100)).IsSuccess); // the vault is already in use
        Assert.False((await Move("VaultToTill", 1000)).IsSuccess); // the till is closed
        Assert.True((await SendAsync(new OpenTillCommand(till, teller))).IsSuccess);
        Assert.False((await Move("VaultToTill", 5001)).IsSuccess); // over the till's limit
        Assert.True((await Move("VaultToTill", 4000)).IsSuccess);
        Assert.False((await Move("VaultToBank", 5001)).IsSuccess); // more than the vault holds
        Assert.True((await Move("VaultToBank", 2000)).IsSuccess);

        var account = (await SendAsync(new OpenFosaAccountCommand(_member))).Data;
        Assert.False((await SendAsync(new OpenFosaAccountCommand(_member))).IsSuccess);
        var deposit = new OverTheCounterTransactionCommand(till, account, OtcTransactionType.CashDeposit, 500, "R1");
        Assert.False((await SendAsync(deposit)).IsSuccess); // someone else's till
        _actor = teller.ToString();
        Assert.True((await SendAsync(deposit)).IsSuccess);

        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        Assert.Equal(4500m, (await db.TellerTills.SingleAsync()).CurrentBalance);
        Assert.Equal(3000m, (await db.Vaults.SingleAsync()).CurrentBalance);
        Assert.Equal(7500m, await NetAsync("1000"));
        Assert.Equal(-7000m, await NetAsync("1010"));
    }

    [Fact]
    public async Task Past_transactions_are_posted_once_and_opening_balances_never()
    {
        await DepositAsync(_savings, 1000);
        await WithdrawAsync(_savings, 300); // with a fee of 25
        await PurchaseSharesAsync(500, null);
        var cutoff = DateTimeOffset.UtcNow.AddDays(-1);
        Assert.True((await SendAsync(new RecordOpeningSavingsBalanceCommand(Guid.CreateVersion7(), _savings.Id, 9999, cutoff, "OB-1"))).IsSuccess);
        _published.Clear(); // as if made before postings existed
        var from = DateTimeOffset.UtcNow.AddDays(-2);

        Assert.Empty((await SendAsync(new GetPastTransactionsQuery(from))).Data!); // may still be on the way
        _now = DateTimeOffset.UtcNow.AddHours(2);
        Assert.Empty((await SendAsync(new GetPastTransactionsQuery(_now))).Data!); // before the chosen day
        Assert.Equal(3, (await SendAsync(new GetPastTransactionsQuery(from))).Data!.Sum(p => p.Count));
        Assert.Equal(3, (await SendAsync(new PostPastTransactionsCommand(from))).Data);
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(-675m, await NetAsync("2010"));
        Assert.Equal(-25m, await NetAsync("4100"));
        Assert.Equal(-500m, await NetAsync("3000"));
        Assert.Equal(0, (await SendAsync(new PostPastTransactionsCommand(from))).Data);
    }

    [Fact]
    public async Task Interest_resumes_only_from_the_day_an_empty_deposit_is_filled()
    {
        var opened = new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var account = await OpenFixedDepositAsync(new() { Name = "Fixed", Code = "FIX", InterestRate = 36.5m, Type = DepositType.Recurring, CreatedBy = ActorId }, opened.AddDays(90));
        _now = opened;
        await MoveDepositAsync(account, 1000);
        await RunDepositJobsAsync(opened);
        _now = opened.AddDays(1);
        await MoveDepositAsync(account, -1000);
        _now = opened.AddDays(50);
        await MoveDepositAsync(account, 1000);
        await RunDepositJobsAsync(opened.AddDays(50));

        Assert.Equal(2m, (await DepositAsync(account)).AccruedInterest);
    }

    [Theory]
    [InlineData(EarlyWithdrawalPenaltyStrategy.FlatPercentage, 50, 10)]
    [InlineData(EarlyWithdrawalPenaltyStrategy.InterestForfeiture, 0, 4)]
    [InlineData(EarlyWithdrawalPenaltyStrategy.ProRataInterestReduction, 0, 2)]
    public async Task Early_withdrawal_posts_its_penalty_or_reverses_forfeited_interest(
        EarlyWithdrawalPenaltyStrategy strategy,
        decimal penalty,
        decimal interestLeft)
    {
        var opened = new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var account = await OpenFixedDepositAsync(
            new()
            {
                Name = "Fixed",
                Code = "FIX",
                InterestRate = 36.5m,
                Type = DepositType.Recurring,
                PenaltyStrategy = strategy,
                FlatPenaltyRate = 10,
                InterestForfeiturePercentage = 60,
                ProRataReducedInterestRate = 7.3m,
                CreatedBy = ActorId
            },
            opened.AddDays(90));

        _now = opened;
        await MoveDepositAsync(account, 10000);
        await RunDepositJobsAsync(opened);
        await MoveDepositAsync(account, -500);
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(-penalty, await NetAsync("4200"));
        Assert.Equal(interestLeft, await NetAsync("5200"));
        Assert.Equal(-interestLeft, await NetAsync("2410"));
        Assert.Equal(-(await DepositAsync(account)).Balance, await NetAsync("2020"));
        await AssertLedgerAgreesAsync();
        Assert.Equal(9500m, await NetAsync("1010"));
    }

    [Theory]
    [InlineData(700, "1300", 0)]
    [InlineData(690, "1300", 10)]
    [InlineData(720, "2200", -20)]
    public async Task Teller_cash_and_till_differences_reach_the_ledger(int counted, string differenceAccount, decimal difference)
    {
        var account = FosaAccount.Create(_member, "FOSA-1", ActorId);
        var till = TellerTill.Create("Till 1", 10000, ActorId);
        till.Status = TillStatus.Open;
        await AddAsync(account, till);

        Assert.True((await SendAsync(new OverTheCounterTransactionCommand(till.Id, account.Id, OtcTransactionType.CashDeposit, 1000, "R1"))).IsSuccess);
        var withdrawal = new OverTheCounterTransactionCommand(till.Id, account.Id, OtcTransactionType.CashWithdrawal, 300, "R2");
        Assert.True((await SendAsync(withdrawal)).IsSuccess);
        Assert.True((await SendAsync(withdrawal)).IsSuccess); // a repeat takes nothing more
        Assert.False((await SendAsync(withdrawal with { Amount = 5000, Reference = "R3" })).IsSuccess);
        Assert.False((await SendAsync(new CloseTillCommand(till.Id, new(0, 0, 0, 0, 0, 0, 0, 0, -1), "bad"))).IsSuccess);
        Assert.True((await SendAsync(new CloseTillCommand(till.Id, new(0, 0, 0, 0, 0, 0, 0, 0, counted), "end of day"))).IsSuccess);
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(-700m, await NetAsync("2010"));
        Assert.Equal(difference, await NetAsync(differenceAccount));

        await using var scope = _services.CreateAsyncScope();
        var held = (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().TellerTills.SingleAsync()).CurrentBalance;
        Assert.Equal(counted, held);
        Assert.Equal(held, await NetAsync("1000"));
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task Daily_interest_is_a_cost_owed_to_members_and_missed_days_are_caught_up()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await DepositAsync(_savings, 2000, Guid.CreateVersion7(), new DateOnly(2025, 3, 3));
        await LockAllFundsAsync();

        await RunInterestAsync(new DateOnly(2025, 3, 3)); // records 2 March
        await RunInterestAsync(new DateOnly(2025, 3, 3)); // nothing new
        await RunInterestAsync(new DateOnly(2025, 3, 6)); // catches up 3, 4 and 5 March
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(10m, await NetAsync("5200")); // 1 + 3 + 3 + 3, although every shilling is held as a guarantee
        Assert.Equal(-10m, await NetAsync("2410"));
        Assert.Equal(-3000m, await NetAsync("2010")); // members are not paid daily
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task Approved_yearly_interest_is_paid_once_less_tax_and_clears_what_was_owed()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2024, 12, 1));
        await DepositAsync(_savings, 1000, Guid.CreateVersion7(), new DateOnly(2025, 7, 2)); // 183 of 365 days
        await RunInterestAsync(new DateOnly(2025, 12, 31)); // one day's estimate: 2.00
        var runId = await PrepareAsync(2025, rate: 8, tax: 5, today: new DateOnly(2026, 2, 1));

        Assert.False((await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM 4/2026")))).IsSuccess); // the preparer
        Assert.False((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess); // not approved
        _actor = "00000000-0000-0000-0000-000000000002";
        Assert.True((await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM 4/2026")))).IsSuccess);
        Assert.True((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess);
        Assert.False((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess);
        await RunInterestAsync(new DateOnly(2026, 1, 2)); // the late estimate for 31 December is skipped; 1 January is recorded
        await DeliverAllAsync();
        await DeliverAllAsync();

        // 80.00 for the full year and 40.11 for 183 days; tax 4.00 and 2.01.
        Assert.Empty(await ErrorsAsync());
        Assert.Equal(122.11m, await NetAsync("5200")); // 120.11 for 2025 and 2.00 for 1 January
        Assert.Equal(-2m, await NetAsync("2410"));
        Assert.Equal(-6.01m, await NetAsync("2300"));
        Assert.Equal(-2114.10m, await NetAsync("2010"));

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        Assert.Equal([1038.10m, 1076m], (await db.SavingsAccounts.Select(account => account.Balance).ToListAsync()).Order());
        Assert.Equal(2, await db.SavingsTransactions.CountAsync(t => t.Type == SavingsTransactionType.Interest));
        Assert.Equal(2, await db.SavingsTransactions.CountAsync(t => t.Type == SavingsTransactionType.WithholdingTax));

        // Paying interest keeps every account's transactions equal to its balance.
        Assert.Equal(
            0,
            SavingsInterestMath.CountUnreconciled(
                await scope.ServiceProvider.GetRequiredService<IBankingUnitOfWork>().SavingsTransactionRepository.ListMovementsAsync(_savings.Id, default)));

        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task Approving_less_than_was_estimated_reverses_the_difference()
    {
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 100000, on: new DateOnly(2025, 12, 30));
        await RunInterestAsync(new DateOnly(2025, 12, 31));
        await RunInterestAsync(new DateOnly(2026, 1, 1)); // estimates 100.00 a day
        var runId = await PrepareAsync(2025, rate: 3.65m, tax: 0, today: new DateOnly(2026, 2, 1));
        _actor = "00000000-0000-0000-0000-000000000002";
        Assert.True((await SendAsync(new ApproveSavingsInterestCommand(runId, new("AGM")))).IsSuccess);
        Assert.True((await SendAsync(new PaySavingsInterestCommand(runId))).IsSuccess);
        await DeliverAllAsync();

        Assert.Equal(20m, await NetAsync("5200"));
        Assert.Equal(0m, await NetAsync("2410"));
        Assert.Equal(-100020m, await NetAsync("2010"));
        await AssertLedgerAgreesAsync();
        var adjustment = Assert.Single(await MemberMoneyJournalsAsync(), j => j.ReferenceNumber.StartsWith("SAV-INA-", StringComparison.Ordinal));
        Assert.Equal(new DateOnly(2025, 12, 31), SavingsInterestMath.KenyaDate(adjustment.TransactionDate));
    }

    [Fact]
    public async Task Interest_cannot_be_prepared_early_twice_or_from_balances_that_do_not_add_up()
    {
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 1, 1));
        _now = At(new DateOnly(2025, 12, 31));
        Assert.False((await SendAsync(Prepare(2025))).IsSuccess);
        _now = At(new DateOnly(2026, 1, 1));
        var first = await SendAsync(Prepare(2025));
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.False((await SendAsync(Prepare(2025))).IsSuccess);

        Assert.True((await SendAsync(new CancelSavingsInterestCommand(first.Data))).IsSuccess);
        Assert.True((await SendAsync(Prepare(2025))).IsSuccess);

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .ExecuteUpdateAsync(set => set.SetProperty(account => account.Balance, 5000m));

        Assert.Contains("differs", (await SendAsync(Prepare(2024))).Error!.Message, StringComparison.Ordinal);

        PrepareSavingsInterestCommand Prepare(int year) => new(new(_savings.Id, year, 8, 5));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Interest_uses_the_mapped_interest_account_when_there_is_one(bool hasInterestAccount)
    {
        await MapAsync(BankingLedgerSubjects.SavingsProduct, _savings.Id, "2020", hasInterestAccount ? "5100" : null);
        await SetInterestRateAsync(36.5m);
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await RunInterestAsync(new DateOnly(2025, 3, 2));
        await DeliverAllAsync();

        Assert.Equal(-1000m, await NetAsync("2020"));
        Assert.Equal(hasInterestAccount ? 1m : 0m, await NetAsync("5100"));
        Assert.Equal(hasInterestAccount ? 0m : 1m, await NetAsync("5200"));
    }

    [Fact]
    public async Task An_existing_workspace_receives_the_interest_payable_account()
    {
        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Accounts
                .Where(account => account.AccountCode == "2410")
                .ExecuteDeleteAsync();
        }

        await SetUpAsync();
        await SetUpAsync();

        await using var check = _services.CreateAsyncScope();
        Assert.Equal(StandardAccountCount, await check.ServiceProvider.GetRequiredService<AccountingDBContext>().Accounts.CountAsync());
    }

    [Fact]
    public async Task Share_purchases_raise_share_capital_and_repeats_and_transfers_post_nothing()
    {
        var buyer = Guid.CreateVersion7();
        await PurchaseSharesAsync(500, "SHARES-1");
        await PurchaseSharesAsync(500, "SHARES-1"); // the same payment sent twice
        await PurchaseSharesAsync(200, "SHARES-2");

        await using (var scope = _services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new TransferSharesCommand(_member, buyer, _shares.Id, 3, null));

            Assert.True(result.IsSuccess, result.Error?.Message);
        }

        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(2, (await MemberMoneyJournalsAsync()).Count);
        Assert.Equal(700m, await NetAsync("1010"));
        Assert.Equal(-700m, await NetAsync("3000"));

        await using var check = _services.CreateAsyncScope();
        var holdings = await check.ServiceProvider.GetRequiredService<BankingDBContext>().Set<ShareAccount>().ToListAsync();
        Assert.Equal(700m, holdings.Sum(holding => holding.TotalValue));
    }

    [Fact]
    public async Task An_approved_dividend_comes_out_of_the_surplus_and_is_paid_once_less_tax()
    {
        await BuySharesAsync(100000, new DateOnly(2024, 6, 1)); // a member with no savings account yet
        await PostIncomeAsync("INCOME", 20000, new DateOnly(2025, 6, 1));
        _now = At(new DateOnly(2026, 2, 1));
        var before = (await SendAsync(new GetDividendSurplusQuery(2025))).Data!;
        Assert.Equal((20000m, false), (before.YearSurplus, before.IsYearLocked));

        var prepared = await SendAsync(new PrepareDividendCommand(new(_deposits.Id, 2025, 10)));
        Assert.True(prepared.IsSuccess, prepared.Error?.Message);
        Assert.False((await SendAsync(new PrepareDividendCommand(new(_deposits.Id, 2025, 10)))).IsSuccess); // already there
        var runId = prepared.Data;

        Assert.Contains("Someone other", (await ApproveDividendAsync(runId)).Error!.Message, StringComparison.Ordinal);
        _actor = "00000000-0000-0000-0000-000000000002";
        Assert.Contains("Lock the 2025", (await ApproveDividendAsync(runId)).Error!.Message, StringComparison.Ordinal);
        Assert.False((await SendAsync(new PayDividendCommand(runId))).IsSuccess); // not approved
        await DeliverAllAsync();
        Assert.Contains("Lock the 2025", (await ReserveAsync()).Error!.Message, StringComparison.Ordinal);
        Assert.True((await LockAsync(2025)).IsSuccess);

        Assert.Contains("Move 4,000.00", (await ApproveDividendAsync(runId)).Error!.Message, StringComparison.Ordinal);
        Assert.True((await ReserveAsync()).IsSuccess);
        Assert.Contains("already recorded", (await ReserveAsync()).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("not reached", (await ApproveDividendAsync(runId)).Error!.Message, StringComparison.Ordinal);
        await DeliverAllAsync();
        Assert.Equal(-4000m, await NetAsync("3200"));
        Assert.Equal(4000m, await NetAsync("3100"));
        Assert.Equal(before.LeftToShare, (await SendAsync(new GetDividendSurplusQuery(2025))).Data!.LeftToShare);

        Assert.Contains("enough capital", (await ApproveDividendAsync(runId)).Error!.Message, StringComparison.Ordinal);
        await SetMinimumCoreCapitalAsync(await CoreCapitalAfterAsync(10000) + 0.01m); // the dividend itself counts
        Assert.Contains("enough capital: Core capital.", (await ApproveDividendAsync(runId)).Error!.Message.Replace(" after this dividend", "", StringComparison.Ordinal), StringComparison.Ordinal);
        await SetMinimumCoreCapitalAsync(await CoreCapitalAfterAsync(10000));
        Assert.True((await ApproveDividendAsync(runId)).IsSuccess);
        Assert.False((await SendAsync(new CancelDividendCommand(runId))).IsSuccess);
        await DeliverAllAsync();

        Assert.Equal(14000m, await NetAsync("3100"));
        Assert.Equal(-10000m, await NetAsync("2400"));
        await AssertLedgerAgreesAsync();
        Assert.Equal(before.LeftToShare - 10000m, (await SendAsync(new GetDividendSurplusQuery(2025))).Data!.LeftToShare);

        Assert.True((await SendAsync(new PayDividendCommand(runId))).IsSuccess);
        Assert.False((await SendAsync(new PayDividendCommand(runId))).IsSuccess);
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Empty(await ErrorsAsync());
        Assert.Equal(14000m, await NetAsync("3100"));
        Assert.Equal(0m, await NetAsync("2400"));
        Assert.Equal(-500m, await NetAsync("2300"));
        Assert.Equal(-9500m, await NetAsync("2000"));
        await AssertLedgerAgreesAsync();

        await using var scope = _services.CreateAsyncScope();
        var account = await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts.SingleAsync();
        Assert.Equal((_member, _deposits.Id, 9500m), (account.MemberId, account.SavingsProductId, account.Balance));
        Assert.Equal(
            0,
            SavingsInterestMath.CountUnreconciled(
                await scope.ServiceProvider.GetRequiredService<IBankingUnitOfWork>().SavingsTransactionRepository.ListMovementsAsync(_deposits.Id, default)));
    }

    [Fact]
    public async Task A_dividend_needs_a_finished_year_with_enough_surplus()
    {
        await BuySharesAsync(100000, new DateOnly(2024, 6, 1));
        _now = At(new DateOnly(2025, 12, 31));
        Assert.Contains("year has ended", (await PrepareDividendAsync(10)).Error!.Message, StringComparison.Ordinal);

        _now = At(new DateOnly(2026, 2, 1));
        Assert.Contains("no surplus", (await PrepareDividendAsync(10)).Error!.Message, StringComparison.Ordinal);

        await PostIncomeAsync("INCOME", 50, new DateOnly(2025, 6, 1));
        var left = (await SendAsync(new GetDividendSurplusQuery(2025))).Data!.LeftToShare;
        await BuySharesAsync(Math.Ceiling(left / 100) * 1000, new DateOnly(2024, 6, 1)); // 10% is now more than is left
        Assert.Contains("more than", (await PrepareDividendAsync(10)).Error!.Message, StringComparison.Ordinal);
        Assert.True((await PrepareDividendAsync(0.01m)).IsSuccess);
    }

    [Fact]
    public async Task Non_residents_are_taxed_at_their_own_rates()
    {
        _nonResidents.Add(_member);
        var settings = new UpdateBankingSettingsCommand(new(15, 12, 5) { NonResidentInterestTaxRate = 20, NonResidentDividendTaxRate = 25 });
        Assert.True((await SendAsync(settings)).IsSuccess);
        await BuySharesAsync(100000, new DateOnly(2024, 6, 1));
        await DepositAsync(_savings, 10000, on: new DateOnly(2024, 6, 1));
        await PostIncomeAsync("INCOME", 20000, new DateOnly(2025, 6, 1));
        var product = new DepositProduct { Name = "Fixed", Code = "FIX", CreatedBy = ActorId, InterestRate = 36.5m, Type = DepositType.Recurring };
        var maturity = _now.AddDays(10);
        await MoveDepositAsync(await OpenFixedDepositAsync(product, maturity), 10000);
        await RunDepositJobsAsync(_now);
        await RunDepositJobsAsync(maturity);

        _now = At(new DateOnly(2026, 2, 1));
        Assert.True((await PrepareDividendAsync(10)).IsSuccess);
        Assert.True((await SendAsync(new PrepareSavingsInterestCommand(new(_savings.Id, 2025, 10)))).IsSuccess);

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        var dividend = await db.DividendRuns.SingleAsync();
        Assert.Equal((10000m, 2500m), (dividend.TotalDividend, dividend.TotalTax));
        var interest = await db.SavingsInterestRuns.SingleAsync();
        Assert.Equal((1000m, 200m), (interest.TotalInterest, interest.TotalTax));
        var matured = await db.DepositTransactions.ToListAsync();
        Assert.Equal(
            matured.Single(t => t.Type == DepositTransactionType.InterestAccrual).Amount / 5,
            matured.Single(t => t.Type == DepositTransactionType.WithholdingTax).Amount);
    }

    private Task<AppResponse<bool>> ReserveAsync() => SendAsync(new RecordReserveTransferCommand(new(2025)));

    private async Task<decimal> CoreCapitalAfterAsync(decimal dividend) =>
        (await SendAsync(new GetDividendSurplusQuery(2025, dividend))).Data!.Capital.Single(check => check.Name == "Core capital").Actual;

    private async Task SetMinimumCoreCapitalAsync(decimal minimum) =>
        Assert.True((await SendAsync(new UpdateBankingSettingsCommand(new(15, 12, 5)
        {
            MinimumCoreCapital = minimum,
            MinimumCoreToAssets = 0,
            MinimumCoreToDeposits = 0,
            MinimumInstitutionalToAssets = 0
        }))).IsSuccess);

    private Task<AppResponse<Guid>> PrepareDividendAsync(decimal rate) =>
        SendAsync(new PrepareDividendCommand(new(_deposits.Id, 2025, rate)));

    private Task<AppResponse<bool>> ApproveDividendAsync(Guid runId) =>
        SendAsync(new ApproveDividendCommand(runId, new("AGM 4/2026", true)));

    private async Task BuySharesAsync(decimal amount, DateOnly on)
    {
        await PurchaseSharesAsync(amount, null);
        var made = At(on);
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().ShareTransactions
            .ExecuteUpdateAsync(set => set.SetProperty(transaction => transaction.TransactionDate, made));
    }

    [Fact]
    public async Task A_mapped_share_product_and_channel_replace_the_standard_accounts()
    {
        await MapAsync(BankingLedgerSubjects.ShareProduct, _shares.Id, "3200");
        await MapAsync(LedgerAccountSubjects.DefaultPaymentChannel, Guid.Empty, "1020");
        await PurchaseSharesAsync(500, null);
        await DeliverAllAsync();

        Assert.Equal(-500m, await NetAsync("3200"));
        Assert.Equal(500m, await NetAsync("1020"));
        Assert.Equal(0m, await NetAsync("3000"));
    }

    [Fact]
    public async Task An_unusable_account_is_reported_once_and_posts_after_it_is_fixed()
    {
        await SetActiveAsync("2010", false);
        await DepositAsync(_savings, 1000);
        await DeliverAllAsync();
        await DeliverAllAsync();

        Assert.Equal(AccountingIntegrationStatuses.Failed, Assert.Single(await ErrorsAsync()).Status);
        Assert.Empty(await MemberMoneyJournalsAsync());

        await SetActiveAsync("2010", true);
        await DeliverAllAsync();

        Assert.Equal(AccountingIntegrationStatuses.Resolved, Assert.Single(await ErrorsAsync()).Status);
        Assert.Equal(-1000m, await NetAsync("2010"));
    }

    [Fact]
    public async Task A_rejected_withdrawal_asks_for_no_journal()
    {
        await DepositAsync(_savings, 100);
        _published.Clear();

        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new WithdrawSavingsCommand(new WithdrawSavingsRequest(_member, _savings.Id, 100, null, null)));

        Assert.False(result.IsSuccess);
        Assert.Empty(_published);
    }

    [Fact]
    public async Task A_new_workspace_gets_its_own_chart_and_can_post_savings()
    {
        _tenantId = Guid.CreateVersion7();
        var product = SavingsProduct.Create("Ordinary", "NEW", 0, 0, true, 25, null, null, false, ActorId);

        await using (var scope = _services.CreateAsyncScope())
        {
            var banking = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
            banking.Add(product);
            await banking.SaveChangesAsync();
        }

        await DepositAsync(product, 1000);
        await DeliverAllAsync();
        Assert.Single(await ErrorsAsync());

        await SetUpAsync();
        await SetUpAsync(); // later runs change nothing
        await DeliverAllAsync();

        Assert.Equal(AccountingIntegrationStatuses.Resolved, Assert.Single(await ErrorsAsync()).Status);
        Assert.Equal(-1000m, await NetAsync("2010"));
        Assert.Equal(1000m, await NetAsync("1010"));

        await using var check = _services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<AccountingDBContext>();
        Assert.Equal(StandardAccountCount, await db.Accounts.CountAsync());
        Assert.Equal("1010", (await db.LedgerAccountMappings.Include(mapping => mapping.ControlAccount).SingleAsync()).ControlAccount!.AccountCode);
        Assert.Single(await db.Journals.ToListAsync()); // the deposit; a new workspace starts with no balances
    }

    [Fact]
    public async Task A_workspace_with_accounts_is_left_alone()
    {
        await SetActiveAsync("2010", false);
        await SetUpAsync();

        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        Assert.Equal(StandardAccountCount, await db.Accounts.CountAsync());
        Assert.False((await db.Accounts.SingleAsync(account => account.AccountCode == "2010")).IsActive);
        Assert.Empty(await db.LedgerAccountMappings.ToListAsync());
    }

    private Task<AppResponse<bool>> LockAsync(int year) => SendAsync(new LockFinancialYearCommand(new(year, null)));

    private Task<bool> PostManuallyAsync(string reference, DateOnly date) => PostManuallyAsync(reference, At(date));

    private async Task PostIncomeAsync(string reference, decimal amount, DateOnly date) =>
        Assert.True(await PostManuallyAsync(reference, At(date), amount));

    /// <summary>
    /// A manual journal as staff enter it: one user submits it and another approves it. A repeat of a journal already
    /// posted counts as posted.
    /// </summary>
    private async Task<bool> PostManuallyAsync(string reference, DateTimeOffset moment, decimal amount = 10)
    {
        var submitted = await SubmitManuallyAsync(reference, moment, amount);

        if (!submitted.IsSuccess)
        {
            return false;
        }

        if (await JournalStatusAsync(submitted.Data) == JournalStatus.Posted)
        {
            return true;
        }

        var preparer = _actor;
        _actor = Approver;

        try
        {
            return (await SendAsync(new ApproveJournalCommand(submitted.Data))).IsSuccess;
        }
        finally
        {
            _actor = preparer;
        }
    }

    private async Task<AppResponse<Guid>> SubmitManuallyAsync(
        string reference,
        DateTimeOffset moment,
        decimal amount = 10,
        Guid? corrects = null)
    {
        Guid[] accounts;

        await using (var scope = _services.CreateAsyncScope())
        {
            accounts = await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Accounts
                .Where(account => account.AccountCode == "1010" || account.AccountCode == "4300")
                .OrderBy(account => account.AccountCode)
                .Select(account => account.Id)
                .ToArrayAsync();
        }

        return await SendAsync(new CreateJournalCommand(new CreateJournalRequest
        {
            ReferenceNumber = reference,
            Description = "Manual entry",
            TransactionDate = moment,
            Entries = [new() { AccountId = accounts[0], Debit = amount }, new() { AccountId = accounts[1], Credit = amount }],
            SupersedesJournalId = corrects
        }));
    }

    private async Task<Guid> PostedManuallyAsync(string reference, DateOnly day, decimal amount = 100)
    {
        var submitted = await SubmitManuallyAsync(reference, At(day), amount);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        Assert.True((await SendAsAsync(Approver, new ApproveJournalCommand(submitted.Data))).IsSuccess);
        _actingAs.Value = null;
        return submitted.Data;
    }

    private Task<AppResponse<Guid>> ReverseAsync(Guid journalId, string reference, DateOnly? on = null) =>
        SendAsync(new ReverseJournalCommand(journalId, new ReverseJournalRequest(reference, "Entered twice", on)));

    private async Task<JournalRegisterResponse> RegisterEntryAsync(string reference) =>
        Assert.Single((await RegisterAsync(new() { Search = reference })).Items, journal => journal.ReferenceNumber == reference);

    private async Task<PagedResponse<JournalRegisterResponse, Guid>> RegisterAsync(JournalRegisterRequest request)
    {
        var response = await SendAsync(new GetJournalRegisterQuery(request));
        Assert.True(response.IsSuccess, response.Error?.Message);
        return response.Data!;
    }

    private async Task<JournalStatus> JournalStatusAsync(Guid journalId)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Journals
            .Where(journal => journal.Id == journalId)
            .Select(journal => journal.Status)
            .SingleAsync();
    }

    /// <summary>Nothing the test did left the ledger different from members' balances.</summary>
    private async Task AssertLedgerAgreesAsync()
    {
        var differences = await DifferencesAsync();
        Assert.All(
            differences.Keys.Union(_seeded.Keys),
            code => Assert.Equal((code, _seeded.GetValueOrDefault(code)), (code, differences.GetValueOrDefault(code))));
    }

    private async Task<Dictionary<string, decimal>> DifferencesAsync()
    {
        var now = _now;
        _now = DateTimeOffset.UtcNow.AddYears(5); // past every date the tests use
        var check = await SendAsync(new GetBalanceCheckQuery());
        _now = now;

        Assert.True(check.IsSuccess, check.Error?.Message);
        return check.Data!.Rows.Where(row => row.Difference != 0).ToDictionary(row => row.AccountCode, row => row.Difference);
    }

    private async Task SetUpAsync()
    {
        var job = new WorkspaceSetupJob(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<Hangfire.IBackgroundJobClient>(),
            Microsoft.Extensions.Options.Options.Create(new OrgSettings()));

        await job.RunAsync(_tenantId, CancellationToken.None);
    }

    private async Task SetInterestRateAsync(decimal rate)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();

        foreach (var product in await db.Set<SavingsProduct>().ToListAsync())
        {
            product.InterestRate = rate;
        }

        await db.SaveChangesAsync();
    }

    private static DateTimeOffset At(DateOnly date) => new(date.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

    private async Task RunInterestAsync(DateOnly today)
    {
        _now = At(today);
        await using var scope = _services.CreateAsyncScope();
        await ActivatorUtilities.CreateInstance<CalculateSavingsInterestJob>(scope.ServiceProvider).ExecuteAsync(CancellationToken.None);
    }

    private async Task AddAsync(params object[] entities)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    private async Task<Guid> OpenFixedDepositAsync(DepositProduct product, DateTimeOffset maturity)
    {
        var account = DepositAccount.Create(_member, product.Id, maturity, ActorId);
        await AddAsync(product, account);
        return account.Id;
    }

    /// <summary>Pays in a positive amount, or withdraws a negative one.</summary>
    private async Task MoveDepositAsync(Guid accountId, decimal amount)
    {
        var request = new DepositTransactionRequest(Math.Abs(amount), null);
        var result = amount > 0
            ? await SendAsync(new DepositToAccountCommand(accountId, request))
            : await SendAsync(new WithdrawFromDepositCommand(accountId, request));

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private async Task RunDepositJobsAsync(DateTimeOffset now)
    {
        _now = now;
        await using var scope = _services.CreateAsyncScope();
        await ActivatorUtilities.CreateInstance<CalculateDepositInterestJob>(scope.ServiceProvider).ProcessAsync(CancellationToken.None);
        await ActivatorUtilities.CreateInstance<ProcessDepositMaturitiesJob>(scope.ServiceProvider).ProcessAsync(CancellationToken.None);
    }

    private async Task<DepositAccount> DepositAsync(Guid accountId)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BankingDBContext>().DepositAccounts.SingleAsync(a => a.Id == accountId);
    }

    private async Task<Guid> PrepareAsync(int year, decimal rate, decimal tax, DateOnly today)
    {
        _now = At(today);
        var result = await SendAsync(new PrepareSavingsInterestCommand(new(_savings.Id, year, rate, tax)));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Data;
    }

    /// <summary>Waits until a statement in this test's database is waiting for a lock held by another transaction.</summary>
    private async Task WaitForBlockedStatementAsync(Task blocked)
    {
        await using var scope = _services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Database;
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (await database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
            .SingleAsync() == 0)
        {
            Assert.False(blocked.IsCompleted, "The second change did not wait for the first.");
            Assert.True(DateTime.UtcNow < deadline, "The second change never waited for the first.");
            await Task.Delay(20);
        }
    }

    /// <summary>Sends as someone else for this call only, so two people can act at the same moment.</summary>
    private async Task<TResponse> SendAsAsync<TResponse>(string actor, IRequest<TResponse> request)
    {
        _actingAs.Value = actor;
        return await SendAsync(request);
    }

    private async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task LockAllFundsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .ExecuteUpdateAsync(set => set.SetProperty(account => account.LockedFunds, account => account.Balance));
    }

    private async Task PurchaseSharesAsync(decimal amount, string? reference)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new PurchaseSharesCommand(_member, _shares.Id, amount, null, reference));

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private async Task DepositAsync(SavingsProduct product, decimal amount, Guid? member = null, DateOnly? on = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new DepositSavingsCommand(new DepositSavingsRequest(member ?? _member, product.Id, amount, null, null)));

        Assert.True(result.IsSuccess, result.Error?.Message);

        if (on is { } date)
        {
            var made = At(date);
            await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsTransactions
                .Where(transaction => transaction.SavingsAccountId == result.Data!.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(transaction => transaction.CreatedAt, made));
        }
    }

    private async Task WithdrawAsync(SavingsProduct product, decimal amount)
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new WithdrawSavingsCommand(new WithdrawSavingsRequest(_member, product.Id, amount, null, null)));

        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    private async Task DeliverAllAsync()
    {
        foreach (var message in _published)
        {
            await using var scope = _services.CreateAsyncScope();
            var context = Substitute.For<ConsumeContext<JournalPostingRequestedIntegrationEvent>>();
            // The message crosses the broker and the dead-letter queue as JSON.
            context.Message.Returns(JsonSerializer.Deserialize<JournalPostingRequestedIntegrationEvent>(JsonSerializer.Serialize(message))!);
            context.MessageId.Returns(Guid.CreateVersion7());
            await scope.ServiceProvider.GetRequiredService<JournalPostingRequestedConsumer>().Consume(context);
        }
    }

    private async Task<decimal> NetAsync(string accountCode)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var accountId = (await db.Set<Account>().SingleAsync(account => account.AccountCode == accountCode)).Id;

        return (await MemberMoneyJournalsAsync()).SelectMany(journal => journal.Lines)
            .Where(line => line.AccountId == accountId)
            .Sum(line => line.Debit - line.Credit);
    }

    private async Task<List<Journal>> MemberMoneyJournalsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Set<Journal>()
            .Include(journal => journal.Lines)
            .Where(journal => journal.ReferenceNumber.StartsWith("SAV-") || journal.ReferenceNumber.StartsWith("DIV-") || journal.ReferenceNumber.StartsWith("RES-") || journal.ReferenceNumber.StartsWith("SHR-")
                || journal.ReferenceNumber.StartsWith("DEP-") || journal.ReferenceNumber.StartsWith("FOSA-")
                || journal.ReferenceNumber.StartsWith("TILL-")
                || journal.ReferenceNumber.StartsWith("CASH-"))
            .ToListAsync();
    }

    private async Task<List<AccountingIntegrationError>> ErrorsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountingDBContext>().Set<AccountingIntegrationError>().ToListAsync();
    }

    private async Task MapAsync(string subject, Guid subjectId, string accountCode, string? interestAccountCode = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var account = await db.Set<Account>().SingleAsync(a => a.AccountCode == accountCode);
        var interest = await db.Set<Account>().SingleOrDefaultAsync(a => a.AccountCode == interestAccountCode);
        db.Add(new LedgerAccountMapping
        {
            TenantId = _tenantId,
            Subject = subject,
            SubjectId = subjectId,
            ControlGlAccountId = account.Id,
            InterestGlAccountId = interest?.Id,
            CreatedBy = ActorId
        });

        await db.SaveChangesAsync();
    }

    private async Task SetActiveAsync(string accountCode, bool active)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        (await db.Set<Account>().SingleAsync(a => a.AccountCode == accountCode)).IsActive = active;
        await db.SaveChangesAsync();
    }

    private ServiceProvider BuildServices()
    {
        var tenant = Substitute.For<ICurrentTenantProvider>();
        tenant.TenantId.Returns(_ => _tenantId);
        var actor = Substitute.For<ICurrentActorProvider>();
        actor.ActorId.Returns(_ => _actingAs.Value ?? _actor);

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(tenant);
        services.AddSingleton(actor);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_ => _now);
        services.AddSingleton(clock);
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped(_ => new BankingDBContext(Options<BankingDBContext>("_banking"), tenant, actor));
        services.AddScoped(_ => new AccountingDBContext(Options<AccountingDBContext>("_accounting"), tenant, actor));
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<DepositSavingsCommand>());
        services.AddSingleton<IContextEventPublisher<IBankingUnitOfWork>>(new RecordingPublisher(_published));
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        var staff = Substitute.For<IStaffUserDirectory>();
        staff.GetNamesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<string, string> { [ActorId] = "Achieng Demo", [Approver] = "Baraka Demo" });
        services.AddSingleton(staff);
        services.AddScoped<Application.Features.Shared.Actors.Contracts.Interfaces.IActorNames, Application.Features.Shared.Actors.Contracts.Implementations.ActorNames>();
        LS.Tests.Integration.TestFixtures.AnyBranchIsActive.Register(services);
        services.AddSingleton<IActorPermissions>(new ActorsWithPermissions()
            .With(Approver, "transactions.approve", "banking-transactions.reverse.approve"));

        services.AddBankingReversals();
        services.AddScoped<IPostedJournals, PostedJournals>();
        services.AddScoped<PastTransactions>();
        services.AddScoped<ILedgerSurplus, LedgerSurplusReader>();
        services.AddScoped<ILedgerPosition, LedgerPositionReader>();
        services.AddScoped<DividendRules>();
        services.AddScoped<LedgerLocks>();
        services.AddScoped<ILedgerLocks>(sp => sp.GetRequiredService<LedgerLocks>());
        services.AddScoped<IFinancialCalendar, BankingFinancialCalendar>();
        services.AddScoped<ILedgerLockCheck, SavingsInterestLockCheck>();
        services.AddScoped<ISubledgerBalances, BankingSubledgerBalances>();
        var loans = Substitute.For<ILoanOwnershipQueries>();
        loans.HasOpenLoanAsync(default, default, default).ReturnsForAnyArgs(_ => _hasLoan);
        services.AddSingleton(loans);
        services.AddScoped<ISavingsClosureCheck, OpenLoanSavingsClosureCheck>();
        var members = Substitute.For<IMemberDirectory>();
        members.CanPayInAsync(default, default, default).ReturnsForAnyArgs(_ => _canPayIn);
        members.GetNonResidentsAsync(default, default).ReturnsForAnyArgs(_ => _nonResidents);
        members.GetDisplayNamesAsync(default!, default).ReturnsForAnyArgs(_ => new Dictionary<Guid, string> { [_member] = "Wanjiru Demo" });
        members.SearchAsync(default!, default, default).ReturnsForAnyArgs(
            call => call.Arg<string>().Contains("wanjiru", StringComparison.OrdinalIgnoreCase) ? [_member] : []);

        services.AddSingleton(members);
        services.AddSingleton<LedgerSubjectCatalog>();
        services.AddSingleton<ILedgerSubjects, BankingLedgerSubjects>();
        services.AddScoped<ILedgerSubjectItems, BankingLedgerSubjectItems>();
        services.AddSingleton<IStartingAccounts, BankingStartingAccounts>();
        services.AddSingleton<IStartingAccounts, LoanStartingAccounts>();
        services.AddScoped<IWorkspaceSetup, ChartOfAccountsSetup>();
        services.AddScoped<JournalPostingRequestedConsumer>();

        var implementations = typeof(BankingDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(IBankingUnitOfWork), typeof(IAccountingUnitOfWork) }
            .SelectMany(unit => unit.GetProperties().Select(property => property.PropertyType).Append(unit)))
        {
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        return services.BuildServiceProvider();
    }

    private DbContextOptions<TContext> Options<TContext>(string suffix) where TContext : DbContext => new DbContextOptionsBuilder<TContext>().UseNpgsql(ConnectionString(suffix)).Options;

    private string ConnectionString(string suffix) =>
        new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _database + suffix }.ConnectionString;

    private sealed class RecordingPublisher(List<JournalPostingRequestedIntegrationEvent> published) : IContextEventPublisher<IBankingUnitOfWork>
    {
        public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class
        {
            if (message is JournalPostingRequestedIntegrationEvent journal)
            {
                published.Add(journal);
            }

            return Task.CompletedTask;
        }
    }
}
