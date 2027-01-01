using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Banking.Reversals;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Loans.Guarantors.Commands;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Application.Features.Loans.LoanApplications.Commands;
using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Loans.LoanRepayments.Commands;
using LS.Application.Features.Loans.Reversals;
using LS.Application.Features.Loans.Reversals.Commands;
using LS.Application.Features.Loans.Reversals.Queries;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Implementations;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.Banking.GuarantorReservations.Enums;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Common;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Banking.DataContext;
using LS.Persistence.Features.Loans.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

// Reversing loan transactions, with Loans, Banking and Accounting each on a database of their own.
public abstract partial class GuarantorReservationTests<TFixture>
{
    private const string RecoveryApprover = "00000000-0000-0000-0000-000000000002";
    private const string FinanceManager = "00000000-0000-0000-0000-000000000009";

    private Account _principal = null!;
    private Account _deposits = null!;
    private Account _cash = null!;
    private Account _interestOwed = null!;
    private Account _interestEarned = null!;

    /// <summary>200,000 and the first month's interest at 12% a year.</summary>
    private const decimal Settlement = 202000;

    private void AddReversals(IServiceCollection services)
    {
        services.AddBankingReversals();
        services.AddLoanAccounts();
        services.AddLoanReversals();
        var locks = Substitute.For<ILedgerLocks>();
        locks.GetLockedThroughAsync(default).ReturnsForAnyArgs(_ => _lockedThrough);
        services.AddSingleton(locks);
        services.AddScoped<IPostedJournals, PostedJournals>();
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddSingleton<IActorPermissions>(new ActorsWithPermissions().With(FinanceManager, "loans-transactions.reverse.approve"));
        services.AddScoped<IActorNames, ActorNames>();

        var staff = Substitute.For<IStaffUserDirectory>();
        staff.GetNamesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<string, string> { [ActorId] = "Achieng Demo", [RecoveryApprover] = "Cherono Demo", [FinanceManager] = "Baraka Demo" });
        services.AddSingleton(staff);

        var members = Substitute.For<IMemberDirectory>();
        members.GetDisplayNamesAsync(default!, default).ReturnsForAnyArgs(
            call => call.Arg<IReadOnlyCollection<Guid>>().ToDictionary(id => id, _ => "Wanjiru Demo"));

        members.SearchAsync(default!, default, default).ReturnsForAnyArgs([]);
        services.AddSingleton(members);
    }

    [Fact]
    public async Task Reversing_the_repayment_that_closed_a_loan_opens_it_and_holds_what_the_guarantors_still_have()
    {
        await using var services = Services();
        var (loanId, first, second) = await PaidOutLoanAsync(services);
        var repayment = await RepayAsync(services, loanId, Settlement, "RCP-1");
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Release")));
        await PostAllAsync(services);
        Assert.Equal((0m, 2000m), (await NetAsync(_principal), await NetAsync(_cash)));

        // One guarantor has used most of the savings the closed loan released.
        await using (var bank = Bank())
        {
            (await bank.SavingsAccounts.SingleAsync(a => a.Id == first.Account)).Balance = 40000;
            await bank.SaveChangesAsync();
        }

        var request = await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment);
        await ApproveReversalAsync(services, request);
        Assert.Equal((LoanStatus.Closed, 0m), await StateAsync(loanId));
        Assert.Equal(LoanReversalStatus.WaitingForBanking, (await ReversalAsync(request)).Status);

        var reinstate = Assert.Single(await InstructionsAsync("Reinstate"));
        await DeliverAsync(services, reinstate);
        await DeliverAsync(services, reinstate); // a message may arrive twice
        await PostAllAsync(services);

        Assert.Equal((LoanStatus.Disbursed, 200000m), await StateAsync(loanId));
        var reversal = await ReversalAsync(request);
        Assert.Equal((LoanReversalStatus.Approved, 60000m), (reversal.Status, reversal.GuaranteeShortfall));
        Assert.Equal((40000m, 40000m), await SavingsAsync(first.Account));
        Assert.Equal((200000m, 100000m), await SavingsAsync(second.Account));
        Assert.Equal((200000m, -200000m), (await NetAsync(_principal), await NetAsync(_cash)));

        // The receipt number is free again, and the new repayment has a journal of its own.
        var again = await RepayAsync(services, loanId, 50000, "RCP-1");
        Assert.NotEqual(repayment, again);
        await PostAllAsync(services);

        // This month's interest was charged once and is owed again, so it is paid first.
        Assert.Equal((152000m, -150000m), (await NetAsync(_principal), await NetAsync(_cash)));
        Assert.Equal((0m, -2000m), (await NetAsync(_interestOwed), await NetAsync(_interestEarned)));
        Assert.Equal(["RCP-1", $"RCP-1-{again:N}", "RCP-1-REV", "SYNTHETIC-LOAN", "SYNTHETIC-LOAN-INT-1"], await ReferencesAsync());
    }

    [Fact]
    public async Task Reversing_a_recovery_returns_the_savings_holds_them_again_and_locks_the_loan_meanwhile()
    {
        await using var services = Services();
        var (loanId, first, second) = await PaidOutLoanAsync(services);
        var recovery = await RecoverAsync(services, loanId, 100000);
        await PostAllAsync(services);
        Assert.Equal((150000m, 50000m), await SavingsAsync(first.Account));
        Assert.Equal((100000m, 100000m), (await NetAsync(_principal), await NetAsync(_deposits)));

        Assert.Equal(ErrorType.NotFound, (await AskAsync(services, LoanTransactionKind.Repayment, recovery)).Error?.Type);
        var request = await RequestReversalAsync(services, LoanTransactionKind.GuarantorRecovery, recovery);

        var listed = (await SendAsync(services, new GetLoanTransactionsQuery(new() { Kind = "GuarantorRecovery" }))).Data!.Items;
        Assert.Equal("Cherono Demo", Assert.Single(listed).RecordedBy);

        // Neither the person who asked nor the one who approved the recovery decides.
        foreach (var actor in new[] { ActorId, RecoveryApprover })
        {
            Assert.Equal(ErrorType.Forbidden, (await AsAsync(actor, () => SendAsync(services, new ApproveLoanReversalCommand(request)))).Error?.Type);
        }

        await ApproveReversalAsync(services, request);
        var blocked = await SendAsync(services, new ProcessRepaymentCommand { LoanApplicationId = loanId, Amount = 100, ReceiptNumber = "RCP-LOCKED" });
        Assert.Contains("waiting for Banking", blocked.Error?.Message, StringComparison.Ordinal);
        Assert.False((await SendAsync(services, new RequestGuarantorRecoveryCommand(loanId, Guid.CreateVersion7(), 100, "SYNTHETIC-NOTICE"))).IsSuccess);

        var instruction = Assert.Single(await InstructionsAsync("ReverseRecovery"));
        await DeliverAsync(services, instruction);
        await DeliverAsync(services, instruction);
        await PostAllAsync(services);

        Assert.Equal((LoanStatus.Defaulted, 200000m), await StateAsync(loanId));
        Assert.Equal((200000m, 100000m), await SavingsAsync(first.Account));
        Assert.Equal((200000m, 100000m), await SavingsAsync(second.Account));
        Assert.Equal((200000m, 0m), (await NetAsync(_principal), await NetAsync(_deposits)));
        Assert.Equal(0, (await ReversalAsync(request)).GuaranteeShortfall);

        await using (var bank = Bank())
        {
            var movements = await bank.SavingsTransactions.AsNoTracking().ToListAsync();
            Assert.Equal(2, movements.Count(t => t.Type == SavingsTransactionType.GuarantorRecovery && t.ReversedAt is not null));
            Assert.Equal(2, movements.Count(t => t.Type == SavingsTransactionType.GuarantorRecoveryReversal && t.ReversalOfId is not null));
        }

        Assert.Equal(ErrorType.Conflict, (await AskAsync(services, LoanTransactionKind.GuarantorRecovery, recovery)).Error?.Type);

        // The guarantees can be called on again.
        await RecoverAsync(services, loanId, 200000);
        Assert.Equal((LoanStatus.Closed, 0m), await StateAsync(loanId));
        Assert.Equal((100000m, 0m), await SavingsAsync(first.Account));
    }

    [Fact]
    public async Task When_Banking_refuses_nothing_changes_and_the_loan_is_free_again()
    {
        await using var services = Services();
        var (loanId, first, _) = await PaidOutLoanAsync(services);
        var recovery = await RecoverAsync(services, loanId, 100000);
        await PostAllAsync(services);
        var request = await RequestReversalAsync(services, LoanTransactionKind.GuarantorRecovery, recovery);
        await ApproveReversalAsync(services, request);

        await using (var bank = Bank())
        {
            (await bank.SavingsTransactions.FirstAsync(t => t.GuarantorOperationId == recovery)).ReversedAt = _clock.Now;
            await bank.SaveChangesAsync();
        }

        await DeliverAsync(services, Assert.Single(await InstructionsAsync("ReverseRecovery")));

        var reversal = await ReversalAsync(request);
        Assert.Equal(LoanReversalStatus.Refused, reversal.Status);
        Assert.Contains("no recovery of this amount", reversal.DecisionReason, StringComparison.Ordinal);
        Assert.Equal((LoanStatus.Defaulted, 100000m), await StateAsync(loanId));
        Assert.Equal((150000m, 50000m), await SavingsAsync(first.Account));
        Assert.DoesNotContain(await JournalsAsync(), journal => journal.Reference.EndsWith("-REV", StringComparison.Ordinal));
        await RepayAsync(services, loanId, 100, "RCP-AFTER");
        await RequestReversalAsync(services, LoanTransactionKind.GuarantorRecovery, recovery);
    }

    [Fact]
    public async Task A_reversed_payout_makes_the_loan_approved_again_and_the_next_one_has_its_own_journal()
    {
        await using var services = Services();
        var (loanId, first, _) = await PaidOutLoanAsync(services);
        var repayment = await RepayAsync(services, loanId, 50000, "RCP-1");
        await PostAllAsync(services);

        var refused = await AskAsync(services, LoanTransactionKind.Disbursement, loanId);
        Assert.Contains("Reverse its repayments", refused.Error?.Message, StringComparison.Ordinal);

        // No guarantor is involved, so this one is done as soon as it is approved.
        await ApproveReversalAsync(services, await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment));
        Assert.Equal((LoanStatus.Disbursed, 200000m), await StateAsync(loanId));

        var request = await RequestReversalAsync(services, LoanTransactionKind.Disbursement, loanId);
        await ApproveReversalAsync(services, request);
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Uncommit")));
        await PostAllAsync(services);

        Assert.Equal((LoanStatus.Approved, 200000m), await StateAsync(loanId));
        Assert.Equal((200000m, 100000m), await SavingsAsync(first.Account));
        Assert.Equal((0m, 0m), (await NetAsync(_principal), await NetAsync(_cash)));
        Assert.Equal((0m, 0m), (await NetAsync(_interestOwed), await NetAsync(_interestEarned)));
        Assert.False((await AskAsync(services, LoanTransactionKind.Disbursement, loanId)).IsSuccess);

        await using (var bank = Bank())
        {
            Assert.All(await bank.GuarantorReservations.AsNoTracking().ToListAsync(), r => Assert.Equal(GuarantorReservationState.Held, r.State));
        }

        Assert.True((await SendAsync(services, new DisburseLoanCommand(loanId))).IsSuccess);
        await DeliverAsync(services, (await InstructionsAsync("Commit"))[^1]);
        await PostAllAsync(services);

        Assert.Equal((LoanStatus.Disbursed, 200000m), await StateAsync(loanId));
        Assert.Equal((200000m, -200000m), (await NetAsync(_principal), await NetAsync(_cash)));
        Assert.Contains("SYNTHETIC-LOAN-2", await ReferencesAsync());

        await using var loans = Loans();
        var instalments = await loans.LoanRepaymentSchedules.AsNoTracking().ToListAsync();
        Assert.Equal((36, 36), (instalments.Count(i => i.CancelledAt is null), instalments.Count(i => i.CancelledAt is not null)));
        await RequestReversalAsync(services, LoanTransactionKind.Disbursement, loanId);
    }

    [Fact]
    public async Task A_guarantee_that_ran_out_is_freed_when_the_payout_is_reversed()
    {
        await using var services = Services();
        var (loanId, first, _) = await PaidOutLoanAsync(services);
        await PostAllAsync(services);

        await using (var bank = Bank())
        {
            _clock.Now = await bank.GuarantorReservations.MaxAsync(r => r.ExpiresAt) + TimeSpan.FromMinutes(1);
        }

        await ApproveReversalAsync(services, await RequestReversalAsync(services, LoanTransactionKind.Disbursement, loanId));
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Uncommit")));

        Assert.Equal((LoanStatus.Approved, 200000m), await StateAsync(loanId));
        Assert.Equal((200000m, 0m), await SavingsAsync(first.Account));
        await using var loans = Loans();
        Assert.All(await loans.LoanGuarantors.AsNoTracking().ToListAsync(), g => Assert.Equal(GuarantorStatus.Expired, g.Status));
    }

    [Fact]
    public async Task What_cannot_be_reversed_is_refused_with_the_reason()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        var early = await RepayAsync(services, loanId, 100, "RCP-1");
        Assert.Contains("not in the ledger yet", (await AskAsync(services, LoanTransactionKind.Repayment, early)).Error?.Message, StringComparison.Ordinal);

        var checkoff = await RepayAsync(services, loanId, 100, "CHK:2026-11");
        await PostAllAsync(services);
        Assert.Contains("checkoff", (await AskAsync(services, LoanTransactionKind.Repayment, checkoff)).Error?.Message, StringComparison.Ordinal);
        Assert.Equal(ErrorType.NotFound, (await AskAsync(services, LoanTransactionKind.Repayment, Guid.CreateVersion7())).Error?.Type);

        await using (var loans = Loans())
        {
            (await loans.LoanApplications.SingleAsync()).OpeningBalanceCutoff = _clock.Now;
            await loans.SaveChangesAsync();
        }

        Assert.Contains("brought in", (await AskAsync(services, LoanTransactionKind.Disbursement, loanId)).Error?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_loan_in_arrears_takes_repayments_and_goes_back_to_arrears()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);

        await using (var loans = Loans())
        {
            (await loans.LoanApplications.SingleAsync()).Status = LoanStatus.Arrears;
            await loans.SaveChangesAsync();
        }

        var repayment = await RepayAsync(services, loanId, Settlement, "RCP-1");
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Release")));
        await PostAllAsync(services);
        await ApproveReversalAsync(services, await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment));
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Reinstate")));

        Assert.Equal((LoanStatus.Arrears, 200000m), await StateAsync(loanId));
    }

    [Fact]
    public async Task Requests_are_rejected_withdrawn_and_listed_for_the_right_people()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        var repayment = await RepayAsync(services, loanId, 100, "RCP-1");
        await PostAllAsync(services);

        var rejected = await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment);
        Assert.Equal(ErrorType.Conflict, (await AskAsync(services, LoanTransactionKind.Repayment, repayment)).Error?.Type);
        Assert.Equal(ErrorType.Forbidden, (await SendAsync(services, new RejectLoanReversalCommand(rejected, "No"))).Error?.Type);
        Assert.Equal(
            ErrorType.Forbidden,
            (await AsAsync(FinanceManager, () => SendAsync(services, new WithdrawLoanReversalCommand(rejected, "Not mine")))).Error?.Type);

        Assert.True((await AsAsync(FinanceManager, () => SendAsync(services, new RejectLoanReversalCommand(rejected, " It is right. ")))).IsSuccess);
        Assert.Equal("It is right.", (await ReversalAsync(rejected)).DecisionReason);

        var withdrawn = await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment);
        Assert.True((await SendAsync(services, new WithdrawLoanReversalCommand(withdrawn, "Found the slip"))).IsSuccess);
        await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment);

        Assert.Single((await SendAsync(services, new GetLoanReversalsQuery(new()))).Data!.Items);
        Assert.Equal(3, (await SendAsync(services, new GetLoanReversalsQuery(new() { PendingOnly = false }))).Data!.TotalRecords);
        Assert.Empty((await AsAsync(CreditOfficerId, () => SendAsync(services, new GetLoanReversalsQuery(new())))).Data!.Items);
        var waiting = Assert.Single((await AsAsync(FinanceManager, () => SendAsync(services, new GetLoanReversalsQuery(new())))).Data!.Items);
        Assert.Equal(("Wanjiru Demo", "Achieng Demo", null, false), (waiting.Member, waiting.RecordedBy, waiting.WhyYouCannotDecide, waiting.CanWithdraw));

        var transactions = (await SendAsync(services, new GetLoanTransactionsQuery(new()))).Data!.Items;
        Assert.Equal(["Disbursement", "Repayment"], transactions.Select(t => t.Kind).Order(StringComparer.Ordinal));
        Assert.Equal("ReversalPending", Assert.Single(transactions, t => t.Kind == "Repayment").Status);
        Assert.Single((await SendAsync(services, new GetLoanTransactionsQuery(new() { Search = "rcp-1" }))).Data!.Items);
    }

    [Fact]
    public async Task People_approving_at_once_reverse_a_repayment_once()
    {
        await using var services = Services();
        var (loanId, _, _) = await PaidOutLoanAsync(services);
        var repayment = await RepayAsync(services, loanId, 50000, "RCP-1");
        await PostAllAsync(services);
        var request = await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment);

        var results = await AsAsync(
            FinanceManager,
            () => Task.WhenAll(Enumerable.Range(0, 3).Select(_ => SendAsync(services, new ApproveLoanReversalCommand(request)))));

        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(ErrorType.Conflict, result.Error?.Type));
        Assert.Equal((LoanStatus.Disbursed, 200000m), await StateAsync(loanId));
        Assert.Single(await JournalsAsync(), journal => string.Equals(journal.Reference, "RCP-1-REV", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_guarantor_who_was_replaced_is_not_held_again()
    {
        await using var services = Services();
        var (loanId, first, second) = await PaidOutLoanAsync(services);
        var third = await SeedAsync();
        var review = Guid.CreateVersion7();
        Assert.True((await SendAsync(
            services,
            new RequestGuarantorSecurityReviewCommand(
                review, loanId, await PledgeIdAsync(loanId, first.Member), "Substitute", "SYNTHETIC-SUBSTITUTION", null, third.Member))).IsSuccess);

        _memberResolver.MemberId = third.Member;
        Assert.True((await SendAsync(
            services,
            new AcceptGuarantorPledgeCommand(
                loanId, third.Member, 100000, third.Account, true, "LLANSACCO-REFERENCE/0.1", await PledgeIdAsync(loanId, third.Member)))).IsSuccess);

        await DeliverAsync(services, (await InstructionsAsync("Reserve"))[^1]);
        Assert.True((await AsAsync(RecoveryApprover, () => SendAsync(services, new ApproveGuarantorSecurityReviewCommand(review)))).IsSuccess);
        await DeliverAsync(services, (await InstructionsAsync("Commit"))[^1]);
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Release")));

        var repayment = await RepayAsync(services, loanId, Settlement, "RCP-1");
        await DeliverAsync(services, (await InstructionsAsync("Release"))[^1]);
        await PostAllAsync(services);
        await ApproveReversalAsync(services, await RequestReversalAsync(services, LoanTransactionKind.Repayment, repayment));
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Reinstate")));

        Assert.Equal((200000m, 0m), await SavingsAsync(first.Account));
        Assert.Equal((200000m, 100000m), await SavingsAsync(second.Account));
        Assert.Equal((200000m, 100000m), await SavingsAsync(third.Account));
    }

    private BankingDBContext Bank() => new(Options(), _tenant, _actor);

    private LoansDBContext Loans() => new(LoanOptions(), _tenant, _actor);

    private AccountingDBContext Ledger() => new(AccountingOptions(), _tenant, _actor);

    /// <summary>A loan of 200,000 that two guarantors with savings of 200,000 each cover half of, and its ledger accounts.</summary>
    private async Task<(Guid LoanId, (Guid Account, Guid Member, Guid Product) First, (Guid Account, Guid Member, Guid Product) Second)> PaidOutLoanAsync(
        ServiceProvider services)
    {
        var first = await SeedAsync();
        var second = await SeedAsync();
        var loanId = await SeedLoanAsync(first.Member, second.Member);

        foreach (var seed in new[] { first, second })
        {
            _memberResolver.MemberId = seed.Member;
            await SendAsync(services, new AcceptGuarantorPledgeCommand(loanId, seed.Member, 100000, seed.Account, true, "LLANSACCO-REFERENCE/0.1", await PledgeIdAsync(loanId, seed.Member)));
        }

        foreach (var reserve in await InstructionsAsync("Reserve"))
        {
            await DeliverAsync(services, reserve);
        }

        Assert.True((await SendAsync(services, new DisburseLoanCommand(loanId))).IsSuccess);
        await DeliverAsync(services, Assert.Single(await InstructionsAsync("Commit")));

        _principal = Account.Create(_tenant.TenantId, "SYN-LOAN", "Loan principal", AccountType.Asset, null, ActorId);
        _deposits = Account.Create(_tenant.TenantId, "SYN-DEP", "Member deposits", AccountType.Liability, null, ActorId);
        _cash = Account.Create(_tenant.TenantId, "1010", "Bank", AccountType.Asset, null, ActorId);
        _interestOwed = Account.Create(_tenant.TenantId, "1200", "Loan interest owed", AccountType.Asset, null, ActorId);
        _interestEarned = Account.Create(_tenant.TenantId, "SYN-INT", "Loan interest income", AccountType.Revenue, null, ActorId);
        await using var loans = Loans();
        var productId = (await loans.LoanApplications.SingleAsync()).LoanProductId;
        await using var db = Ledger();
        await db.Database.EnsureCreatedAsync();
        db.AddRange(_principal, _deposits, _cash, _interestOwed, _interestEarned);
        db.AddRange(
            Link(LoanLedgerSubjects.LoanProduct, productId, _principal, _interestEarned),
            Link(BankingLedgerSubjects.SavingsProduct, first.Product, _deposits),
            Link(BankingLedgerSubjects.SavingsProduct, second.Product, _deposits));

        await db.SaveChangesAsync();
        return (loanId, first, second);

        LedgerAccountMapping Link(string subject, Guid id, Account account, Account? interest = null) => new()
        {
            TenantId = _tenant.TenantId,
            Subject = subject,
            SubjectId = id,
            ControlGlAccountId = account.Id,
            InterestGlAccountId = interest?.Id,
            CreatedBy = ActorId
        };
    }

    private async Task<Guid> RepayAsync(ServiceProvider services, Guid loanId, decimal amount, string receipt)
    {
        var repaid = await SendAsync(services, new ProcessRepaymentCommand { LoanApplicationId = loanId, Amount = amount, ReceiptNumber = receipt });
        Assert.True(repaid.IsSuccess, repaid.Error?.Message);
        return repaid.Data;
    }

    private async Task<Guid> RecoverAsync(ServiceProvider services, Guid loanId, decimal amount)
    {
        await using (var loans = Loans())
        {
            (await loans.LoanApplications.SingleAsync()).Status = LoanStatus.Defaulted;
            await loans.SaveChangesAsync();
        }

        var recovery = Guid.CreateVersion7();
        var requested = await SendAsync(services, new RequestGuarantorRecoveryCommand(loanId, recovery, amount, "SYNTHETIC-NOTICE-AND-APPROVAL"));
        Assert.True(requested.IsSuccess, requested.Error?.Message);
        var approved = await AsAsync(RecoveryApprover, () => SendAsync(services, new ApproveGuarantorRecoveryCommand(recovery)));
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        await DeliverAsync(services, (await InstructionsAsync("Recover"))[^1]);
        return recovery;
    }

    private static Task<AppResponse<Guid>> AskAsync(ServiceProvider services, LoanTransactionKind kind, Guid transactionId) =>
        SendAsync(services, new RequestLoanReversalCommand(new(transactionId, kind.ToString(), "Wrong loan")));

    private static async Task<Guid> RequestReversalAsync(ServiceProvider services, LoanTransactionKind kind, Guid transactionId)
    {
        var requested = await AskAsync(services, kind, transactionId);
        Assert.True(requested.IsSuccess, requested.Error?.Message);
        return requested.Data;
    }

    private async Task ApproveReversalAsync(ServiceProvider services, Guid request)
    {
        var approved = await AsAsync(FinanceManager, () => SendAsync(services, new ApproveLoanReversalCommand(request)));
        Assert.True(approved.IsSuccess, approved.Error?.Message);
    }

    private async Task<T> AsAsync<T>(string actor, Func<Task<T>> action)
    {
        var before = _actor.ActorId;
        _actor.ActorId = actor;

        try
        {
            return await action();
        }
        finally
        {
            _actor.ActorId = before;
        }
    }

    /// <summary>Delivers every journal Loans has asked for. The ones already posted are ignored.</summary>
    private async Task PostAllAsync(ServiceProvider services)
    {
        foreach (var journal in await JournalsAsync())
        {
            await PostAsync(services, journal);
        }

        await using var ledger = Ledger();
        Assert.Empty(await ledger.Set<AccountingIntegrationError>().ToListAsync());
    }

    private async Task<decimal> NetAsync(Account account)
    {
        await using var ledger = Ledger();
        return await ledger.Set<JournalLine>().Where(line => line.AccountId == account.Id).SumAsync(line => line.Debit - line.Credit);
    }

    private async Task<string[]> ReferencesAsync()
    {
        await using var ledger = Ledger();
        return [.. (await ledger.Set<Journal>().Select(journal => journal.ReferenceNumber).ToListAsync()).Order(StringComparer.Ordinal)];
    }

    private async Task<(LoanStatus Status, decimal Principal)> StateAsync(Guid loanId)
    {
        await using var loans = Loans();
        var loan = await loans.LoanApplications.AsNoTracking().SingleAsync(l => l.Id == loanId);
        return (loan.Status, loan.OutstandingPrincipal);
    }

    private async Task<LoanReversal> ReversalAsync(Guid id)
    {
        await using var loans = Loans();
        return await loans.LoanReversals.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    private async Task<(decimal Balance, decimal Locked)> SavingsAsync(Guid accountId)
    {
        await using var bank = Bank();
        var account = await bank.SavingsAccounts.AsNoTracking().SingleAsync(a => a.Id == accountId);
        return (account.Balance, account.LockedFunds);
    }
}
