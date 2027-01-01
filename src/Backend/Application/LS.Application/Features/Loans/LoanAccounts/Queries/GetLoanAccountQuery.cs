using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Loans;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Loans.Dtos;
using LS.SharedKernel.Features.Loans.Reversals;
using MediatR;

namespace LS.Application.Features.Loans.LoanAccounts.Queries;

/// <summary>One loan's balance, instalments and payments. What fell due since last night is included.</summary>
public sealed record GetLoanAccountQuery(Guid LoanId) : IRequest<AppResponse<LoanAccountResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Staff take payments against these amounts.";
}

internal sealed class GetLoanAccountQueryHandler(ILoansUnitOfWork unitOfWork, IMemberDirectory members, TimeProvider clock)
    : IRequestHandler<GetLoanAccountQuery, AppResponse<LoanAccountResponse>>
{
    public async Task<AppResponse<LoanAccountResponse>> Handle(GetLoanAccountQuery request, CancellationToken cancellationToken)
    {
        var loan = await unitOfWork.LoanApplicationRepository.FirstOrDefaultAsync(l => l.Id == request.LoanId, cancellationToken).ConfigureAwait(false);

        if (loan is null)
        {
            return AppResponses.NotFound<LoanAccountResponse>("Loan not found.");
        }

        if (LoanStatuses.NotPaidOut.Contains(loan.Status))
        {
            return AppResponses.Failure<LoanAccountResponse>(AppError.BusinessRule("This loan is not paid out, so it has no account yet."));
        }

        var today = KenyaTime.DateOf(clock.GetUtcNow());
        var account = await LoanAccountReader.ReadAsync(unitOfWork, loan, cancellationToken).ConfigureAwait(false);
        var isOpen = LoanStatuses.CanBeRepaid(loan.Status);

        if (isOpen)
        {
            account.ChargeThrough(today);
        }

        var product = await unitOfWork.LoanProductRepository
            .FirstOrDefaultAsync(p => p.Id == loan.LoanProductId, cancellationToken)
            .ConfigureAwait(false);

        var names = await members.GetDisplayNamesAsync([loan.MemberId], cancellationToken).ConfigureAwait(false);

        return AppResponses.Success(new LoanAccountResponse(
            loan.Id,
            loan.ApplicationNumber,
            names.GetValueOrDefault(loan.MemberId, "Member unavailable"),
            product?.ProductName ?? "Product unavailable",
            loan.Status.ToString(),
            loan.PrincipalAmount,
            loan.InterestRate,
            loan.InterestMethod.ToString(),
            loan.TermInMonths,
            loan.DisbursementDate,
            account.Principal,
            account.Interest,
            account.InterestBroughtForward,
            loan.PendingRecoveryPrincipal,
            isOpen ? account.DueBy(today) : 0,
            isOpen ? account.SettlementAmount(today) : 0,
            isOpen && loan.PendingReversalId is null,
            [
                .. account.Instalments.Where(instalment => instalment.ChargedOn is not null).Select(instalment => ToResponse(instalment, today)),
                .. (isOpen ? account.Plan() : []).Select(planned => new LoanInstalmentResponse(
                    planned.Number, KenyaTime.DateOf(planned.DueDate), planned.Interest, planned.Principal, 0, "Upcoming"))
            ],
            await ListPaymentsAsync(loan.Id, cancellationToken).ConfigureAwait(false)));
    }

    private static LoanInstalmentResponse ToResponse(LoanRepaymentSchedule instalment, DateOnly today)
    {
        var dueOn = KenyaTime.DateOf(instalment.DueDate);
        return new LoanInstalmentResponse(
            instalment.InstallmentNumber,
            dueOn,
            instalment.InterestCharged,
            instalment.PrincipalDue,
            instalment.InterestPaid + instalment.PrincipalPaid,
            instalment.Unpaid <= 0 ? "Paid" : dueOn < today ? "Overdue" : "Due");
    }

    private async Task<IReadOnlyList<LoanPaymentResponse>> ListPaymentsAsync(Guid loanId, CancellationToken cancellationToken)
    {
        var repayments = await unitOfWork.LoanRepaymentRepository
            .ListAsync(q => q.Where(r => r.LoanApplicationId == loanId).OrderByDescending(r => r.PaymentDate), cancellationToken)
            .ConfigureAwait(false);

        // A recovery is recorded as a repayment with the recovery's identity.
        var recoveries = (await unitOfWork.GuarantorRecoveryRepository
            .ListAsync(q => q.Where(r => r.LoanId == loanId).Select(r => r.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToHashSet();

        return
        [
            .. repayments.Select(repayment => new LoanPaymentResponse(
                repayment.Id,
                LoanTransactionTitles.Of((recoveries.Contains(repayment.Id) ? LoanTransactionKind.GuarantorRecovery : LoanTransactionKind.Repayment).ToString()),
                repayment.ReceiptNumber,
                repayment.PaymentDate,
                repayment.InterestComponent,
                repayment.PrincipalComponent,
                repayment.TotalAmount,
                repayment.ReversedAt is not null))
        ];
    }
}
