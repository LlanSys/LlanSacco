using LS.Domain.Features.HR.Payroll.Entities;
using LS.Domain.Features.HR.Payroll.Enums;

namespace LS.Tests.Unit.Domain.Features.HR.Payroll.Entities;

public sealed class PayrollPeriodTests
{
    [Fact]
    public void A_recorded_run_preserves_its_actor_and_cannot_be_overwritten()
    {
        var actorId = Guid.CreateVersion7().ToString();
        var period = PayrollPeriod.Create(2025, 1, actorId);
        period.RecordPayrollRun(actorId);
        var processedAt = period.ProcessedAt;
        Assert.NotNull(processedAt);
        Assert.Equal(PayrollPeriodStatus.Open, period.Status);
        Assert.Throws<InvalidOperationException>(() => period.RecordPayrollRun(Guid.CreateVersion7().ToString()));
        Assert.Equal(actorId, period.ProcessedBy);
        Assert.Equal(processedAt, period.ProcessedAt);
    }

    [Fact]
    public void Closing_keeps_the_run_actor_and_records_the_closer_separately()
    {
        var runner = Guid.CreateVersion7().ToString();
        var closer = Guid.CreateVersion7().ToString();
        var period = PayrollPeriod.Create(2025, 1, runner);
        period.RecordPayrollRun(runner);
        var runAt = period.ProcessedAt;

        period.Close(closer);

        Assert.Equal(PayrollPeriodStatus.Closed, period.Status);
        Assert.Equal(runner, period.ProcessedBy);
        Assert.Equal(runAt, period.ProcessedAt);
        Assert.Equal(closer, period.ClosedBy);
        Assert.NotNull(period.ClosedAt);
    }

    [Fact]
    public void Only_the_actor_who_ran_payroll_counts_as_its_runner()
    {
        var runner = Guid.CreateVersion7().ToString();
        var period = PayrollPeriod.Create(2025, 1, runner);
        Assert.False(period.WasRunBy(runner));

        period.RecordPayrollRun(runner);

        Assert.True(period.WasRunBy(runner.ToUpperInvariant()));
        Assert.False(period.WasRunBy(Guid.CreateVersion7().ToString()));
    }

    [Fact]
    public void A_closed_period_cannot_record_a_new_payroll_run()
    {
        var actorId = Guid.CreateVersion7().ToString();
        var period = PayrollPeriod.Create(2025, 1, actorId);
        period.Close(actorId);
        Assert.Throws<InvalidOperationException>(() => period.RecordPayrollRun(actorId));
    }
}
