using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Loans.IntegrationEvents;
using LS.Application.Features.Loans.LoanApplications.Commands;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.Loans;

public class ReissueLoanLedgerEventTests
{
    private readonly ILoansUnitOfWork _uow = Substitute.For<ILoansUnitOfWork>();
    private readonly IContextEventPublisher<ILoansUnitOfWork> _publisher = Substitute.For<IContextEventPublisher<ILoansUnitOfWork>>();
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly Guid _productId = Guid.CreateVersion7();

    [Fact]
    public async Task Disbursement_is_reissued_with_its_original_identity_date_and_the_loan_product()
    {
        var loan = Loan(LoanStatus.Disbursed);
        _uow.LoanApplicationRepository.FindByIdAsync(loan.Id, Arg.Any<CancellationToken>()).Returns(loan);

        var result = await Handle(nameof(LoanDisbursedIntegrationEvent), loan.Id);

        Assert.True(result.IsSuccess);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<LoanDisbursedIntegrationEvent>(e => e.EventId == loan.Id && e.OccurredAt == loan.DisbursementDate
                && e.LoanProductId == _productId && e.Amount == loan.PrincipalAmount && e.TenantId == _tenantId),
            Arg.Any<CancellationToken>());
        await _uow.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(LoanStatus.Approved)]
    [InlineData(LoanStatus.Cancelled)]
    [InlineData(LoanStatus.DisbursementPending)]
    public async Task A_loan_that_was_never_disbursed_cannot_reissue_a_disbursement(LoanStatus status)
    {
        var loan = Loan(status);
        _uow.LoanApplicationRepository.FindByIdAsync(loan.Id, Arg.Any<CancellationToken>()).Returns(loan);

        Assert.False((await Handle(nameof(LoanDisbursedIntegrationEvent), loan.Id)).IsSuccess);
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync<LoanDisbursedIntegrationEvent>(default!, default);
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Repayment_is_reissued_from_the_recorded_components()
    {
        var loan = Loan(LoanStatus.Disbursed);
        var repayment = new LoanRepayment
        {
            Id = Guid.CreateVersion7(), TenantId = _tenantId, LoanApplicationId = loan.Id, ReceiptNumber = "RCP-9",
            TotalAmount = 1500, PrincipalComponent = 1000, InterestComponent = 500, PenaltyComponent = 0,
            PaymentDate = DateTimeOffset.UtcNow.AddDays(-2), CreatedBy = "teller"
        };
        _uow.LoanRepaymentRepository.FindByIdAsync(repayment.Id, Arg.Any<CancellationToken>()).Returns(repayment);
        _uow.LoanApplicationRepository.FindByIdAsync(loan.Id, Arg.Any<CancellationToken>()).Returns(loan);

        Assert.True((await Handle(nameof(LoanRepaymentIntegrationEvent), repayment.Id)).IsSuccess);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<LoanRepaymentIntegrationEvent>(e => e.EventId == repayment.Id && e.OccurredAt == repayment.PaymentDate
                && e.Amount == 1500 && e.PrincipalComponent == 1000 && e.InterestComponent == 500
                && e.ReceiptNumber == "RCP-9" && e.LoanProductId == _productId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_source_or_event_type_publishes_nothing()
    {
        Assert.False((await Handle(nameof(LoanRepaymentIntegrationEvent), Guid.CreateVersion7())).IsSuccess);
        Assert.False((await Handle("GuarantorRecoveryCompletedIntegrationEvent", Guid.CreateVersion7())).IsSuccess);
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    private LoanApplication Loan(LoanStatus status) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = _tenantId,
        ApplicationNumber = "LN-9",
        MemberId = Guid.CreateVersion7(),
        LoanProductId = _productId,
        PrincipalAmount = 4000,
        Status = status,
        DisbursementDate = status == LoanStatus.Disbursed ? DateTimeOffset.UtcNow.AddDays(-3) : null,
        CreatedBy = "maker"
    };

    private Task<LS.SharedKernel.Dtos.Common.AppResponse<bool>> Handle(string eventType, Guid sourceEventId) =>
        new ReissueLoanLedgerEventCommandHandler(_uow, _publisher)
            .Handle(new ReissueLoanLedgerEventCommand(eventType, sourceEventId), CancellationToken.None);
}
