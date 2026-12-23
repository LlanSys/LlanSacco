using LS.Application.Features.Banking.Reversals;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Features.Banking.Reversals;

namespace LS.Tests.Unit.Features.Banking;

public sealed class BankingReversalTests
{
    private const string Checkoff = "CHK:2026-01";
    private static readonly DateTimeOffset Day = new(2025, 3, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Every_kind_has_a_title_and_the_list_names_no_other()
    {
        Assert.Equal(
            Enum.GetNames<BankingTransactionKind>().Order(StringComparer.Ordinal),
            BankingTransactionTitles.All.Select(kind => kind.Key).Order(StringComparer.Ordinal));

        Assert.All(Enum.GetValues<BankingTransactionKind>(), kind => Assert.NotEmpty(BankingTransactionKinds.Title(kind)));
    }

    [Fact]
    public void Only_money_banking_moved_itself_can_be_reversed()
    {
        BankingTransactionKind[] reversible =
        [
            BankingTransactionKind.SavingsDeposit, BankingTransactionKind.SavingsWithdrawal, BankingTransactionKind.TermDeposit,
            BankingTransactionKind.TermDepositWithdrawal, BankingTransactionKind.SharePurchase, BankingTransactionKind.CounterDeposit,
            BankingTransactionKind.CounterWithdrawal, BankingTransactionKind.BankToVault, BankingTransactionKind.VaultToBank
        ];

        Assert.Equal(
            reversible.Order(),
            Enum.GetValues<BankingTransactionKind>().Where(kind => BankingTransactionKinds.WhyNever(kind, "RCPT-1") is null).Order());

        Assert.All(reversible, kind => Assert.Contains("checkoff", BankingTransactionKinds.WhyNever(kind, Checkoff), StringComparison.Ordinal));
    }

    [Fact]
    public void A_deposit_and_its_reversal_on_the_same_day_earn_nothing()
    {
        var account = Guid.CreateVersion7();
        Assert.Empty(SavingsInterestMath.ForYear(
            [
                new(account, account, 0, SavingsTransactionType.Deposit, 1000, Day, null),
                new(account, account, 0, SavingsTransactionType.DepositReversal, 1000, Day, null)
            ],
            new FinancialYear(2025, 12),
            8,
            _ => 15)
            .Where(due => due.Interest != 0));
    }

    [Fact]
    public void Interest_on_an_amount_covers_the_days_already_accrued()
    {
        var account = DepositAccount.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Day.AddDays(90), "System");
        Assert.Equal(0m, account.InterestOn(1000, 36.5m, new(2025, 3, 1))); // nothing accrued yet

        account.Balance = 1000;
        account.AccrueInterest(36.5m, new(2025, 3, 1));
        account.AccrueInterest(36.5m, new(2025, 3, 5));
        Assert.Equal(account.AccruedInterest, account.InterestOn(1000, 36.5m, new(2025, 3, 1)));
        Assert.Equal(1m, account.InterestOn(1000, 36.5m, new(2025, 3, 5)));
        Assert.Equal(0m, account.InterestOn(1000, 36.5m, new(2025, 3, 6)));
    }

    [Fact]
    public void A_request_is_decided_once()
    {
        var reversal = new BankingReversal
        {
            Kind = BankingTransactionKind.SavingsDeposit,
            TransactionId = Guid.CreateVersion7(),
            JournalReference = "SAV-DEP-1",
            Amount = 1000,
            TransactionAt = Day,
            PostedBy = "teller",
            Reason = "Wrong member",
            CreatedBy = "officer"
        };

        Assert.NotNull(ReversalReview.FindProblem(reversal, "officer"));
        Assert.NotNull(ReversalReview.FindProblem(reversal, "teller"));
        Assert.Null(ReversalReview.FindProblem(reversal, "manager"));

        reversal.Decide(BankingReversalStatus.Approved, "manager", Day);
        Assert.Contains("already been decided", ReversalReview.FindProblem(reversal, "other")?.Message, StringComparison.Ordinal);
    }
}
