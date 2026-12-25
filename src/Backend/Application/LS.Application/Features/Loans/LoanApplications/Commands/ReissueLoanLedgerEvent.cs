using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Accounting.Contracts;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Loans.LoanApplications.Commands;

/// <summary>
/// Asks Accounting to post a loan movement again from the Loans records, with its original identity and date, so the
/// dead-letter record is resolved. Ledger posting is idempotent by reference, so a reissue never posts twice.
/// </summary>
// No cache invalidation: Publishes an existing loan ledger event again through the Loans outbox. It changes no loan state that a cached read serves.
public sealed record ReissueLoanLedgerEventCommand(string EventType, Guid SourceEventId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ReissueLoanLedgerEventCommandHandler(
    ILoansUnitOfWork unitOfWork,
    IContextEventPublisher<ILoansUnitOfWork> publisher,
    IMemberFundsQueries memberFunds)
    : IRequestHandler<ReissueLoanLedgerEventCommand, AppResponse<bool>>
{
    private static readonly LoanStatus[] Disbursed =
        [LoanStatus.Disbursed, LoanStatus.Active, LoanStatus.Arrears, LoanStatus.Defaulted, LoanStatus.Closed];

    public async Task<AppResponse<bool>> Handle(ReissueLoanLedgerEventCommand request, CancellationToken cancellationToken)
    {
        switch (request.EventType)
        {
            case LoanLedgerEvents.Disbursed:
                {
                    // A disbursement event's identity is the loan's identity.
                    var loan = await unitOfWork.LoanApplicationRepository.FindByIdAsync(request.SourceEventId, cancellationToken).ConfigureAwait(false);

                    if (loan is null)
                    {
                        return AppResponses.NotFound<bool>("The disbursed loan was not found.");
                    }

                    if (!Disbursed.Contains(loan.Status) || loan.DisbursementDate is null)
                    {
                        return AppResponses.Failure<bool>("Only a disbursed loan can reissue its disbursement posting.");
                    }

                    await publisher.PublishAsync(LoanJournals.Disbursement(loan), cancellationToken).ConfigureAwait(false);
                    break;
                }

            case LoanLedgerEvents.Repaid or LoanLedgerEvents.Recovered:
                {
                    // A repayment event's identity is the repayment's identity.
                    var repayment = await unitOfWork.LoanRepaymentRepository.FindByIdAsync(request.SourceEventId, cancellationToken).ConfigureAwait(false);

                    if (repayment is null)
                    {
                        return AppResponses.NotFound<bool>("The loan repayment was not found.");
                    }

                    var loan = await unitOfWork.LoanApplicationRepository.FindByIdAsync(repayment.LoanApplicationId, cancellationToken).ConfigureAwait(false);

                    if (loan is null)
                    {
                        return AppResponses.NotFound<bool>("The repaid loan was not found.");
                    }

                    // A recovery is recorded as a repayment with the recovery's identity.
                    var journal = request.EventType == LoanLedgerEvents.Recovered
                        ? LoanJournals.Recovery(
                            loan,
                            repayment,
                            await memberFunds.ListGuarantorRecoveryLinesAsync(repayment.Id, cancellationToken).ConfigureAwait(false))
                        : LoanJournals.Repayment(loan, repayment, receivedFrom: CheckoffPayments.OwedBy(repayment.ReceiptNumber));

                    await publisher.PublishAsync(journal, cancellationToken).ConfigureAwait(false);
                    break;
                }

            default:
                return AppResponses.Failure<bool>("Loans cannot reissue this ledger event type.");
        }

        // The outbox publishes the event with this commit.
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(true);
    }
}
