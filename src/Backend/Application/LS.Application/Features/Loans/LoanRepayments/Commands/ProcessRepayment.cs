using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Application.Features.Loans.Guarantors;
using LS.Application.Features.Loans.Reversals;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Domain.Features.Loans;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Extensions;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.Loans.LoanRepayments.Commands;

public class ProcessRepaymentCommand : IRequest<AppResponse<Guid>>, INoCacheInvalidation
{
    public Guid LoanApplicationId { get; set; }
    public decimal Amount { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? PaymentChannelGlAccountId { get; set; }

    /// <summary>Who owes the money until it is paid over. Set by other modules, never by a request to the API.</summary>
    [JsonIgnore]
    public LedgerSubjectKey? ReceivedFrom { get; init; }
}

internal sealed partial class ProcessRepaymentCommandHandler(
    ILoansUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IContextEventPublisher<ILoansUnitOfWork> publisher,
    ILogger<ProcessRepaymentCommandHandler> logger, TimeProvider clock,
    IBranchDirectory branches,
    LoanAccountWriter accounts)
    : IRequestHandler<ProcessRepaymentCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(ProcessRepaymentCommand request, CancellationToken cancellationToken)
    {
        // Checked here as well as in the ledger, so an inactive branch is refused before the posting is queued.
        if (request.BranchId is { } branchId && !await branches.IsActiveAsync(branchId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("Choose an active branch for the repayment."));
        }

        return await RepayAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private Task<AppResponse<Guid>> RepayAsync(ProcessRepaymentCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var tenantId = tenantProvider.TenantId;
                var actorId = actorProvider.ActorId;

                if (tenantId == Guid.Empty)
                {
                    return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
                }

                if (request.Amount <= 0 || string.IsNullOrWhiteSpace(request.ReceiptNumber) || request.ReceiptNumber.Length > 50)
                {
                    return AppResponses.Failure<Guid>("A positive amount and valid receipt number are required.");
                }

                var prior = await unitOfWork.LoanApplicationRepository.FirstOrDefaultAsync(
                    q => q.Where(l => l.TenantId == tenantId)
                        .SelectMany(l => l.Repayments)
                        .Where(r => r.ReceiptNumber == request.ReceiptNumber && r.ReversedAt == null),
                    cancellationToken);

                if (prior is not null)
                {
                    return prior.LoanApplicationId == request.LoanApplicationId && prior.TotalAmount == request.Amount
                        ? AppResponses.Success(prior.Id)
                        : AppResponses.Failure<Guid>("This receipt number is already associated with different repayment details.");
                }

                var loan = await unitOfWork.LoanApplicationRepository.FindByIdAsync(request.LoanApplicationId, cancellationToken).ConfigureAwait(false);

                if (loan == null || loan.TenantId != tenantId)
                {
                    return AppResponses.NotFound<Guid>("Loan application not found.");
                }

                if (!LoanStatuses.CanBeRepaid(loan.Status))
                {
                    return AppResponses.Failure<Guid>("This loan is not eligible for repayment.");
                }

                if (LoanReversalRules.WhyLocked(loan) is { } locked)
                {
                    return AppResponses.Failure<Guid>(locked);
                }

                var now = clock.GetUtcNow();
                var today = KenyaTime.DateOf(now);
                var account = await accounts.OpenAsync(loan, now, cancellationToken).ConfigureAwait(false);

                if (request.Amount > account.SettlementAmount(today))
                {
                    return AppResponses.Failure<Guid>(
                        $"Repayment exceeds the outstanding balance. {account.SettlementAmount(today).ToKes()} settles this loan today.");
                }

                var repayment = LoanRepayment.Create(
                    tenantId: tenantId,
                    loanApplicationId: loan.Id,
                    receiptNumber: request.ReceiptNumber,
                    totalAmount: request.Amount,
                    principalComponent: 0,
                    interestComponent: 0,
                    penaltyComponent: 0,
                    createdBy: actorId);

                repayment.PaymentDate = now;
                (repayment.InterestComponent, repayment.PrincipalComponent) = account.Pay(repayment.Id, request.Amount, today);

                // A reversed repayment left its journal under this number, and the ledger takes each reference once.
                if (await unitOfWork.LoanRepaymentRepository
                    .AnyAsync(r => r.TenantId == tenantId && r.ReceiptNumber == request.ReceiptNumber, cancellationToken)
                    .ConfigureAwait(false))
                {
                    repayment.JournalReference = $"{request.ReceiptNumber}-{repayment.Id:N}";
                }

                await unitOfWork.LoanRepaymentRepository.CreateAsync(repayment, cancellationToken);
                await accounts.SaveAsync(loan, account, actorId, now, cancellationToken).ConfigureAwait(false);

                if (account.IsSettled)
                {
                    loan.Close();
                }

                await unitOfWork.LoanApplicationRepository.UpdateAsync(loan, cancellationToken).ConfigureAwait(false);

                await publisher.PublishAsync(
                    LoanJournals.Repayment(loan, repayment, request.BranchId, request.CostCenterId, request.PaymentChannelGlAccountId, request.ReceivedFrom),
                    cancellationToken)
                    .ConfigureAwait(false);

                if (loan.Status == LoanStatus.Closed)
                {
                    await GuarantorReservationMapping.StageReleaseAsync(loan, unitOfWork, publisher, actorId, now, cancellationToken).ConfigureAwait(false);
                }

                LogRepaymentProcessed(logger, repayment.Id, loan.ApplicationNumber, request.Amount);

                return AppResponses.Success(repayment.Id);
            },
            cancellationToken: cancellationToken);

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Repayment {Id} processed for Loan {ApplicationNumber}. Amount: {Amount}")]
    private static partial void LogRepaymentProcessed(ILogger logger, Guid id, string applicationNumber, decimal amount);
}
