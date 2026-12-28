using FluentValidation;
using LS.Application.Contracts.Interfaces.Common;
using LS.Infrastructure.Messaging.Consumers.Accounting;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Banking.Contracts.Implementations;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Banking.Savings.Commands;
using LS.Application.Features.Banking.Shares.Commands;
using LS.Application.Features.CheckOff.Commands.Batches;
using LS.Application.Features.CheckOff.Commands.Employers;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Application.Features.CheckOff.Jobs;
using LS.Application.Features.CheckOff.Ledger;
using LS.Application.Features.CheckOff.Queries.Batches;
using LS.Application.Features.CheckOff.Queries.Employers;
using LS.Application.Features.CheckOff.Services;
using LS.Application.Features.Loans.Contracts.Implementations;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Common;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Banking.DataContext;
using LS.Persistence.Features.CheckOff.DataContext;
using LS.Persistence.Features.Loans.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.CheckOff.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using System.Text.Json;

namespace LS.Tests.Integration;

/// <summary>Employers, their files and their payments, with CheckOff, Banking, Loans and Accounting each on a database of its own.</summary>
public sealed partial class CheckoffTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Clerk = "00000000-0000-0000-0000-000000000001";
    private const string Validator = "00000000-0000-0000-0000-000000000002";
    private const string FinanceManager = "00000000-0000-0000-0000-000000000003";
    private static readonly string[] Suffixes = ["_banking", "_accounting", "_loans", "_checkoff"];

    // The tenant the standard chart of accounts is seeded for.
    private readonly Guid _tenantId = new("0194f700-0000-7000-8000-000000000001");
    private readonly string _database = "checkoff_" + Guid.CreateVersion7().ToString("N");
    private readonly List<JournalPostingRequestedIntegrationEvent> _journals = [];
    private readonly List<CheckoffPostingRequested> _postings = [];
    private readonly Guid _wanjiru = Guid.CreateVersion7();
    private readonly Guid _otieno = Guid.CreateVersion7();
    private readonly SavingsProduct _savings = SavingsProduct.Create("Ordinary", "ORD", 0, 0, true, 0, null, null, false, Clerk);
    private readonly ShareProduct _shares = ShareProduct.Create("Shares", "SHR", 100, 1, Clerk);
    private readonly AsyncLocal<string?> _actingAs = new();
    private ServiceProvider _services = null!;
    private DateTimeOffset _now = DateTimeOffset.UtcNow;
    private DateOnly? _lockedThrough;

    public async Task InitializeAsync()
    {
        _services = BuildServices();
        await using var scope = _services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var banking = services.GetRequiredService<BankingDBContext>();
        await banking.Database.EnsureCreatedAsync();
        banking.AddRange(_savings, _shares);
        await banking.SaveChangesAsync();
        await services.GetRequiredService<LoansDBContext>().Database.EnsureCreatedAsync();
        await services.GetRequiredService<CheckOffDBContext>().Database.EnsureCreatedAsync();
        await services.GetRequiredService<AccountingDBContext>().Database.EnsureCreatedAsync();
        await services.GetRequiredService<IWorkspaceSetup>().EnsureAsync(CancellationToken.None);
        Assert.True((await SendAsync(new UseSavingsProductForCheckoffCommand(_savings.Id))).IsSuccess);
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();

        // Together the idle connections of every test would exceed the server's limit.
        foreach (var suffix in Suffixes)
        {
            await using var connection = new Npgsql.NpgsqlConnection(ConnectionString(suffix));
            Npgsql.NpgsqlConnection.ClearPool(connection);
        }
    }

    [Fact]
    public async Task A_posted_batch_pays_each_part_and_the_employer_owes_it_until_it_pays()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, principal: 5000, interest: 100);
        var batch = await UploadAsync(employer, "JAN", new CheckoffRowRequest("E1", "Wanjiru Demo", 2000, 1000, 200, [new("LN-1", 800)]));
        Assert.True(await ValidateAsync(batch));
        Assert.True((await PostAsync(batch)).IsSuccess);
        await RunPostingAsync();
        await DeliverAsync();

        var details = await BatchAsync(batch);
        Assert.Equal(("Posted", 2000m, false), (details.Batch.Status, Assert.Single(details.Rows).PostedAmount, details.CanRetry));
        Assert.Equal((1000m, 2m, 4300m, 0m), (await SavedAsync(_wanjiru), await SharesAsync(_wanjiru), await PrincipalAsync("LN-1"), await InterestAsync("LN-1")));
        Assert.Equal((2000m, 0m, -1000m, -200m), (await NetAsync("1310"), await NetAsync("1010"), await NetAsync("2010"), await NetAsync(BankingStartingAccounts.ShareCapital)));
        await AssertReceivableAgreesAsync();

        // Paid in two parts, the second more than what is left.
        Assert.True((await PayAsync(employer, 1500, "TRF-1")).IsSuccess);
        Assert.Equal(ErrorType.Conflict, (await PayAsync(employer, 1500, "TRF-1")).Error?.Type);
        Assert.True((await PayAsync(employer, 600, "TRF-2")).IsSuccess);
        await DeliverAsync();
        await DeliverAsync(); // a redelivery posts nothing more

        var paid = (await SendAsync(new GetEmployerDetailsQuery(employer))).Data!;
        Assert.Equal(-100m, paid.Employer.Owed);
        Assert.Equal((3, 2000m, 2100m), (paid.Statement.Count, paid.Statement.Sum(line => line.Deducted), paid.Statement.Sum(line => line.Paid)));
        Assert.Equal((-100m, 2100m), (await NetAsync("1310"), await NetAsync("1010")));
        await AssertReceivableAgreesAsync();
    }

    [Fact]
    public async Task A_payment_cannot_be_dated_in_the_future_or_in_a_locked_year()
    {
        var employer = await EmployerAsync();
        var today = DateOnly.FromDateTime(_now.ToKenyaTime().DateTime);
        _lockedThrough = new DateOnly(2025, 12, 31);

        Assert.Contains("future", (await PayAsync(employer, 10, "TRF-1", today.AddDays(1))).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("locked", (await PayAsync(employer, 10, "TRF-1", new DateOnly(2025, 12, 31))).Error!.Message, StringComparison.Ordinal);
        Assert.True((await PayAsync(employer, 10, "TRF-1", today)).IsSuccess);
        Assert.True(Assert.Single(_journals).OccurredAt <= _now);
    }

    [Fact]
    public async Task A_total_is_split_by_the_instruction_only_when_it_adds_up()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 5000);
        var employment = (await MembersAsync(employer)).Single(member => member.MemberId == _wanjiru).EmploymentId;
        var batch = await UploadAsync(employer, "JAN", new CheckoffRowRequest("E1", "Wanjiru Demo", 600));

        Assert.False(await ValidateAsync(batch));
        Assert.Contains("no saved instruction", await ProblemAsync(batch), StringComparison.Ordinal);

        Assert.True((await InstructAsync(employment, new(300, 100, 100, "LN-1"))).IsSuccess);
        Assert.False(await ValidateAsync(batch));
        Assert.Contains("adds up to", await ProblemAsync(batch), StringComparison.Ordinal);

        // Validating again replaces the split of the attempt before, also when that one paid a loan and this one does not.
        Assert.True((await InstructAsync(employment, new(400, 0, 200, "LN-1"))).IsSuccess);
        Assert.True(await ValidateAsync(batch));
        Assert.False((await SendAsAsync(Validator, new ValidateCheckoffBatchCommand(batch))).IsSuccess);
        await ReopenAsync(batch);
        Assert.True((await InstructAsync(employment, new(500, 100, 0, null))).IsSuccess);
        Assert.True(await ValidateAsync(batch));
        Assert.Empty(Assert.Single((await BatchAsync(batch)).Rows).LoanAllocations);
        await ReopenAsync(batch);
        Assert.True((await InstructAsync(employment, new(300, 100, 200, "LN-1"))).IsSuccess);
        Assert.True(await ValidateAsync(batch));
        var row = Assert.Single((await BatchAsync(batch)).Rows);
        Assert.Equal((300m, 100m, 200m), (row.AmountForSavings, row.AmountForShares, row.AmountForLoans));
        Assert.Equal(("LN-1", 200m), (Assert.Single(row.LoanAllocations).LoanNumber, row.LoanAllocations[0].Amount));

        Assert.False((await InstructAsync(employment, new(0, 0, 10, "LN-OTHER"))).IsSuccess);
        Assert.True((await InstructAsync(employment, new(0, 0, 0, null))).IsSuccess);
        Assert.All(await MembersAsync(employer), member => Assert.Null(member.Instruction));
    }

    [Fact]
    public async Task Validation_finds_what_banking_and_loans_would_refuse()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 500);
        await LoanAsync("LN-OTIENO", _otieno, 500);
        await LoanAsync("LN-NEW", _wanjiru, 500, status: LoanStatus.Approved);

        foreach (var (row, expected) in new (CheckoffRowRequest, string)[]
        {
            (new("E1", "", 150, Shares: 150), "whole shares"),
            (new("E1", "", 10, Loans: [new("LN-MISSING", 10)]), "was not found"),
            (new("E1", "", 10, Loans: [new("ln-1", 10)]), "was not found"),
            (new("E1", "", 10, Loans: [new("LN-OTIENO", 10)]), "another member"),
            (new("E1", "", 10, Loans: [new("LN-NEW", 10)]), "not being repaid"),
            (new("E1", "", 501, Loans: [new("LN-1", 501)]), "less than the deduction"),
            (new("E9", "", 10, 10), "payroll number not found")
        })
        {
            var batch = await UploadAsync(employer, $"BAD-{Guid.CreateVersion7():N}", row);
            Assert.False(await ValidateAsync(batch));
            Assert.Contains(expected, await ProblemAsync(batch), StringComparison.Ordinal);
            Assert.False((await PostAsync(batch)).IsSuccess);
        }

        Assert.Empty(_postings);
    }

    [Fact]
    public async Task A_refused_line_waits_while_the_others_post_and_can_be_retried_or_left_out()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 500);
        await LoanAsync("LN-2", _otieno, 500);
        var batch = await UploadAsync(
            employer,
            "JAN",
            new("E1", "", 600, 200, 0, [new("LN-1", 400)]),
            new("E2", "", 600, 200, 0, [new("LN-2", 400)]));

        Assert.True(await ValidateAsync(batch));
        await SetPrincipalAsync("LN-1", 100); // paid at the counter meanwhile
        Assert.True((await PostAsync(batch)).IsSuccess);
        await Assert.ThrowsAsync<InvalidOperationException>(RunPostingAsync);

        var stopped = await BatchAsync(batch);
        Assert.True(stopped.CanRetry);
        var refused = Assert.Single(stopped.Rows, row => row.ExceptionReason is not null);
        Assert.Contains("LN-1", refused.ExceptionReason, StringComparison.Ordinal);
        Assert.Equal((0m, 200m), (await SavedAsync(_wanjiru), await SavedAsync(_otieno)));

        // The people who prepared the batch still may not finish it.
        foreach (var preparer in new[] { Clerk, Validator })
        {
            Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(preparer, new RetryCheckoffBatchCommand(batch))).Error?.Type);
            Assert.Equal(ErrorType.Forbidden, (await SendAsAsync(preparer, new LeaveOutCheckoffLineCommand(batch, refused.Id))).Error?.Type);
        }

        Assert.False((await SendAsync(new CancelCheckoffBatchCommand(batch))).IsSuccess);
        var posted = stopped.Rows.Single(row => row.Id != refused.Id);
        Assert.Equal(ErrorType.Conflict, (await SendAsAsync(FinanceManager, new LeaveOutCheckoffLineCommand(batch, posted.Id))).Error?.Type);

        await SetPrincipalAsync("LN-1", 500);
        Assert.True((await SendAsAsync(FinanceManager, new RetryCheckoffBatchCommand(batch))).IsSuccess);
        await RunPostingAsync();
        Assert.Equal("Posted", (await BatchAsync(batch)).Batch.Status);
        Assert.Equal((200m, 200m, 100m, 100m), (await SavedAsync(_wanjiru), await SavedAsync(_otieno), await PrincipalAsync("LN-1"), await PrincipalAsync("LN-2")));

        // In the next month the line is given up instead.
        var next = await UploadAsync(employer, "FEB", new CheckoffRowRequest("E1", "", 100, Loans: [new("LN-1", 100)]));
        Assert.True(await ValidateAsync(next));
        await SetPrincipalAsync("LN-1", 0);
        Assert.True((await PostAsync(next)).IsSuccess);
        await Assert.ThrowsAsync<InvalidOperationException>(RunPostingAsync);
        var line = Assert.Single((await BatchAsync(next)).Rows).Id;
        Assert.True((await SendAsAsync(FinanceManager, new LeaveOutCheckoffLineCommand(next, line))).IsSuccess);
        var ended = await BatchAsync(next);
        Assert.Equal(("Posted", "Failed", 0m), (ended.Batch.Status, ended.Rows[0].Status, ended.Rows[0].PostedAmount));
        await RunPostingAsync(); // a late delivery changes nothing

        await DeliverAsync();
        await AssertReceivableAgreesAsync();
        Assert.Equal(1200m, await NetAsync("1310"));
    }

    [Fact]
    public async Task A_line_refused_partway_owes_only_what_was_posted()
    {
        var employer = await EmployerAsync();
        await LoanAsync("LN-1", _wanjiru, 500);
        var batch = await UploadAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 500, 100, 0, [new("LN-1", 400)]));
        Assert.True(await ValidateAsync(batch));
        await SetSavingsTargetAsync(false);
        Assert.True((await PostAsync(batch)).IsSuccess);
        await Assert.ThrowsAsync<InvalidOperationException>(RunPostingAsync);
        await DeliverAsync();

        var row = Assert.Single((await BatchAsync(batch)).Rows);
        Assert.Equal(("Validated", 400m), (row.Status, row.PostedAmount));
        Assert.Equal("Wanjiru Demo", row.MemberName); // The file gave no name, so it is the matched member's.
        Assert.Contains("Savings Products", row.ExceptionReason, StringComparison.Ordinal);
        Assert.Equal(400m, await NetAsync("1310"));
        await AssertReceivableAgreesAsync();

        await SetSavingsTargetAsync(true);
        Assert.True((await SendAsAsync(FinanceManager, new RetryCheckoffBatchCommand(batch))).IsSuccess);
        await RunPostingAsync();
        await DeliverAsync();
        Assert.Equal((100m, 100m, 500m), (await SavedAsync(_wanjiru), await PrincipalAsync("LN-1"), await NetAsync("1310")));
        await AssertReceivableAgreesAsync();
    }

    [Fact]
    public async Task A_batch_whose_posting_was_lost_can_be_started_again_after_a_while()
    {
        var employer = await EmployerAsync();
        var batch = await UploadAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 100, 100));
        Assert.True(await ValidateAsync(batch));
        Assert.True((await PostAsync(batch)).IsSuccess);
        Assert.Equal(ErrorType.Conflict, (await SendAsAsync(FinanceManager, new RetryCheckoffBatchCommand(batch))).Error?.Type);

        _now = _now.AddMinutes(30);
        Assert.True((await BatchAsync(batch)).CanRetry);
        Assert.True((await SendAsAsync(FinanceManager, new RetryCheckoffBatchCommand(batch))).IsSuccess);
        Assert.Equal(2, _postings.Count);
    }

    [Fact]
    public async Task A_batch_can_be_replaced_or_cancelled_and_its_reference_used_again()
    {
        var employer = await EmployerAsync();
        var first = await UploadAsync(employer, "JAN", new CheckoffRowRequest("E9", "", 100, 100));
        Assert.Equal(ErrorType.Conflict, (await TryUploadAsync(employer, "JAN", null, new CheckoffRowRequest("E1", "", 100, 100))).Error?.Type);

        var second = await TryUploadAsync(employer, "JAN", first, new CheckoffRowRequest("E1", "", 100, 100));
        Assert.True(second.IsSuccess, second.Error?.Message);
        Assert.Equal("Cancelled", (await BatchAsync(first)).Batch.Status);
        Assert.False((await SendAsync(new ValidateCheckoffBatchCommand(first))).IsSuccess);

        Assert.True((await SendAsync(new CancelCheckoffBatchCommand(second.Data))).IsSuccess);
        await UploadAsync(employer, "JAN", new CheckoffRowRequest("E1", "", 100, 100));
    }

    [Fact]
    public async Task Payroll_numbers_are_unique_among_current_members_only()
    {
        var employer = await EmployerAsync();
        var newcomer = Guid.CreateVersion7();
        Assert.Contains("another member", (await LinkAsync(employer, newcomer, "E1")).Error!.Message, StringComparison.Ordinal);
        Assert.Contains("already has payroll number", (await LinkAsync(employer, _wanjiru, "E7")).Error!.Message, StringComparison.Ordinal);

        var employment = (await MembersAsync(employer)).Single(member => member.MemberId == _wanjiru).EmploymentId;
        Assert.True((await InstructAsync(employment, new(10, 0, 0, null))).IsSuccess);
        Assert.True((await SendAsync(new EndEmploymentCommand(employment))).IsSuccess);
        Assert.True((await LinkAsync(employer, newcomer, "E1")).IsSuccess);
        Assert.Null((await MembersAsync(employer)).Single(member => member.MemberId == newcomer).Instruction);

        var details = (await SendAsync(new GetEmployerDetailsQuery(employer))).Data!.Employer;
        var inactive = new EmployerRequest(details.Name, details.ContactPerson, details.Email, details.PhoneNumber, IsActive: false);
        Assert.True((await SendAsync(new UpdateEmployerCommand(employer, inactive))).IsSuccess);
        Assert.False((await LinkAsync(employer, _wanjiru, "E8")).IsSuccess);
        Assert.False((await TryUploadAsync(employer, "JAN", null, new CheckoffRowRequest("E1", "", 100, 100))).IsSuccess);
        Assert.Equal(ErrorType.Conflict, (await SendAsync(new RegisterEmployerCommand(inactive))).Error?.Type);
    }

    [Fact]
    public async Task Choosing_a_product_for_checkoff_replaces_the_one_chosen_before()
    {
        var savings = SavingsProduct.Create("Second", "SEC", 0, 0, true, 0, null, null, false, Clerk);
        var shares = ShareProduct.Create("Second", "SH2", 50, 1, Clerk);
        var retired = ShareProduct.Create("Retired", "SH3", 50, 1, Clerk);
        retired.IsActive = false;

        await using (var scope = _services.CreateAsyncScope())
        {
            var banking = scope.ServiceProvider.GetRequiredService<BankingDBContext>();
            banking.AddRange(savings, shares, retired);
            await banking.SaveChangesAsync();
        }

        await using var check = _services.CreateAsyncScope();
        var targets = check.ServiceProvider.GetRequiredService<ICheckoffDepositTargets>();
        Assert.NotNull((await targets.CheckAsync(_tenantId, default)).SharesProblem); // two products and none chosen

        Assert.False((await SendAsync(new UseShareProductForCheckoffCommand(retired.Id))).IsSuccess);
        Assert.True((await SendAsync(new UseSavingsProductForCheckoffCommand(savings.Id))).IsSuccess);
        Assert.True((await SendAsync(new UseShareProductForCheckoffCommand(_shares.Id))).IsSuccess);
        Assert.True((await SendAsync(new UseShareProductForCheckoffCommand(shares.Id))).IsSuccess);

        Assert.Equal((null, null, 50m), await targets.CheckAsync(_tenantId, default) is var ready ? (ready.SavingsProblem, ready.SharesProblem, ready.SharePrice) : default);
        Assert.Equal(savings.Id, await targets.ResolveSavingsProductAsync(_tenantId, "CHK:new:S", default));
        Assert.Equal(shares.Id, await targets.ResolveShareProductAsync(_tenantId, "CHK:new:H", default));
    }

    private async Task<Guid> EmployerAsync()
    {
        var added = await SendAsync(new RegisterEmployerCommand(new("Demo County Schools", "Akinyi Demo", "payroll@example.com", "0700000000")));
        Assert.True(added.IsSuccess, added.Error?.Message);
        Assert.True((await LinkAsync(added.Data, _wanjiru, "E1")).IsSuccess);
        Assert.True((await LinkAsync(added.Data, _otieno, "E2")).IsSuccess);
        return added.Data;
    }

    private Task<AppResponse<Guid>> LinkAsync(Guid employer, Guid member, string payrollNumber) =>
        SendAsync(new LinkMemberToEmployerCommand(employer, new(member, payrollNumber)));

    private async Task<List<EmployedMemberResponse>> MembersAsync(Guid employer) =>
        (await SendAsync(new GetEmployerDetailsQuery(employer))).Data!.Members;

    private Task<AppResponse<bool>> InstructAsync(Guid employment, CheckoffInstructionRequest request) =>
        SendAsync(new SetCheckoffInstructionCommand(employment, request));

    private Task<AppResponse<Guid>> PayAsync(Guid employer, decimal amount, string reference, DateOnly? on = null) =>
        SendAsync(new RecordEmployerPaymentCommand(
            employer, new(amount, on ?? DateOnly.FromDateTime(_now.ToKenyaTime().DateTime), reference)));

    private Task<AppResponse<Guid>> TryUploadAsync(Guid employer, string reference, Guid? replaces, params CheckoffRowRequest[] rows) =>
        SendAsAsync(Clerk, new UploadCheckoffBatchCommand(new(employer, reference, new DateOnly(2026, 1, 15), rows, replaces)));

    private async Task<Guid> UploadAsync(Guid employer, string reference, params CheckoffRowRequest[] rows)
    {
        var uploaded = await TryUploadAsync(employer, reference, null, rows);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.Message);
        return uploaded.Data;
    }

    private async Task<bool> ValidateAsync(Guid batch)
    {
        var validated = await SendAsAsync(Validator, new ValidateCheckoffBatchCommand(batch));
        Assert.True(validated.IsSuccess, validated.Error?.Message);
        return validated.Data;
    }

    /// <summary>As if one of its lines had failed, which is what lets a batch be validated again.</summary>
    private async Task ReopenAsync(Guid batch)
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CheckOffDBContext>().CheckoffBatches.Where(b => b.Id == batch)
            .ExecuteUpdateAsync(set => set.SetProperty(b => b.Status, CheckoffBatchStatus.Failed));
    }

    private Task<AppResponse<bool>> PostAsync(Guid batch) => SendAsAsync(FinanceManager, new PostCheckoffBatchCommand(batch));

    private async Task<CheckoffBatchDetailsResponse> BatchAsync(Guid batch) => (await SendAsync(new GetCheckoffBatchDetailsQuery(batch))).Data!;

    private async Task<string> ProblemAsync(Guid batch) => Assert.Single((await BatchAsync(batch)).Rows).ExceptionReason!;

    private async Task RunPostingAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var child = ActivatorUtilities.CreateInstance<ChildCheckoffChunkJob>(scope.ServiceProvider);
        await ActivatorUtilities.CreateInstance<MasterCheckoffBatchJob>(scope.ServiceProvider, child).ExecuteAsync(_postings[^1].BatchId, CancellationToken.None);
    }

    private async Task DeliverAsync()
    {
        foreach (var journal in _journals)
        {
            await using var scope = _services.CreateAsyncScope();
            var context = Substitute.For<ConsumeContext<JournalPostingRequestedIntegrationEvent>>();
            context.Message.Returns(JsonSerializer.Deserialize<JournalPostingRequestedIntegrationEvent>(JsonSerializer.Serialize(journal))!);
            context.MessageId.Returns(Guid.CreateVersion7());
            await scope.ServiceProvider.GetRequiredService<JournalPostingRequestedConsumer>().Consume(context);
        }

        await using var check = _services.CreateAsyncScope();
        Assert.Empty(await check.ServiceProvider.GetRequiredService<AccountingDBContext>()
            .Set<AccountingIntegrationError>()
            .Select(error => error.ErrorMessage)
            .ToListAsync());
    }

    /// <summary>What CheckOff says employers owe is what the ledger holds, as in the balance check.</summary>
    private async Task AssertReceivableAgreesAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var balances = await ActivatorUtilities.CreateInstance<CheckOffSubledgerBalances>(scope.ServiceProvider).GetAsync(CancellationToken.None);
        Assert.Equal(await NetAsync(CheckOffStartingAccounts.EmployerReceivable), Assert.Single(balances).Amount);
    }

    /// <summary>What the journals of these tests left on an account. The seeded opening journal is not one of them.</summary>
    private async Task<decimal> NetAsync(string accountCode)
    {
        var references = _journals.ConvertAll(journal => journal.Reference);
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var account = await db.Accounts.SingleAsync(a => a.AccountCode == accountCode);
        return await db.Journals.Where(journal => references.Contains(journal.ReferenceNumber))
            .SelectMany(journal => journal.Lines)
            .Where(line => line.AccountId == account.Id)
            .SumAsync(line => line.Debit - line.Credit);
    }

    private async Task LoanAsync(string number, Guid member, decimal principal, decimal interest = 0, LoanStatus status = LoanStatus.Disbursed)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LoansDBContext>();
        var product = LoanProduct.Create(_tenantId, $"P-{number}", "Normal", null, 12, InterestMethod.ReducingBalance, 12, 1_000_000, Clerk);
        var loan = LoanApplication.Create(_tenantId, number, member, product.Id, principal, 12, 12, InterestMethod.ReducingBalance, Clerk);
        (loan.Status, loan.OutstandingPrincipal, loan.OutstandingInterest) = (status, principal, interest);
        db.AddRange(product, loan);
        await db.SaveChangesAsync();

        var accounting = scope.ServiceProvider.GetRequiredService<AccountingDBContext>();
        var accounts = await accounting.Accounts.ToDictionaryAsync(account => account.AccountCode, account => account.Id);
        accounting.Add(new LedgerAccountMapping
        {
            TenantId = _tenantId,
            Subject = LoanLedgerSubjects.LoanProduct,
            SubjectId = product.Id,
            ControlGlAccountId = accounts[LoanStartingAccounts.NormalLoans],
            InterestGlAccountId = accounts[LoanStartingAccounts.InterestIncome],
            Description = "Demo loan product",
            CreatedBy = Clerk
        });

        await accounting.SaveChangesAsync();
    }

    private async Task SetPrincipalAsync(string number, decimal principal)
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LoansDBContext>().LoanApplications.Where(loan => loan.ApplicationNumber == number)
            .ExecuteUpdateAsync(set => set.SetProperty(loan => loan.OutstandingPrincipal, principal));
    }

    private async Task SetSavingsTargetAsync(bool isTarget)
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsProducts
            .ExecuteUpdateAsync(set => set.SetProperty(product => product.IsDefaultCheckoffTarget, isTarget));
    }

    private async Task<decimal> PrincipalAsync(string number) => (await LoanAsync(number)).OutstandingPrincipal;

    private async Task<decimal> InterestAsync(string number) => (await LoanAsync(number)).OutstandingInterest;

    private async Task<LoanApplication> LoanAsync(string number)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LoansDBContext>().LoanApplications.SingleAsync(loan => loan.ApplicationNumber == number);
    }

    private async Task<decimal> SavedAsync(Guid member)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BankingDBContext>().SavingsAccounts
            .Where(account => account.MemberId == member)
            .SumAsync(account => account.Balance);
    }

    private async Task<decimal> SharesAsync(Guid member)
    {
        await using var scope = _services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<BankingDBContext>().Set<ShareAccount>()
            .Where(account => account.MemberId == member)
            .ToListAsync())
            .Sum(account => (decimal)account.TotalShares);
    }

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

    private ServiceProvider BuildServices()
    {
        var tenant = Substitute.For<ICurrentTenantProvider>();
        tenant.TenantId.Returns(_tenantId);
        var actor = Substitute.For<ICurrentActorProvider>();
        actor.ActorId.Returns(_ => _actingAs.Value ?? Clerk);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_ => _now);
        var locks = Substitute.For<ILedgerLocks>();
        locks.GetLockedThroughAsync(default).ReturnsForAnyArgs(_ => _lockedThrough);
        var members = Substitute.For<IMemberDirectory>();
        members.CanPayInAsync(default, default, default).ReturnsForAnyArgs(true);
        members.ExistsInTenantAsync(default, default, default).ReturnsForAnyArgs(true);
        members.GetMembersWhoCanPayInAsync(default!, default, default).ReturnsForAnyArgs(call => call.Arg<IReadOnlyCollection<Guid>>().ToHashSet());
        members.GetDisplayNamesAsync(default!, default).ReturnsForAnyArgs(call => call.Arg<IReadOnlyCollection<Guid>>().ToDictionary(id => id, _ => "Wanjiru Demo"));

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(tenant);
        services.AddSingleton(actor);
        services.AddSingleton(clock);
        services.AddSingleton(locks);
        services.AddSingleton(members);
        AnyBranchIsActive.Register(services);
        services.AddScoped<LS.Infrastructure.Contracts.Implementations.Common.BackgroundExecutionContext>();
        services.AddScoped(_ => new BankingDBContext(Options<BankingDBContext>("_banking"), tenant, actor));
        services.AddScoped(_ => new AccountingDBContext(Options<AccountingDBContext>("_accounting"), tenant, actor));
        services.AddScoped(_ => new LoansDBContext(Options<LoansDBContext>("_loans"), tenant, actor));
        services.AddScoped(_ => new CheckOffDBContext(Options<CheckOffDBContext>("_checkoff"), tenant, actor));
        services.AddMediatR(c =>
        {
            c.RegisterServicesFromAssemblyContaining<PostCheckoffBatchCommand>();
            c.AddOpenBehavior(typeof(LS.Application.Behaviours.ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssemblyContaining<PostCheckoffBatchCommand>(includeInternalTypes: true);
        services.AddSingleton<IContextEventPublisher<IBankingUnitOfWork>>(new Recorder<IBankingUnitOfWork>(_journals, _postings, _others));
        services.AddSingleton<IContextEventPublisher<ILoansUnitOfWork>>(new Recorder<ILoansUnitOfWork>(_journals, _postings, _others));
        services.AddSingleton<IContextEventPublisher<ICheckOffUnitOfWork>>(new Recorder<ICheckOffUnitOfWork>(_journals, _postings, _others));
        services.AddSingleton<IBackgroundRequestSender, ScopedSender>();
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddScoped<CheckoffLineChecks>();
        services.AddScoped<ICheckoffDepositTargets, CheckoffDepositTargets>();
        services.AddScoped<ILoanOwnershipQueries, LoanOwnershipQueries>();
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddSingleton<LedgerSubjectCatalog>();
        services.AddSingleton<ILedgerSubjects, BankingLedgerSubjects>();
        services.AddSingleton<ILedgerSubjects, LoanLedgerSubjects>();
        services.AddSingleton<ILedgerSubjects, CheckOffLedgerSubjects>();
        services.AddSingleton<IStartingAccounts, BankingStartingAccounts>();
        services.AddSingleton<IStartingAccounts, LoanStartingAccounts>();
        services.AddSingleton<IStartingAccounts, CheckOffStartingAccounts>();
        services.AddScoped<IWorkspaceSetup, ChartOfAccountsSetup>();
        services.AddScoped<JournalPostingRequestedConsumer>();
        AddReversals(services);

        var implementations = typeof(BankingDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(IBankingUnitOfWork), typeof(IAccountingUnitOfWork), typeof(ILoansUnitOfWork), typeof(ICheckOffUnitOfWork) }
            .SelectMany(unit => unit.GetProperties().Select(property => property.PropertyType).Append(unit)))
        {
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        return services.BuildServiceProvider();
    }

    private DbContextOptions<TContext> Options<TContext>(string suffix) where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseNpgsql(ConnectionString(suffix)).Options;

    private string ConnectionString(string suffix) =>
        new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _database + suffix }.ConnectionString;

    private sealed class Recorder<TUnitOfWork>(
        List<JournalPostingRequestedIntegrationEvent> journals, List<CheckoffPostingRequested> postings, List<object> others)
        : IContextEventPublisher<TUnitOfWork> where TUnitOfWork : class, LS.Domain.Shared.Contracts.ITransactionalUnitOfWork
    {
        public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class
        {
            if (message is JournalPostingRequestedIntegrationEvent journal)
            {
                journals.Add(journal);
            }
            else if (message is CheckoffPostingRequested posting)
            {
                postings.Add(posting);
            }
            else
            {
                others.Add(message);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class ScopedSender(IServiceScopeFactory scopes) : IBackgroundRequestSender
    {
        public async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken)
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, cancellationToken);
        }
    }
}
