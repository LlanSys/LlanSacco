using LS.Application.Features.CheckOff;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.SharedKernel.Features.Shared.Common.Enums;

namespace LS.Tests.Unit.Features.CheckOff;

public sealed class CheckoffReversalTests
{
    private static readonly DateTimeOffset Day = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("ACCOUNTANT", false)]
    [InlineData("uploader", false)]
    [InlineData("validator", false)]
    [InlineData("first-poster", false)]
    [InlineData("Second-Poster", false)]
    [InlineData("manager", true)]
    public void Nobody_who_asked_for_it_or_worked_on_the_batch_decides(string actor, bool may)
    {
        var batch = CheckoffBatch.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "JAN", Day.DateTime, 100, "uploader");
        batch.ValidatedBy = "validator";
        batch.StartPosting("first-poster");
        batch.StartPosting("second-poster");
        batch.StartPosting("first-poster");
        Assert.Equal(2, batch.Posters.Count);

        Assert.Equal(may ? null : ErrorType.Forbidden, CheckoffReversalRules.WhyCannotDecide(Request(), batch, null, actor)?.Type);
    }

    [Fact]
    public void Whoever_recorded_a_payment_does_not_decide_its_reversal()
    {
        var payment = new EmployerPayment { Reference = "TRF-1", CreatedBy = "cashier" };

        Assert.NotNull(CheckoffReversalRules.WhyCannotDecide(Request(), null, payment, "Cashier"));
        Assert.Null(CheckoffReversalRules.WhyCannotDecide(Request(), null, payment, "manager"));
    }

    [Fact]
    public void A_request_is_decided_once_and_tried_again_only_when_something_is_left()
    {
        var reversal = Request();
        Assert.Throws<InvalidOperationException>(() => reversal.Complete(Day));
        Assert.Throws<InvalidOperationException>(() => reversal.Restart(Day));

        reversal.Approve("manager", Day);
        Assert.Throws<InvalidOperationException>(() => reversal.Withdraw("accountant", Day, "Mistake"));
        Assert.Equal(ErrorType.Conflict, CheckoffReversalRules.WhyCannotDecide(reversal, null, null, "manager")?.Type);
        Assert.False(CheckoffReversalRules.CanRetry(reversal, true, Day.AddMinutes(10)));
        Assert.True(CheckoffReversalRules.CanRetry(reversal, false, Day.AddMinutes(11)));

        reversal.Complete(Day.AddMinutes(1));
        Assert.False(CheckoffReversalRules.CanRetry(reversal, false, Day.AddDays(1)));
        Assert.True(CheckoffReversalRules.CanRetry(reversal, true, Day.AddMinutes(1)));

        reversal.Restart(Day.AddHours(1));
        Assert.Equal((CheckoffReversalStatus.Reversing, null), (reversal.Status, reversal.CompletedAt));
    }

    [Theory]
    [InlineData(100, null, CheckoffReversalLineStatus.Reversed)]
    [InlineData(40, "Spent", CheckoffReversalLineStatus.PartlyReversed)]
    [InlineData(0, "Spent", CheckoffReversalLineStatus.Refused)]
    public void What_became_of_a_line_follows_from_what_was_reversed(int reversed, string? problem, CheckoffReversalLineStatus expected)
    {
        var line = new CheckoffReversalLine { Amount = 100, CreatedBy = "accountant" };
        line.WaitForBanking(0);
        line.Finish(reversed, problem);

        Assert.Equal((expected, problem, false), (line.Status, line.Problem, line.IsUnfinished));
        Assert.Throws<InvalidOperationException>(() => line.Finish(100, null));
        Assert.Throws<InvalidOperationException>(line.Drop);

        if (expected != CheckoffReversalLineStatus.PartlyReversed)
        {
            Assert.Throws<InvalidOperationException>(line.Restart);
            return;
        }

        line.Restart();
        Assert.Equal((CheckoffReversalLineStatus.Requested, null, 40m), (line.Status, line.Problem, line.ReversedAmount));
    }

    [Fact]
    public void A_long_reason_still_fits()
    {
        var line = new CheckoffReversalLine { Amount = 100, CreatedBy = "accountant" };
        line.Finish(0, new string('x', 900));

        Assert.Equal(CheckoffReversalLine.MaxProblemLength, line.Problem!.Length);
    }

    [Fact]
    public void A_loan_receipt_leads_back_to_its_allocation()
    {
        var id = Guid.CreateVersion7();

        Assert.Equal(id, CheckoffReferences.FindLoanAllocation(CheckoffReferences.Loan(id)));
        Assert.Null(CheckoffReferences.FindLoanAllocation(CheckoffReferences.Savings(id)));
        Assert.Null(CheckoffReferences.FindLoanAllocation("RCP-1"));
    }

    private static CheckoffReversal Request() => new() { Reason = "Wrong month", CreatedBy = "accountant" };
}
