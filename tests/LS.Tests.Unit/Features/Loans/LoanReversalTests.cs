using LS.Application.Features.Loans;
using LS.Application.Features.Loans.Reversals;
using LS.Domain.Features.Banking.GuarantorReservations.Entities;
using LS.Domain.Features.Banking.GuarantorReservations.Enums;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.SharedKernel.Features.Loans.Reversals;

namespace LS.Tests.Unit.Features.Loans;

public sealed class LoanReversalTests
{
    private static readonly DateTimeOffset Day = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Every_kind_has_a_title_and_the_list_names_no_other() =>
        Assert.Equal(
            Enum.GetNames<LoanTransactionKind>().Order(StringComparer.Ordinal),
            LoanTransactionTitles.All.Select(kind => kind.Key).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("CHK:2026-01", true)]
    [InlineData("RCP-1", false)]
    [InlineData(null, false)]
    public void Only_checkoff_repayments_are_never_reversed_here(string? receipt, bool never) =>
        Assert.Equal(never, LoanReversalRules.WhyNever(receipt) is not null);

    [Fact]
    public void Neither_the_person_who_asked_nor_the_one_who_recorded_it_decides()
    {
        var reversal = Request();

        Assert.NotNull(LoanReversalRules.WhyCannotDecide(reversal, "OFFICER"));
        Assert.NotNull(LoanReversalRules.WhyCannotDecide(reversal, "cashier"));
        Assert.Null(LoanReversalRules.WhyCannotDecide(reversal, "manager"));

        reversal.Approve("manager", Day);
        Assert.NotNull(LoanReversalRules.WhyCannotDecide(reversal, "manager"));
    }

    [Fact]
    public void A_reversal_is_decided_once_and_finishes_once()
    {
        var reversal = Request();
        Assert.Throws<InvalidOperationException>(() => reversal.Complete(Day, 0));

        reversal.Approve("manager", Day);
        Assert.Equal(LoanReversalStatus.WaitingForBanking, reversal.Status);
        Assert.Throws<InvalidOperationException>(() => reversal.Withdraw("officer", Day, "Mistake"));

        reversal.Complete(Day.AddMinutes(1), 250);
        Assert.Equal((LoanReversalStatus.Approved, 250m, Day.AddMinutes(1)), (reversal.Status, reversal.GuaranteeShortfall, reversal.CompletedAt));
        Assert.Throws<InvalidOperationException>(() => reversal.Refuse(Day, "Late"));
    }

    [Fact]
    public void Each_payout_of_a_loan_has_its_own_journal_reference()
    {
        var loan = LoanApplication.Create(
            Guid.CreateVersion7(), "LN-1", Guid.CreateVersion7(), Guid.CreateVersion7(), 1000, 12, 12, InterestMethod.ReducingBalance, "officer");

        Assert.Equal("LN-1", LoanJournals.DisbursementReference(loan));
        loan.ReversedDisbursements = 1;
        Assert.Equal("LN-1-2", LoanJournals.DisbursementReference(loan));
    }

    [Fact]
    public void A_released_guarantee_is_held_again_up_to_the_pledge()
    {
        var reservation = Committed(Day.AddDays(30));
        reservation.Release(committedReleaseAuthorized: true, expiry: false, Day);

        reservation.Reinstate(60);

        Assert.Equal((GuarantorReservationState.Committed, 60m), (reservation.State, reservation.RemainingAmount));
        Assert.Throws<InvalidOperationException>(() => reservation.Reinstate(41));
    }

    [Theory]
    [InlineData(30, GuarantorReservationState.Held, 0, 100)]
    [InlineData(1, GuarantorReservationState.Expired, 100, 0)]
    public void After_a_reversed_payout_a_guarantee_waits_until_it_expires(int days, GuarantorReservationState state, decimal freed, decimal held)
    {
        var reservation = Committed(Day.AddDays(days));

        Assert.Equal(freed, reservation.Uncommit(Day.AddDays(2)));
        Assert.Equal((state, held), (reservation.State, reservation.RemainingAmount));
    }

    private static GuarantorReservation Committed(DateTimeOffset expiresAt)
    {
        var reservation = GuarantorReservation.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            100,
            "KES",
            "reference/0.1",
            expiresAt,
            "officer",
            Day);

        reservation.Hold(100, eligible: true, Day);
        reservation.Commit(Day);
        return reservation;
    }

    private static LoanReversal Request() => new()
    {
        Kind = LoanTransactionKind.Repayment,
        JournalReference = "RCP-1",
        PostedBy = "cashier",
        Reason = "Wrong loan",
        CreatedBy = "officer"
    };
}
