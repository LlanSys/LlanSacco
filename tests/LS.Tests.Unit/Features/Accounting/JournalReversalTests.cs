using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.Accounting.Validators;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Tests.Unit.Features.Accounting;

public class JournalReversalTests
{
    [Theory]
    [InlineData(100, 350, true)]
    [InlineData(101, 350, false)]
    [InlineData(100, 351, false)]
    [InlineData(0, 10, false)]
    [InlineData(10, 0, false)]
    public void A_reversal_needs_a_reference_and_a_reason_that_fit(int reference, int reason, bool valid)
    {
        var command = new ReverseJournalCommand(
            Guid.CreateVersion7(), new ReverseJournalRequest(new string('R', reference), new string('x', reason)));

        Assert.Equal(valid, new ReverseJournalCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void The_longest_reference_and_reason_fit_the_description() =>
        Assert.True($"Reversal of {new string('R', 100)}: {new string('x', ReverseJournalCommandValidator.ReasonMaxLength)}".Length <= 500);

    [Fact]
    public void A_blank_reference_or_reason_is_refused()
    {
        var validator = new ReverseJournalCommandValidator();

        Assert.False(validator.Validate(new ReverseJournalCommand(Guid.CreateVersion7(), new ReverseJournalRequest("  ", "Wrong"))).IsValid);
        Assert.False(validator.Validate(new ReverseJournalCommand(Guid.CreateVersion7(), new ReverseJournalRequest("R", "  "))).IsValid);
    }

    [Fact]
    public void The_suggested_reference_skips_the_ones_refused_reversals_used()
    {
        Assert.Equal("JV-1-REV", GetJournalRegisterQueryHandler.SuggestReference("JV-1", []));
        Assert.Equal("JV-1-REV2", GetJournalRegisterQueryHandler.SuggestReference("JV-1", ["JV-1-REV"]));
        Assert.Equal("JV-1-REV3", GetJournalRegisterQueryHandler.SuggestReference("JV-1", ["JV-1-REV2", "JV-1-REV"]));
        Assert.Equal(new string('J', 96) + "-REV", GetJournalRegisterQueryHandler.SuggestReference(new string('J', 100), []));
    }

    [Theory]
    [InlineData(1, 25, true)]
    [InlineData(0, 25, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    public void The_register_reads_whole_pages_of_at_most_100(int page, int pageSize, bool valid) =>
        Assert.Equal(
            valid,
            new GetJournalRegisterQueryValidator()
                .Validate(new GetJournalRegisterQuery(new JournalRegisterRequest { Page = page, PageSize = pageSize })).IsValid);

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void The_register_refuses_a_last_day_before_the_first(int firstDay, bool valid) =>
        Assert.Equal(
            valid,
            new GetJournalRegisterQueryValidator()
                .Validate(new GetJournalRegisterQuery(new JournalRegisterRequest { From = new(2025, 6, firstDay), To = new(2025, 6, 1) })).IsValid);
}
