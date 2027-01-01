using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Application.Features.Loans.LoanAccounts.Commands;
using LS.Application.Features.Loans.LoanAccounts.Queries;
using LS.Application.Features.Loans.LoanRepayments.Commands;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Features.Loans.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration;

// Loan interest from the nightly charge to the ledger. The loan of 200,000 is paid out on 24 November 2026 at 12% for 36 months.
public abstract partial class GuarantorReservationTests<TFixture>
{
    private DateOnly? _lockedThrough;

    [Fact]
    public async Task Interest_is_charged_once_on_each_due_date_and_missed_days_are_caught_up()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);

        _clock.Now = new(2026, 12, 23, 20, 59, 0, TimeSpan.Zero); // a minute before the 24th in Kenya
        Assert.Equal(0, await ChargeAsync(services));

        _clock.Now = _clock.Now.AddMinutes(1);
        Assert.Equal(1, await ChargeAsync(services));
        Assert.Equal(0, await ChargeAsync(services));
        await PostAllAsync(services);
        Assert.Equal((2000m, -2000m), (await NetAsync(_interestOwed), await NetAsync(_interestEarned)));

        _clock.Now = new(2027, 2, 25, 9, 0, 0, TimeSpan.Zero);
        Assert.Equal(1, await ChargeAsync(services));
        await PostAllAsync(services);
        Assert.Equal((6000m, -6000m), (await NetAsync(_interestOwed), await NetAsync(_interestEarned)));

        await using (var ledger = Ledger())
        {
            var journals = await ledger.Set<Journal>().Where(journal => journal.ReferenceNumber.Contains("-INT-")).ToListAsync();
            Assert.Equal(
                [new DateOnly(2026, 12, 24), new DateOnly(2027, 1, 24), new DateOnly(2027, 2, 24)],
                journals.Select(journal => KenyaTime.DateOf(journal.TransactionDate)).Order());
        }

        var account = await AccountAsync(services, loanId);
        Assert.Equal((200000m, 6000m, 208000m), (account.Principal, account.Interest, account.SettlementAmount));
        Assert.Equal(["Overdue", "Overdue", "Overdue", "Upcoming"], account.Instalments.Take(4).Select(instalment => instalment.Status));
        Assert.Equal(account.Instalments.Take(3).Sum(instalment => instalment.Total), account.DueNow);
        Assert.Equal(200000m, account.Instalments.Sum(instalment => instalment.Principal));
    }

    [Fact]
    public async Task A_repayment_charges_what_is_due_itself_and_reversing_it_opens_the_same_instalments()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        _clock.Now = new(2027, 1, 25, 9, 0, 0, TimeSpan.Zero);

        var before = await AccountAsync(services, loanId);
        var first = before.Instalments[0].Total;
        var repayment = await RepayAsync(services, loanId, first + 2100, "RCP-1");
        await PostAllAsync(services);

        var after = await AccountAsync(services, loanId);
        Assert.Equal(["Paid", "Overdue"], after.Instalments.Take(2).Select(instalment => instalment.Status));
        Assert.Equal((first, 2100m), (after.Instalments[0].Paid, after.Instalments[1].Paid));
        Assert.Equal(before.DueNow - first - 2100, after.DueNow);
        Assert.Equal((4000m, first - 2000 + 100), (Assert.Single(after.Payments).Interest, after.Payments[0].Principal));
        Assert.Equal((0m, after.Principal), (await NetAsync(_interestOwed), await NetAsync(_principal)));

        await ApproveReversalAsync(services, await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment));
        await PostAllAsync(services);

        var restored = await AccountAsync(services, loanId);
        Assert.Equal(before.Instalments, restored.Instalments);
        Assert.Equal((before.DueNow, before.SettlementAmount), (restored.DueNow, restored.SettlementAmount));
        Assert.True(Assert.Single(restored.Payments).IsReversed);
        Assert.Equal((4000m, 200000m, -4000m), (await NetAsync(_interestOwed), await NetAsync(_principal), await NetAsync(_interestEarned)));
    }

    [Fact]
    public async Task Reversing_a_payout_takes_back_the_interest_charged_on_it()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        _clock.Now = new(2027, 1, 25, 9, 0, 0, TimeSpan.Zero);
        await ChargeAsync(services);

        // The payout is in the ledger, but its interest is not yet.
        foreach (var journal in (await JournalsAsync()).Where(journal => !journal.Reference.Contains("-INT-", StringComparison.Ordinal)))
        {
            await PostAsync(services, journal);
        }

        Assert.Contains("not in the ledger yet", (await AskAsync(services, LoanTransactionKind.Disbursement, loanId)).Error?.Message, StringComparison.Ordinal);

        await PostAllAsync(services);
        await ApproveReversalAsync(services, await RequestReversalAsync(services, LoanTransactionKind.Disbursement, loanId));
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Uncommit")));
        await PostAllAsync(services);

        Assert.Equal((LoanStatus.Approved, 200000m), await StateAsync(loanId));
        Assert.Equal((0m, 0m, 0m), (await NetAsync(_interestOwed), await NetAsync(_interestEarned), await NetAsync(_principal)));
        Assert.Equal(0, await ChargeAsync(services));
        Assert.False((await SendAsync(services, new GetLoanAccountQuery(loanId))).IsSuccess);
    }

    [Fact]
    public async Task A_recovery_pays_overdue_principal_and_leaves_the_interest_to_the_borrower()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        _clock.Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);
        await RecoverAsync(services, loanId, 100000);
        await PostAllAsync(services);

        var account = await AccountAsync(services, loanId);
        Assert.Equal((100000m, 2000m, 2000m), (account.Principal, account.Interest, account.DueNow));
        Assert.Equal((100000m, 2000m), (await NetAsync(_principal), await NetAsync(_interestOwed)));

        // January began owing 200,000, before the recovery.
        Assert.Equal(104000m, account.SettlementAmount);
    }

    [Fact]
    public async Task A_year_with_uncharged_interest_cannot_be_locked_and_late_interest_is_not_posted_in_a_locked_one()
    {
        await using var services = Services();
        await PaidOutLoanAsync(services);
        _clock.Now = new(2027, 1, 25, 9, 0, 0, TimeSpan.Zero);

        Assert.True(Assert.Single(await ProblemsAsync()).Blocks);

        _lockedThrough = new DateOnly(2026, 12, 31);
        await ChargeAsync(services);
        Assert.Empty(await ProblemsAsync());

        await using var loans = Loans();
        var charged = await loans.LoanRepaymentSchedules.AsNoTracking().Where(s => s.ChargedOn != null).OrderBy(s => s.InstallmentNumber).ToListAsync();
        Assert.Equal([new DateOnly(2027, 1, 25), new DateOnly(2027, 1, 24)], charged.Select(s => s.ChargedOn!.Value));

        async Task<IReadOnlyList<LedgerLockProblem>> ProblemsAsync()
        {
            await using var scope = services.CreateAsyncScope();
            return await scope.ServiceProvider.GetServices<ILedgerLockCheck>().OfType<LoanInterestLockCheck>().Single()
                .FindProblemsAsync(new FinancialYear(2026, 12), CancellationToken.None);
        }
    }

    [Fact]
    public async Task Charging_and_paying_at_the_same_time_charges_each_month_once()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        _clock.Now = new(2027, 1, 25, 9, 0, 0, TimeSpan.Zero);

        await Task.WhenAll(
            ChargeAsync(services),
            ChargeAsync(services),
            RepayAsync(services, loanId, 1000, "RCP-1"));

        await using var loans = Loans();
        var loan = await loans.LoanApplications.AsNoTracking().SingleAsync();
        Assert.Equal((200000m, 3000m), (loan.OutstandingPrincipal, loan.OutstandingInterest));
        Assert.Equal(2, (await JournalsAsync()).Count(journal => journal.Reference.Contains("-INT-", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_payment_above_what_settles_the_loan_is_refused_and_changes_nothing()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        _clock.Now = new(2027, 1, 25, 9, 0, 0, TimeSpan.Zero);

        var refused = await SendAsync(services, new ProcessRepaymentCommand { LoanApplicationId = loanId, Amount = 206000.01m, ReceiptNumber = "RCP-1" });
        Assert.Contains("KES 206,000.00 settles", refused.Error?.Message, StringComparison.Ordinal);

        await using (var loans = Loans())
        {
            Assert.Equal(0, (await loans.LoanApplications.AsNoTracking().SingleAsync()).OutstandingInterest);
            Assert.False(await loans.LoanRepaymentSchedules.AnyAsync(s => s.ChargedOn != null));
        }

        await RepayAsync(services, loanId, 206000, "RCP-1");
        Assert.Equal((LoanStatus.Closed, 0m), await StateAsync(loanId));
        await PostAllAsync(services);
        Assert.Equal((0m, 0m, 6000m), (await NetAsync(_principal), await NetAsync(_interestOwed), await NetAsync(_cash)));
    }

    private static async Task<int> ChargeAsync(ServiceProvider services)
    {
        var charged = await SendAsync(services, new ChargeLoanInterestCommand());
        Assert.True(charged.IsSuccess, charged.Error?.Message);
        return charged.Data;
    }

    private static async Task<LoanAccountResponse> AccountAsync(ServiceProvider services, Guid loanId)
    {
        var account = await SendAsync(services, new GetLoanAccountQuery(loanId));
        Assert.True(account.IsSuccess, account.Error?.Message);
        return account.Data!;
    }
}
