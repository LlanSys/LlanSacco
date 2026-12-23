using LS.Application.Features.Banking.Deposits.Commands;
using LS.Application.Features.Banking.Dividends.Commands;
using LS.Application.Features.Banking.FOSA.Commands;
using LS.Application.Features.Banking.Reversals.Commands;
using LS.Application.Features.Banking.Reversals.Queries;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Shares.Commands;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Banking.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration;

/// <summary>Reversals of Banking transactions: balances, linked transactions and the ledger all return to what they were.</summary>
public sealed partial class SavingsLedgerPostingTests
{
    [Fact]
    public async Task A_reversed_savings_deposit_leaves_no_money_in_the_account_or_the_ledger()
    {
        await PayAsync(1000, "RCPT-1");
        await DeliverAllAsync();
        var deposit = await SavingsTransactionAsync(SavingsTransactionType.Deposit);

        // A mapping changed since then must not send the reversal elsewhere. Only the reversal is delivered from here on.
        _published.Clear();
        await MapAsync(LS.Application.Features.Banking.Ledger.BankingLedgerSubjects.SavingsProduct, _savings.Id, "2100");
        await ReverseBankingAsync(BankingTransactionKind.SavingsDeposit, deposit.Id);
        await DeliverAllAsync();
        await DeliverAllAsync(); // a redelivery posts nothing more

        Assert.Empty(await ErrorsAsync());
        Assert.Equal((0m, 0m, 0m), (await NetAsync("2010"), await NetAsync("1010"), await NetAsync("2100")));
        Assert.Equal(0m, (await SavingsAccountAsync()).Balance);

        var journals = (await MemberMoneyJournalsAsync()).ToDictionary(journal => journal.ReferenceNumber, StringComparer.Ordinal);
        var original = journals[$"SAV-DEP-{deposit.Id:N}"];
        var offset = journals[$"SAV-DEP-{deposit.Id:N}-REV"];
        Assert.Equal((original.Id, "banking"), (offset.ReversalOfJournalId, offset.SourceModule));
        Assert.Contains("Wrong member", offset.Description, StringComparison.Ordinal);

        var linked = await SavingsTransactionAsync(SavingsTransactionType.DepositReversal);
        Assert.Equal((deposit.Id, 1000m, Approver), (linked.ReversalOfId, linked.Amount, linked.CreatedBy));

        // Reversed once, and the receipt can be recorded again for the right member.
        Assert.Equal(ErrorType.Conflict, (await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id)).Error?.Type);
        await PayAsync(1000, "RCPT-1");
        Assert.Equal(1000m, (await SavingsAccountAsync()).Balance);
    }

    [Fact]
    public async Task A_reversed_withdrawal_returns_its_fee_and_reopens_a_closed_account()
    {
        await PayAsync(1000, null);
        await WithdrawAsync(_savings, 300);
        var withdrawal = await SavingsTransactionAsync(SavingsTransactionType.Withdrawal);
        Assert.Equal(withdrawal.Id, (await SavingsTransactionAsync(SavingsTransactionType.Fee)).ParentTransactionId);
        await DeliverAllAsync();

        await ReverseBankingAsync(BankingTransactionKind.SavingsWithdrawal, withdrawal.Id);
        await DeliverAllAsync();
        Assert.Equal((-1000m, 1000m, 0m), (await NetAsync("2010"), await NetAsync("1010"), await NetAsync("4100")));

        var account = await SavingsAccountAsync();
        Assert.Equal(1000m, account.Balance);
        var left = await SendAsync(new CloseSavingsAccountCommand(account.Id, new("Left")));
        Assert.True(left.IsSuccess, left.Error?.Message);
        await DeliverAllAsync();
        var payout = await SavingsTransactionAsync(SavingsTransactionType.Withdrawal, t => t.ReversedAt == null);
        await ReverseBankingAsync(BankingTransactionKind.SavingsWithdrawal, payout.Id);

        account = await SavingsAccountAsync();
        Assert.Equal((1000m, true), (account.Balance, account.IsActive));
        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task A_deposit_already_spent_or_guaranteeing_a_loan_is_not_reversed()
    {
        await PayAsync(1000, null);
        var deposit = await SavingsTransactionAsync(SavingsTransactionType.Deposit);

        var unposted = await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id);
        Assert.Contains("not in the ledger yet", unposted.Error!.Message, StringComparison.Ordinal);

        await DeliverAllAsync();
        await LockAllFundsAsync();
        Assert.Contains("guarantees loans", (await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id)).Error!.Message, StringComparison.Ordinal);

        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
                .ExecuteUpdateAsync(set => set.SetProperty(account => account.LockedFunds, 0m));
        }

        // Checked again on approval, because the member can spend the money in between.
        var request = await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id);
        Assert.True(request.IsSuccess, request.Error?.Message);
        await WithdrawAsync(_savings, 100);
        _published.Clear();

        var refused = await ApproveReversalAsync(request.Data);
        Assert.Equal(ErrorType.BusinessRule, refused.Error?.Type);
        Assert.Contains("already used part of this money", refused.Error!.Message, StringComparison.Ordinal);
        Assert.Empty(_published);
        Assert.Equal(875m, (await SavingsAccountAsync()).Balance);
        Assert.Equal(BankingReversalStatus.Pending, (await ReversalAsync(request.Data)).Status);
    }

    [Fact]
    public async Task Nobody_decides_a_reversal_they_asked_for_or_of_a_transaction_they_recorded()
    {
        const string Requester = "00000000-0000-0000-0000-000000000009";
        await PayAsync(1000, null);
        await DeliverAllAsync();
        var deposit = await SavingsTransactionAsync(SavingsTransactionType.Deposit);
        _actor = Requester;
        var request = (await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id)).Data;
        Assert.Equal(ErrorType.Conflict, (await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id)).Error?.Type);

        foreach (var person in new[] { Requester, ActorId })
        {
            _actor = person;
            Assert.Equal(ErrorType.Forbidden, (await SendAsync(new ApproveBankingReversalCommand(request, null))).Error?.Type);
            Assert.Equal(ErrorType.Forbidden, (await SendAsync(new RejectBankingReversalCommand(request, "No"))).Error?.Type);
        }

        Assert.Equal(ErrorType.Forbidden, (await SendAsync(new WithdrawBankingReversalCommand(request, "Not mine"))).Error?.Type);
        _actor = Approver;
        Assert.True((await SendAsync(new RejectBankingReversalCommand(request, " It is right. "))).IsSuccess);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new ApproveBankingReversalCommand(request, null))).Error?.Type);
        var rejected = await ReversalAsync(request);
        Assert.Equal((BankingReversalStatus.Rejected, Approver, "It is right."), (rejected.Status, rejected.DecidedBy, rejected.DecisionReason));

        // Refused or withdrawn, it can be asked for again.
        _actor = Requester;
        request = (await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id)).Data;
        Assert.True((await SendAsync(new WithdrawBankingReversalCommand(request, "Found the slip"))).IsSuccess);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new WithdrawBankingReversalCommand(request, "Again"))).Error?.Type);
        Assert.True((await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit.Id)).IsSuccess);
        Assert.Equal(1000m, (await SavingsAccountAsync()).Balance);

        // Whoever cannot approve sees only their own requests.
        Assert.Single((await SendAsync(new GetBankingReversalsQuery(new()))).Data!.Items);
        Assert.Equal(3, (await SendAsync(new GetBankingReversalsQuery(new() { PendingOnly = false }))).Data!.TotalRecords);
        _actor = ActorId;
        Assert.Empty((await SendAsync(new GetBankingReversalsQuery(new()))).Data!.Items);
        _actor = Approver;
        var waiting = Assert.Single((await SendAsync(new GetBankingReversalsQuery(new()))).Data!.Items);
        Assert.Equal(
            ("Savings deposit", "Wanjiru Demo", "Achieng Demo", null, false),
            (waiting.Title, waiting.Member, waiting.RecordedBy, waiting.WhyYouCannotDecide, waiting.CanWithdraw));
    }

    [Fact]
    public async Task Two_people_approving_at_once_reverse_a_transaction_once()
    {
        await PayAsync(1000, null);
        await PayAsync(1000, null);
        await DeliverAllAsync();
        Guid deposit;

        await using (var scope = _services.CreateAsyncScope())
        {
            deposit = await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsTransactions.Select(t => t.Id).FirstAsync();
        }

        var request = (await RequestAsync(BankingTransactionKind.SavingsDeposit, deposit)).Data;
        _published.Clear();
        var approve = new ApproveBankingReversalCommand(request, null);
        var results = await Task.WhenAll(
            SendAsAsync(Approver, approve),
            SendAsAsync("00000000-0000-0000-0000-000000000004", approve),
            SendAsAsync("00000000-0000-0000-0000-000000000005", approve));

        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(ErrorType.Conflict, result.Error?.Type));
        Assert.Equal(1000m, (await SavingsAccountAsync()).Balance);

        await using var check = _services.CreateAsyncScope();
        Assert.Equal(1, await check.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsTransactions.CountAsync(t => t.ReversalOfId == deposit));
    }

    [Fact]
    public async Task Shares_bought_in_error_are_taken_back_to_zero_but_never_below_the_minimum()
    {
        var product = ShareProduct.Create("Core", "CORE", 100, 5, ActorId);
        await AddAsync(product);
        async Task<Guid> BuyAsync(decimal amount)
        {
            var bought = await SendAsync(new PurchaseSharesCommand(_member, product.Id, amount, null, null));
            Assert.True(bought.IsSuccess, bought.Error?.Message);
            await using var scope = _services.CreateAsyncScope();
            return (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().ShareTransactions
                .OrderByDescending(t => t.CreatedAt)
                .FirstAsync(t => t.TransactionType == ShareTransactionType.Purchase)).Id;
        }

        var first = await BuyAsync(500);
        var second = await BuyAsync(100);
        await DeliverAllAsync();

        // Six shares less five leaves one, below the minimum of five.
        Assert.Contains("below the minimum", (await RequestAsync(BankingTransactionKind.SharePurchase, first)).Error!.Message, StringComparison.Ordinal);
        await ReverseBankingAsync(BankingTransactionKind.SharePurchase, second);
        await ReverseBankingAsync(BankingTransactionKind.SharePurchase, first);
        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        Assert.Equal((0m, 0m), (await NetAsync("3000"), await NetAsync("1010")));

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
            Assert.Equal((0, 0m), await db.ShareAccounts.Select(a => new ValueTuple<int, decimal>(a.TotalShares, a.TotalValue)).SingleAsync());
            var purchase = await db.ShareTransactions.SingleAsync(t => t.Id == first);
            var linked = await db.ShareTransactions.SingleAsync(t => t.ReversalOfId == first);
            Assert.Equal((purchase.TransactionDate, ShareTransactionType.PurchaseReversal), (linked.TransactionDate, linked.TransactionType)); // earns nothing
        }

        var third = await BuyAsync(1000);
        await DeliverAllAsync();
        var transfer = await SendAsync(new TransferSharesCommand(_member, Guid.CreateVersion7(), product.Id, 5, null));
        Assert.True(transfer.IsSuccess, transfer.Error?.Message);
        Assert.Contains("transferred shares", (await RequestAsync(BankingTransactionKind.SharePurchase, third)).Error!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(EarlyWithdrawalPenaltyStrategy.FlatPercentage)]
    [InlineData(EarlyWithdrawalPenaltyStrategy.InterestForfeiture)]
    [InlineData(EarlyWithdrawalPenaltyStrategy.ProRataInterestReduction)]
    public async Task A_reversed_deposit_withdrawal_leaves_the_interest_as_if_it_never_happened(EarlyWithdrawalPenaltyStrategy strategy)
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

        await MoveDepositOnAsync(account, 10000, opened);
        await RunDepositJobsAsync(opened);
        await MoveDepositOnAsync(account, -500, opened.AddDays(3));
        await RunDepositJobsAsync(opened.AddDays(5));
        await DeliverAllAsync();

        var withdrawal = await DepositTransactionAsync(DepositTransactionType.Withdrawal);
        var deposit = await DepositTransactionAsync(DepositTransactionType.Deposit);
        Assert.Contains("latest transaction", (await RequestAsync(BankingTransactionKind.TermDeposit, deposit)).Error!.Message, StringComparison.Ordinal);

        await ReverseBankingAsync(BankingTransactionKind.TermDepositWithdrawal, withdrawal);
        await DeliverAllAsync();
        var restored = await DepositAsync(account);
        Assert.Equal((10000m, 60m), (restored.Balance, restored.AccruedInterest)); // six days at 10
        Assert.Equal((0m, 60m, -60m), (await NetAsync("4200"), await NetAsync("5200"), await NetAsync("2410")));
        await AssertLedgerAgreesAsync();

        // Now the deposit is the latest that stands, and nothing remains once it is reversed.
        await ReverseBankingAsync(BankingTransactionKind.TermDeposit, deposit);
        await DeliverAllAsync();
        var emptied = await DepositAsync(account);
        Assert.Equal((0m, 0m), (emptied.Balance, emptied.AccruedInterest));
        Assert.Equal((0m, 0m, 0m, 0m), (await NetAsync("2020"), await NetAsync("5200"), await NetAsync("2410"), await NetAsync("1010")));
        Assert.Empty(await ErrorsAsync());
        await AssertLedgerAgreesAsync();
    }

    [Fact]
    public async Task A_reversed_payment_into_a_deposit_takes_its_interest_with_it()
    {
        var opened = new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);
        var account = await OpenFixedDepositAsync(
            new() { Name = "Fixed", Code = "FIX", InterestRate = 36.5m, Type = DepositType.Recurring, CreatedBy = ActorId }, opened.AddDays(10));

        await MoveDepositOnAsync(account, 10000, opened);
        await MoveDepositOnAsync(account, 5000, opened.AddDays(2));
        await RunDepositJobsAsync(opened.AddDays(4));
        await DeliverAllAsync();
        var second = await DepositTransactionAsync(DepositTransactionType.Deposit, 5000);

        _now = opened.AddDays(6); // the last day accrues first
        await ReverseBankingAsync(BankingTransactionKind.TermDeposit, second);
        await DeliverAllAsync();
        var left = await DepositAsync(account);
        Assert.Equal((10000m, 60m), (left.Balance, left.AccruedInterest)); // six days on 10,000 alone
        Assert.Equal(60m, await NetAsync("5200"));
        await AssertLedgerAgreesAsync();

        // Paid interest was worked out from the balance, so the first payment stays once the deposit matures.
        await RunDepositJobsAsync(opened.AddDays(12));
        await DateDepositRowsAsync(account, opened.AddDays(12));
        await DeliverAllAsync();
        var first = await DepositTransactionAsync(DepositTransactionType.Deposit, 10000);
        Assert.Contains("matured", (await RequestAsync(BankingTransactionKind.TermDeposit, first)).Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_fixed_deposit_can_be_paid_again_after_its_payment_is_reversed()
    {
        var account = await OpenFixedDepositAsync(new() { Name = "Fixed", Code = "FIX", TermMonths = 6, CreatedBy = ActorId }, _now);
        await MoveDepositAsync(account, 5000);
        await DeliverAllAsync();
        await ReverseBankingAsync(BankingTransactionKind.TermDeposit, await DepositTransactionAsync(DepositTransactionType.Deposit));

        await MoveDepositAsync(account, 7000);
        Assert.Equal(7000m, (await DepositAsync(account)).Balance);
    }

    [Fact]
    public async Task Counter_cash_is_reversed_through_a_till_that_is_open_and_holds_it()
    {
        var account = FosaAccount.Create(_member, "FOSA-1", ActorId);
        var first = OpenTill("Till 1");
        var second = OpenTill("Till 2");
        await AddAsync(account, first, second);
        async Task<Guid> CashAsync(OtcTransactionType type, decimal amount, string reference)
        {
            var result = await SendAsync(new OverTheCounterTransactionCommand(first.Id, account.Id, type, amount, reference));
            Assert.True(result.IsSuccess, result.Error?.Message);
            await using var scope = _services.CreateAsyncScope();
            return (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().FosaTransactions
                .SingleAsync(t => t.Reference == reference && t.ReversedAt == null)).Id;
        }

        var deposit = await CashAsync(OtcTransactionType.CashDeposit, 1000, "R1");
        var withdrawal = await CashAsync(OtcTransactionType.CashWithdrawal, 300, "R2");
        await DeliverAllAsync();
        Assert.Contains("already used", (await RequestAsync(BankingTransactionKind.CounterDeposit, deposit)).Error!.Message, StringComparison.Ordinal);
        await ReverseBankingAsync(BankingTransactionKind.CounterWithdrawal, withdrawal); // its own till, still open

        var request = (await RequestAsync(BankingTransactionKind.CounterDeposit, deposit)).Data;
        Assert.True((await SendAsync(new CloseTillCommand(first.Id, new(1, 0, 0, 0, 0, 0, 0, 0, 0), "end of day"))).IsSuccess);
        Assert.Contains("till that is open", (await ApproveReversalAsync(request)).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("holds only", (await ApproveReversalAsync(request, second.Id)).Error!.Message, StringComparison.Ordinal);
        Assert.Equal("Till 2", Assert.Single((await SendAsync(new GetReversalTillsQuery())).Data!).Name);

        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
            await db.TellerTills.Where(t => t.Id == second.Id).ExecuteUpdateAsync(set => set.SetProperty(t => t.CurrentBalance, 1200m));
        }

        var approved = await ApproveReversalAsync(request, second.Id);
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        Assert.Equal((0m, 0m), (await NetAsync("2010"), await NetAsync("1000")));

        await using var check = _services.CreateAsyncScope();
        var banking = check.ServiceProvider.GetRequiredService<BankingDBContext>();
        Assert.Equal(0m, (await banking.FosaAccounts.SingleAsync()).Balance);
        Assert.Equal([1000m, 200m], await banking.TellerTills.OrderBy(t => t.TillName).Select(t => t.CurrentBalance).ToListAsync());
        Assert.Equal(1000m, (await banking.TillBalancingRecords.SingleAsync()).PhysicalCount); // the count stands
        Assert.Equal(second.Id, (await banking.FosaTransactions.SingleAsync(t => t.ReversalOfId == deposit)).TellerTillId);
    }

    [Theory]
    [InlineData("BankToVault", BankingTransactionKind.BankToVault, 5000, 0)]
    [InlineData("VaultToBank", BankingTransactionKind.VaultToBank, 2000, 5000)]
    public async Task Cash_moved_to_or_from_the_bank_is_moved_back(string type, BankingTransactionKind kind, decimal amount, decimal expectedInVault)
    {
        var vault = (await SendAsync(new CreateVaultCommand(new("Main")))).Data;
        var collect = Guid.CreateVersion7();
        Assert.True((await SendAsync(new MoveCashCommand(new(collect, "BankToVault", vault, null, 5000, "SLIP-1")))).IsSuccess);
        var movement = collect;

        if (type is "VaultToBank")
        {
            movement = Guid.CreateVersion7();
            Assert.True((await SendAsync(new MoveCashCommand(new(movement, type, vault, null, amount, "SLIP-2")))).IsSuccess);
        }

        await DeliverAllAsync();

        if (type is "VaultToBank")
        {
            Assert.Contains("Main holds only", (await RequestAsync(BankingTransactionKind.BankToVault, collect)).Error!.Message, StringComparison.Ordinal);
        }

        await ReverseBankingAsync(kind, movement);
        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        Assert.Equal((expectedInVault, -expectedInVault), (await NetAsync("1000"), await NetAsync("1010")));

        await using var scope = _services.CreateAsyncScope();
        Assert.Equal(expectedInVault, (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().Vaults.SingleAsync()).CurrentBalance);
        Assert.False((await SendAsync(new MoveCashCommand(new(Guid.CreateVersion7(), "BankToVaultReversal", vault, null, 1, "X")))).IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_reversal_counts_from_the_original_day_until_that_year_has_an_interest_run(bool isSettled)
    {
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        await DeliverAllAsync();

        if (isSettled)
        {
            await PrepareAsync(2025, 8, 5, new DateOnly(2026, 2, 1));
        }

        _now = At(new DateOnly(2026, 2, 10));
        await ReverseBankingAsync(BankingTransactionKind.SavingsDeposit, (await SavingsTransactionAsync(SavingsTransactionType.Deposit)).Id);
        var reversal = await SavingsTransactionAsync(SavingsTransactionType.DepositReversal);
        Assert.Equal(isSettled ? _now : At(new DateOnly(2025, 3, 1)), reversal.EffectiveAt);

        if (!isSettled)
        {
            // The two together earned nothing, so there is nothing to pay.
            var run = await SendAsync(new PrepareSavingsInterestCommand(new(_savings.Id, 2025, 8, 5)));
            await using var scope = _services.CreateAsyncScope();
            Assert.True(
                !run.IsSuccess || await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsInterestRuns.AllAsync(r => r.TotalInterest == 0));
        }
    }

    [Fact]
    public async Task A_reversal_is_posted_today_when_the_year_of_the_original_is_locked()
    {
        await DepositAsync(_savings, 1000, on: new DateOnly(2025, 3, 1));
        _published[0] = _published[0] with { OccurredAt = At(new DateOnly(2025, 3, 1)) };
        await DeliverAllAsync();
        _now = At(new DateOnly(2026, 2, 1));
        var locked = await LockAsync(2025);
        Assert.True(locked.IsSuccess, locked.Error?.Message);

        await ReverseBankingAsync(BankingTransactionKind.SavingsDeposit, (await SavingsTransactionAsync(SavingsTransactionType.Deposit)).Id);
        await DeliverAllAsync();
        Assert.Empty(await ErrorsAsync());
        Assert.Equal(0m, await NetAsync("2010"));
        Assert.Contains(await MemberMoneyJournalsAsync(), journal => journal.ReversalOfJournalId is not null && journal.TransactionDate == _now);
    }

    [Fact]
    public async Task The_list_shows_every_kind_of_transaction_and_why_some_stay()
    {
        await PayAsync(1000, "RCPT-LIST");
        await PayAsync(400, "CHK:2026-01");
        await WithdrawAsync(_savings, 300);
        await PurchaseSharesAsync(500, "SH-1");
        var deposit = await OpenFixedDepositAsync(new() { Name = "Holiday", Code = "HOL", Type = DepositType.Recurring, CreatedBy = ActorId }, _now.AddYears(1));
        await MoveDepositAsync(deposit, 700);
        var vault = (await SendAsync(new CreateVaultCommand(new("Main")))).Data;
        var account = FosaAccount.Create(_member, "FOSA-1", ActorId);
        var till = OpenTill("Till 1");
        await AddAsync(account, till);
        Assert.True((await SendAsync(new MoveCashCommand(new(Guid.CreateVersion7(), "BankToVault", vault, null, 5000, "SLIP-1")))).IsSuccess);
        Assert.True((await SendAsync(new OverTheCounterTransactionCommand(till.Id, account.Id, OtcTransactionType.CashDeposit, 1000, "R1"))).IsSuccess);
        Assert.True((await SendAsync(new CloseTillCommand(till.Id, new(0, 0, 0, 0, 0, 0, 0, 0, 990), "short"))).IsSuccess);
        await DeliverAllAsync();

        var all = await ListAsync(new() { PageSize = 100 });
        Assert.Equal(all.TotalRecords, all.Items.Count);
        Assert.Equal(all.Items.OrderByDescending(t => t.RecordedAt).Select(t => t.RecordedAt), all.Items.Select(t => t.RecordedAt));
        Dictionary<string, string?> why = all.Items.Where(t => t.Reference is not "CHK:2026-01").ToDictionary(t => t.Kind, t => t.WhyNotReversible);
        Assert.Equal(
            ["BankToVault", "CounterDeposit", "SavingsDeposit", "SavingsWithdrawal", "SharePurchase", "TermDeposit"],
            why.Where(kind => kind.Value is null).Select(kind => kind.Key).Order(StringComparer.Ordinal));

        Assert.Contains("withdrawal is reversed", why["SavingsFee"], StringComparison.Ordinal);
        Assert.Contains("next count", why["TillVariance"], StringComparison.Ordinal);

        var checkoff = Assert.Single((await ListAsync(new() { Search = "chk:2026" })).Items);
        Assert.Contains("checkoff", checkoff.WhyNotReversible, StringComparison.Ordinal);
        Assert.Contains("checkoff", (await RequestAsync(BankingTransactionKind.SavingsDeposit, checkoff.Id)).Error!.Message, StringComparison.Ordinal);

        Assert.Equal(7, (await ListAsync(new() { Search = "Wanjiru" })).TotalRecords);
        Assert.Equal(2, (await ListAsync(new() { Kind = "SavingsDeposit" })).TotalRecords);
        Assert.Empty((await ListAsync(new() { To = new DateOnly(2020, 1, 1) })).Items);
        Assert.Empty((await ListAsync(new() { Search = "%" })).Items);
        var page = await ListAsync(new() { Page = 2, PageSize = 2 });
        Assert.Equal(all.Items.Skip(2).Take(2).Select(t => t.Id), page.Items.Select(t => t.Id));

        var receipt = Assert.Single((await ListAsync(new() { Search = "RCPT-LIST" })).Items);
        Assert.Equal(("Savings deposit", "Wanjiru Demo", "Ordinary", "Recorded"), (receipt.Title, receipt.Member, receipt.Account, receipt.Status));
        var request = (await RequestAsync(BankingTransactionKind.SavingsDeposit, receipt.Id)).Data;
        Assert.Equal("ReversalPending", Assert.Single((await ListAsync(new() { Search = "RCPT-LIST" })).Items).Status);
        Assert.True((await ApproveReversalAsync(request)).IsSuccess);
        Assert.Equal("Reversed", Assert.Single((await ListAsync(new() { Search = "RCPT-LIST", Kind = "SavingsDeposit" })).Items).Status);
        var reversal = Assert.Single((await ListAsync(new() { Kind = "Reversal" })).Items);
        Assert.Contains("cannot be reversed", reversal.WhyNotReversible, StringComparison.Ordinal);
        Assert.False((await RequestAsync(BankingTransactionKind.Reversal, reversal.Id)).IsSuccess);
        Assert.False((await RequestAsync(BankingTransactionKind.SavingsDeposit, reversal.Id)).IsSuccess); // named as another kind
    }

    [Fact]
    public async Task Past_transactions_skip_the_reversal_of_counter_cash()
    {
        var account = FosaAccount.Create(_member, "FOSA-1", ActorId);
        var till = OpenTill("Till 1");
        await AddAsync(account, till);
        Assert.True((await SendAsync(new OverTheCounterTransactionCommand(till.Id, account.Id, OtcTransactionType.CashDeposit, 1000, "R1"))).IsSuccess);
        await DeliverAllAsync();
        await using var scope = _services.CreateAsyncScope();
        var deposit = (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().FosaTransactions.SingleAsync()).Id;
        await ReverseBankingAsync(BankingTransactionKind.CounterDeposit, deposit);
        await DeliverAllAsync();

        var from = DateTimeOffset.UtcNow.AddDays(-2);
        _now = DateTimeOffset.UtcNow.AddHours(2);
        Assert.Empty((await SendAsync(new LS.Application.Features.Banking.Ledger.Queries.GetPastTransactionsQuery(from))).Data!);
    }

    private static TellerTill OpenTill(string name)
    {
        var till = TellerTill.Create(name, 10000, ActorId);
        till.Status = TillStatus.Open;
        return till;
    }

    private async Task PayAsync(decimal amount, string? reference)
    {
        var paid = await SendAsync(new DepositSavingsCommand(new(_member, _savings.Id, amount, null, reference)));
        Assert.True(paid.IsSuccess, paid.Error?.Message);
    }

    private Task<AppResponse<Guid>> RequestAsync(BankingTransactionKind kind, Guid transactionId) =>
        SendAsync(new RequestBankingReversalCommand(new(transactionId, kind.ToString(), "Wrong member")));

    private async Task<AppResponse<bool>> ApproveReversalAsync(Guid reversalId, Guid? tillId = null)
    {
        var actor = _actor;
        _actor = Approver;
        var result = await SendAsync(new ApproveBankingReversalCommand(reversalId, tillId));
        _actor = actor;
        return result;
    }

    private async Task ReverseBankingAsync(BankingTransactionKind kind, Guid transactionId)
    {
        var request = await RequestAsync(kind, transactionId);
        Assert.True(request.IsSuccess, request.Error?.Message);
        var approved = await ApproveReversalAsync(request.Data);
        Assert.True(approved.IsSuccess, approved.Error?.Message);
    }

    private async Task<PagedResponse<BankingTransactionResponse, Guid>> ListAsync(BankingTransactionsRequest request)
    {
        var response = await SendAsync(new GetBankingTransactionsQuery(request));
        Assert.True(response.IsSuccess, response.Error?.Message);
        return response.Data!;
    }

    private async Task<BankingReversal> ReversalAsync(Guid id)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BankingDBContext>().BankingReversals.SingleAsync(r => r.Id == id);
    }

    private async Task<SavingsAccount> SavingsAccountAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts.SingleAsync();
    }

    private async Task<SavingsTransaction> SavingsTransactionAsync(
        SavingsTransactionType type, System.Linq.Expressions.Expression<Func<SavingsTransaction, bool>>? where = null)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsTransactions
            .Where(where ?? (_ => true))
            .SingleAsync(t => t.Type == type);
    }

    private async Task<Guid> DepositTransactionAsync(DepositTransactionType type, decimal? amount = null)
    {
        await using var scope = _services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().DepositTransactions
            .SingleAsync(t => t.Type == type && (amount == null || t.Amount == amount))).Id;
    }

    /// <summary>Moves deposit money on a given day, and records it on that day too: the rows take the computer's clock.</summary>
    private async Task MoveDepositOnAsync(Guid accountId, decimal amount, DateTimeOffset moment)
    {
        _now = moment;
        await MoveDepositAsync(accountId, amount);
        await DateDepositRowsAsync(accountId, moment);
    }

    private async Task DateDepositRowsAsync(Guid accountId, DateTimeOffset moment)
    {
        var testYears = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().DepositTransactions
            .Where(t => t.DepositAccountId == accountId && t.CreatedAt < testYears)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.CreatedAt, moment));
    }
}
