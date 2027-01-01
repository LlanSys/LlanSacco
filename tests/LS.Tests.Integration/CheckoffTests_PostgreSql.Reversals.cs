using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Reversals;
using LS.Application.Features.CheckOff;
using LS.Application.Features.CheckOff.Commands.Batches;
using LS.Application.Features.CheckOff.Commands.Reversals;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Application.Features.CheckOff.Queries.Employers;
using LS.Application.Features.CheckOff.Queries.Reversals;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Loans.Guarantors.Commands;
using LS.Application.Features.Loans.IntegrationEvents;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Application.Features.Loans.Reversals;
using LS.Application.Features.Shared.Actors.Contracts.Implementations;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Infrastructure.Features.CheckOff.Consumers;
using LS.Persistence.Features.Banking.DataContext;
using LS.Persistence.Features.Loans.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Events;
using LS.SharedKernel.Features.CheckOff.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

// Reversing posted lines and payments from employers.
public sealed partial class CheckoffTests_PostgreSql
{
    private const string Approver = "00000000-0000-0000-0000-000000000004";

    private readonly List<object> _others = [];

    private static void AddReversals(IServiceCollection services)
    {
        services.AddBankingReversals();
        services.AddLoanAccounts();
        services.AddLoanReversals();
        services.AddCheckoffReversals();
        services.AddScoped<IPostedJournals, PostedJournals>();
        services.AddSingleton(Substitute.For<IMemberFundsQueries>());
        services.AddSingleton<IActorPermissions>(new ActorsWithPermissions()
            .With(Approver, "checkoff.reverse.approve")
            .With(FinanceManager, "checkoff.reverse.approve"));

        services.AddScoped<IActorNames, ActorNames>();
        var staff = Substitute.For<IStaffUserDirectory>();
        staff.GetNamesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<string, string> { [Clerk] = "Achieng Demo", [Approver] = "Baraka Demo" });
        services.AddSingleton(staff);
    }

    [Fact]
    public async Task A_reversed_line_takes_back_every_part_and_the_employer_no_longer_owes_it()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, principal: 5000, interest: 100);
        var batch = await PostedAsync(
            employer,
            "JAN",
            new("E1", "Wanjiru Demo", 2000, 1000, 200, [new("LN-1", 800)]),
            new("E2", "Otieno Demo", 300, 300));

        Assert.True((await PayAsync(employer, 2300, "TRF-1")).IsSuccess);
        await DeliverAsync();
        var line = (await BatchAsync(batch)).Rows.Single(row => row.EmployeePayrollNumber == "E1");
        var request = await RequestAsync(batch, line.Id);
        Assert.Equal(1000m, await SavedAsync(_wanjiru)); // nothing moves before the approval
        Assert.Equal(0m, await OwedAsync(employer));

        foreach (var involved in new[] { Clerk, Validator, FinanceManager })
        {
            Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(involved, new ApproveCheckoffReversalCommand(request))).Error?.Type);
        }

        await ApproveAsync(request);
        await RunReversalsAsync();
        await RunReversalsAsync(); // a redelivery changes nothing more
        await DeliverAsync();

        Assert.Equal((0m, 0m, 5000m, 100m), (await SavedAsync(_wanjiru), await SharesAsync(_wanjiru), await PrincipalAsync("LN-1"), await InterestAsync("LN-1")));
        Assert.Equal(300m, await SavedAsync(_otieno));
        Assert.Equal((-2000m, 2300m, -300m), (await NetAsync("1310"), await NetAsync("1010"), await NetAsync("2010")));
        await AssertReceivableAgreesAsync();

        var reversed = (await BatchAsync(batch)).Rows.Single(row => row.Id == line.Id);
        Assert.Equal(("Reversed", 2000m, 2000m), (reversed.ReversalStatus, reversed.PostedAmount, reversed.ReversedAmount));
        var statement = (await SendAsync(new GetEmployerDetailsQuery(employer))).Data!;
        Assert.Equal(-2000m, statement.Employer.Owed); // paid in advance
        Assert.Equal(-2000m, Assert.Single(statement.Statement, entry => entry.Description == "Deductions reversed").Deducted);
        Assert.Equal(-2000m, statement.Statement.Sum(entry => entry.Deducted - entry.Paid));

        var problems = (await SendAsync(new GetReversibleCheckoffLinesQuery(batch))).Data!;
        Assert.Contains("already reversed", problems.Single(entry => entry.RowId == line.Id).Problem, StringComparison.Ordinal);
        Assert.Null(problems.Single(entry => entry.RowId != line.Id).Problem);
        Assert.False((await AskAsync(batch, line.Id)).IsSuccess);

        // Corrected, the line is uploaded again in a new batch.
        await PostedAsync(employer, "JAN-FIX", new CheckoffRowRequest("E1", "Wanjiru Demo", 1500, 700, 0, [new("LN-1", 800)]));
        Assert.Equal((700m, 4300m, -500m), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1"), await OwedAsync(employer)));
        await AssertReceivableAgreesAsync();
    }

    [Fact]
    public async Task A_line_whose_money_was_spent_is_refused_and_the_others_go_ahead()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 5000);
        var batch = await PostedAsync(employer, "JAN", new("E1", "", 500, 200, 0, [new("LN-1", 300)]), new("E2", "", 300, 300));
        var rows = (await BatchAsync(batch)).Rows;
        var spent = rows.Single(row => row.EmployeePayrollNumber == "E1").Id;
        var kept = rows.Single(row => row.EmployeePayrollNumber == "E2").Id;
        var request = await RequestAsync(batch, spent, kept);
        Assert.Equal(ErrorType.BusinessRule, (await AskAsync(batch, kept)).Error?.Type); // one open request per line

        await SetSavedAsync(_wanjiru, 50); // withdrawn while the request waited
        await ApproveAsync(request);
        await RunReversalsAsync();
        await DeliverAsync();

        var lines = (await SendAsync(new GetCheckoffReversalLinesQuery(request))).Data!;
        Assert.Equal([("E1", "Refused", 0m), ("E2", "Reversed", 300m)], lines.Select(line => (line.PayrollNumber, line.Status, line.ReversedAmount)));
        Assert.StartsWith("Savings: ", lines[0].Problem, StringComparison.Ordinal);
        Assert.Equal((50m, 4700m, 0m), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1"), await SavedAsync(_otieno)));
        Assert.Equal(500m, await OwedAsync(employer));
        await AssertReceivableAgreesAsync();

        // The reason shows before anyone asks, until the money is back.
        Assert.NotNull((await SendAsync(new GetReversibleCheckoffLinesQuery(batch))).Data!.Single(line => line.RowId == spent).Problem);
        Assert.False((await AskAsync(batch, spent)).IsSuccess);
        await SetSavedAsync(_wanjiru, 200);
        await ApproveAsync(await RequestAsync(batch, spent));
        await RunReversalsAsync();
        Assert.Equal((0m, 5000m, 0m), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1"), await OwedAsync(employer)));
    }

    [Fact]
    public async Task A_loan_part_with_guarantors_waits_for_banking_and_can_be_tried_again_after_a_refusal()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 800);
        await GuaranteeAsync("LN-1", _otieno);
        var batch = await PostedAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 1000, 200, 0, [new("LN-1", 800)]));
        Assert.Equal(LoanStatus.Closed, (await LoanAsync("LN-1")).Status);
        await ReleaseGuaranteesAsync();
        var line = Assert.Single((await BatchAsync(batch)).Rows).Id;

        var request = await RequestAsync(batch, line);
        await ApproveAsync(request);
        await RunReversalsAsync();
        Assert.Equal(("Reversing", 200m), await ProgressAsync(request));
        Assert.Equal("WaitingForBanking", Assert.Single((await BatchAsync(batch)).Rows).ReversalStatus);
        Assert.Equal(800m, await OwedAsync(employer));
        Assert.Equal(ErrorType.Conflict, (await SendAsAsync(Approver, new RetryCheckoffReversalCommand(request))).Error?.Type);

        await AnswerAsync(succeeded: false);
        var refused = Assert.Single((await BatchAsync(batch)).Rows);
        Assert.Equal(("PartlyReversed", 200m), (refused.ReversalStatus, refused.ReversedAmount));
        Assert.Equal("Loan LN-1: The guarantee is under review.", refused.ReversalProblem);
        Assert.Equal(("PartlyReversed", 200m), await ProgressAsync(request));
        Assert.Contains("retried", (await SendAsync(new GetReversibleCheckoffLinesQuery(batch))).Data![0].Problem, StringComparison.Ordinal);
        await DeliverAsync();
        await AssertReceivableAgreesAsync();

        Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(Clerk, new RetryCheckoffReversalCommand(request))).Error?.Type);
        Assert.True((await SendAsAsync(Approver, new RetryCheckoffReversalCommand(request))).IsSuccess);
        await RunReversalsAsync();
        await AnswerAsync(succeeded: true);
        await DeliverAsync();
        Assert.Equal(("Reversed", 1000m), await ProgressAsync(request));
        Assert.Equal((0m, 800m, LoanStatus.Disbursed), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1"), (await LoanAsync("LN-1")).Status));
        Assert.Equal(0m, await OwedAsync(employer));
        await AssertReceivableAgreesAsync();
    }

    [Fact]
    public async Task Reversing_what_a_stuck_line_posted_also_ends_the_line()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 500);
        var batch = await StuckAsync(employer);
        var row = Assert.Single((await BatchAsync(batch)).Rows);
        await ApproveAsync(await RequestAsync(batch, row.Id));
        await RunReversalsAsync();
        await DeliverAsync();

        var ended = await BatchAsync(batch);
        Assert.Equal(("Posted", "Failed", "Reversed", false), (ended.Batch.Status, ended.Rows[0].Status, ended.Rows[0].ReversalStatus, ended.CanRetry));
        Assert.Equal((500m, 0m), (await PrincipalAsync("LN-1"), await OwedAsync(employer)));

        await SetSavingsTargetAsync(true);
        Assert.False((await SendAsAsync(FinanceManager, new RetryCheckoffBatchCommand(batch))).IsSuccess);
        await RunPostingAsync();
        Assert.Equal((0m, 500m), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1")));
        await AssertReceivableAgreesAsync();
    }

    [Fact]
    public async Task A_line_that_was_posted_further_after_the_request_is_refused()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 500);
        var batch = await StuckAsync(employer);
        var request = await RequestAsync(batch, Assert.Single((await BatchAsync(batch)).Rows).Id);

        await SetSavingsTargetAsync(true);
        Assert.True((await SendAsAsync(Approver, new RetryCheckoffBatchCommand(batch))).IsSuccess);
        await RunPostingAsync();

        // Whoever finished posting the batch is no longer independent.
        Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(Approver, new ApproveCheckoffReversalCommand(request))).Error?.Type);
        Assert.True((await SendAsAsync("another-approver", new ApproveCheckoffReversalCommand(request))).IsSuccess);
        await RunReversalsAsync();

        var row = Assert.Single((await BatchAsync(batch)).Rows);
        Assert.Equal(("Refused", 0m), (row.ReversalStatus, row.ReversedAmount));
        Assert.Contains("after the reversal was asked for", row.ReversalProblem, StringComparison.Ordinal);
        Assert.Equal((100m, 100m, 500m), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1"), await OwedAsync(employer)));
    }

    [Fact]
    public async Task A_mistaken_payment_is_owed_again_and_its_reference_can_be_used_again()
    {
        var employer = await EmployerAsync();
        await PostedAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 1000, 1000));
        var payment = (await PayAsync(employer, 600, "TRF-1")).Data;
        Assert.False((await SendAsAsync(Validator, new RequestEmployerPaymentReversalCommand(payment, "Typed twice"))).IsSuccess); // not in the ledger yet
        await DeliverAsync();

        var request = await SendAsAsync(Validator, new RequestEmployerPaymentReversalCommand(payment, "Typed twice"));
        Assert.True(request.IsSuccess, request.Error?.Message);
        Assert.Equal(ErrorType.Conflict, (await SendAsAsync(Validator, new RequestEmployerPaymentReversalCommand(payment, "Again"))).Error?.Type);
        Assert.All((await StatementAsync(employer)), entry => Assert.Null(entry.PaymentId));

        // Neither who recorded the payment nor who asked for its reversal.
        foreach (var involved in new[] { Clerk, Validator })
        {
            Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(involved, new ApproveCheckoffReversalCommand(request.Data))).Error?.Type);
        }

        await ApproveAsync(request.Data);
        await DeliverAsync();
        await DeliverAsync();
        Assert.Equal((1000m, 0m), (await NetAsync("1310"), await NetAsync("1010")));
        Assert.Equal(1000m, await OwedAsync(employer));
        Assert.Equal(("Reversed", 600m), await ProgressAsync(request.Data));
        Assert.Equal(-600m, Assert.Single(await StatementAsync(employer), entry => entry.Description == "Payment reversed").Paid);
        await AssertReceivableAgreesAsync();
        Assert.Equal(ErrorType.Conflict, (await SendAsAsync(Validator, new RequestEmployerPaymentReversalCommand(payment, "Again"))).Error?.Type);

        Assert.True((await PayAsync(employer, 700, "TRF-1")).IsSuccess);
        await DeliverAsync();
        Assert.Equal(300m, await OwedAsync(employer));
        await AssertReceivableAgreesAsync();
    }

    [Fact]
    public async Task A_request_is_decided_once_and_a_rejected_or_withdrawn_one_can_be_made_again()
    {
        var employer = await EmployerAsync();
        var batch = await PostedAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 100, 100));
        var line = Assert.Single((await BatchAsync(batch)).Rows).Id;
        var rejected = await RequestAsync(batch, line);
        Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(Clerk, new RejectCheckoffReversalCommand(rejected, "No"))).Error?.Type);
        Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(Approver, new WithdrawCheckoffReversalCommand(rejected, "Not mine"))).Error?.Type);
        Assert.True((await SendAsAsync(Approver, new RejectCheckoffReversalCommand(rejected, " It is right. "))).IsSuccess);
        Assert.Null(Assert.Single((await BatchAsync(batch)).Rows).ReversalStatus);

        var withdrawn = await RequestAsync(batch, line);
        Assert.True((await SendAsAsync(Clerk, new WithdrawCheckoffReversalCommand(withdrawn, "Found the form"))).IsSuccess);
        var request = await RequestAsync(batch, line);

        // An approver sees everything, the requester their own, and others nothing.
        Assert.Equal(3, (await ListAsync(Approver, openOnly: false)).Count);
        Assert.Equal(3, (await ListAsync(Clerk, openOnly: false)).Count);
        Assert.Empty(await ListAsync(Validator, openOnly: false));
        Assert.Equal(ErrorType.NotFound, (await SendAsAsync(Validator, new GetCheckoffReversalLinesQuery(request))).Error?.Type);
        var own = Assert.Single(await ListAsync(Clerk, openOnly: true));
        Assert.True(own.CanWithdraw);
        Assert.NotNull(own.WhyYouCannotDecide);
        var waiting = Assert.Single(await ListAsync(Approver, openOnly: true));
        Assert.Equal(("Pending", null, false, "Achieng Demo", "JAN", 1), (waiting.Status, waiting.WhyYouCannotDecide, waiting.CanWithdraw, waiting.RequestedBy, waiting.Reference, waiting.Lines));
        Assert.NotNull(Assert.Single(await ListAsync(FinanceManager, openOnly: true)).WhyYouCannotDecide); // they posted the batch

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => SendAsAsync(Approver, new ApproveCheckoffReversalCommand(request))));
        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(ErrorType.Conflict, result.Error?.Type));

        // Its message was lost, so after a while it can be sent again.
        _now = _now.AddMinutes(30);
        Assert.True(Assert.Single(await ListAsync(Approver, openOnly: true)).CanRetry);
        Assert.True((await SendAsAsync(Approver, new RetryCheckoffReversalCommand(request))).IsSuccess);
        await Task.WhenAll(RunReversalsAsync(), RunReversalsAsync()); // two deliveries at once
        await DeliverAsync();
        Assert.Equal((0m, 0m), (await SavedAsync(_wanjiru), await NetAsync("1310")));
        Assert.Equal(("Reversed", 100m), await ProgressAsync(request));
        Assert.Empty(await ListAsync(Approver, openOnly: true));
        await AssertReceivableAgreesAsync();
    }

    private async Task<Guid> PostedAsync(Guid employer, string reference, params CheckoffRowRequest[] rows)
    {
        var batch = await UploadAsync(employer, reference, rows);
        Assert.True(await ValidateAsync(batch), await ProblemsAsync(batch));
        Assert.True((await PostAsync(batch)).IsSuccess);
        await RunPostingAsync();
        await DeliverAsync();
        return batch;
    }

    private async Task<string> ProblemsAsync(Guid batch) =>
        string.Join("; ", (await BatchAsync(batch)).Rows.Select(row => row.ExceptionReason).OfType<string>());

    /// <summary>A batch whose only line paid 400 to LN-1 before its 100 for savings was refused.</summary>
    private async Task<Guid> StuckAsync(Guid employer)
    {
        var batch = await UploadAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 500, 100, 0, [new("LN-1", 400)]));
        Assert.True(await ValidateAsync(batch));
        await SetSavingsTargetAsync(false);
        Assert.True((await PostAsync(batch)).IsSuccess);
        await Assert.ThrowsAsync<InvalidOperationException>(RunPostingAsync);
        await DeliverAsync();
        return batch;
    }

    private Task<AppResponse<Guid>> AskAsync(Guid batch, params Guid[] rows) =>
        SendAsAsync(Clerk, new RequestCheckoffReversalCommand(batch, new(rows, "Wrong month")));

    private async Task<Guid> RequestAsync(Guid batch, params Guid[] rows)
    {
        var requested = await AskAsync(batch, rows);
        Assert.True(requested.IsSuccess, requested.Error?.Message);
        return requested.Data;
    }

    private async Task ApproveAsync(Guid request)
    {
        var approved = await SendAsAsync(Approver, new ApproveCheckoffReversalCommand(request));
        Assert.True(approved.IsSuccess, approved.Error?.Message);
    }

    /// <summary>Delivers the latest approval or retry.</summary>
    private async Task RunReversalsAsync()
    {
        var context = Substitute.For<ConsumeContext<CheckoffReversalStarted>>();
        context.Message.Returns(_others.OfType<CheckoffReversalStarted>().Last());
        _actingAs.Value = context.Message.ActorId; // as the background context does
        await new CheckoffReversalStartedConsumer(_services.GetRequiredService<IServiceScopeFactory>()).Consume(context);
    }

    /// <summary>Banking's answer about the guarantors' savings, and what Loans tells CheckOff after it.</summary>
    private async Task AnswerAsync(bool succeeded)
    {
        var instruction = _others.OfType<GuarantorReservationInstruction>().Last();
        Assert.Equal(("Reinstate", Clerk, Approver), (instruction.Operation, instruction.RequestedBy, instruction.ApprovedBy));
        var answered = await SendAsync(new ApplyGuarantorReservationOutcomeCommand(new GuarantorReservationOutcome(
            _tenantId, instruction.OperationId, instruction.LoanId, instruction.Operation, succeeded, succeeded ? null : "The guarantee is under review.", [])));

        Assert.True(answered.IsSuccess, answered.Error?.Message);
        var context = Substitute.For<ConsumeContext<CheckoffRepaymentReversalFinished>>();
        context.Message.Returns(_others.OfType<CheckoffRepaymentReversalFinished>().Last());
        _actingAs.Value = context.Message.DecidedBy;
        await new CheckoffRepaymentReversalFinishedConsumer(_services.GetRequiredService<IServiceScopeFactory>()).Consume(context);
    }

    private async Task<(string Status, decimal Reversed)> ProgressAsync(Guid request)
    {
        var reversal = (await ListAsync(Approver, openOnly: false)).Single(entry => entry.Id == request);
        return (reversal.Status, reversal.ReversedAmount);
    }

    private async Task<List<CheckoffReversalResponse>> ListAsync(string actor, bool openOnly) =>
        [.. (await SendAsAsync(actor, new GetCheckoffReversalsQuery(new() { OpenOnly = openOnly }))).Data!.Items];

    private async Task<List<EmployerStatementLine>> StatementAsync(Guid employer) =>
        (await SendAsync(new GetEmployerDetailsQuery(employer))).Data!.Statement;

    private async Task<decimal> OwedAsync(Guid employer) => (await SendAsync(new GetEmployerDetailsQuery(employer))).Data!.Employer.Owed;

    private async Task SetSavedAsync(Guid member, decimal balance)
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts.Where(account => account.MemberId == member)
            .ExecuteUpdateAsync(set => set.SetProperty(account => account.Balance, balance));
    }

    private async Task GuaranteeAsync(string number, Guid guarantor)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LoansDBContext>();
        var loan = await db.LoanApplications.SingleAsync(l => l.ApplicationNumber == number);
        var pledge = LoanGuarantor.Create(_tenantId, loan.Id, guarantor, loan.PrincipalAmount, Clerk);
        (pledge.Status, pledge.AcceptedAmount, pledge.LockedAmount) = (GuarantorStatus.Committed, loan.PrincipalAmount, loan.PrincipalAmount);
        (pledge.SavingsAccountId, pledge.ReservationExpiresAt) = (Guid.CreateVersion7(), _now.AddDays(1));
        db.Add(pledge);
        await db.SaveChangesAsync();
    }

    /// <summary>As Banking does once a loan is closed.</summary>
    private async Task ReleaseGuaranteesAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        Assert.Equal(
            1,
            await scope.ServiceProvider.GetRequiredService<LoansDBContext>().LoanGuarantors
                .Where(pledge => pledge.Status == GuarantorStatus.ReleasePending)
                .ExecuteUpdateAsync(set => set.SetProperty(pledge => pledge.Status, GuarantorStatus.Released)));
    }
}
