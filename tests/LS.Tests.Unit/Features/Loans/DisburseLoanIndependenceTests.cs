using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Loans.LoanApplications.Commands;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Events;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Loans;

public class DisburseLoanIndependenceTests
{
    private readonly ILoansUnitOfWork _uow = Substitute.For<ILoansUnitOfWork>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
    private readonly IContextEventPublisher<ILoansUnitOfWork> _publisher = Substitute.For<IContextEventPublisher<ILoansUnitOfWork>>();
    private readonly LoanApplication _loan;

    public DisburseLoanIndependenceTests()
    {
        _loan = LoanApplication.Create(
            Guid.CreateVersion7(),
            "LN-SYN-1",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            50000,
            12,
            12,
            InterestMethod.ReducingBalance,
            "credit-officer");

        _loan.Status = LoanStatus.Approved;
        _loan.CreditApprovedBy = "credit-committee";
        _uow.LoanApplicationRepository.FindByIdAsync(_loan.Id, Arg.Any<CancellationToken>()).Returns(_loan);
        _uow.ExecuteInTransactionWithRetryAsync(
            Arg.Any<Func<Task<AppResponse<bool>>>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<Func<AppResponse<bool>, bool>?>())
            .Returns(call => call.Arg<Func<Task<AppResponse<bool>>>>()());
    }

    [Theory]
    [InlineData("credit-officer")]
    [InlineData("CREDIT-COMMITTEE")]
    public async Task The_applicant_officer_or_the_approver_cannot_disburse(string disburser)
    {
        _actor.ActorId.Returns(disburser);

        var result = await Handle();

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(LoanStatus.Approved, _loan.Status);
        Assert.Null(_loan.DisbursementRequestedBy);
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync<GuarantorReservationInstruction>(default!, default);
    }

    [Fact]
    public async Task An_independent_disbursing_officer_passes_the_check()
    {
        _actor.ActorId.Returns("disbursement-officer");

        var result = await Handle();

        // No amortization strategy is registered, so the next rule stops it: the independence check let it through.
        Assert.Equal(ErrorType.BusinessRule, result.Error?.Type);
    }

    private Task<AppResponse<bool>> Handle() =>
        new DisburseLoanCommandHandler(
            _uow, [], _actor, _publisher, TimeProvider.System, Substitute.For<LS.Application.Features.Shared.Branches.Contracts.Interfaces.IBranchDirectory>())
            .Handle(new DisburseLoanCommand(_loan.Id), CancellationToken.None);
}
