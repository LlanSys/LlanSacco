using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Loans.LoanApplications.Commands;

/// <summary>
/// Carries a loan over from the legacy book at cutover: it is created Active with its outstanding principal and a
/// schedule regenerated for the remaining term (decision D4). It publishes no disbursement event; the opening journal
/// carries the general-ledger effect. Idempotent by the legacy <paramref name="LoanNumber"/>.
/// </summary>
public sealed record ImportOpeningLoanCommand(
    string LoanNumber,
    Guid MemberId,
    Guid LoanProductId,
    decimal OriginalPrincipal,
    decimal OutstandingPrincipal,
    decimal InterestRate,
    int OriginalTermMonths,
    int RemainingTermMonths,
    DateTimeOffset DisbursementDate,
    DateTimeOffset NextDueDate,
    decimal OpeningInterestArrears,
    DateTimeOffset Cutoff) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class ImportOpeningLoanCommandHandler(
    ILoansUnitOfWork unitOfWork,
    IEnumerable<IAmortizationStrategy> strategies,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<ImportOpeningLoanCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(ImportOpeningLoanCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var existing = await unitOfWork.LoanApplicationRepository.FirstOrDefaultAsync(
            l => l.TenantId == tenantId && l.ApplicationNumber == request.LoanNumber, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            // A rerun of the same row is a no-op; anything else under that number is a conflict, never an overwrite.
            // Outstanding principal is not compared: repayments after cutover legitimately reduce it.
            return existing.OpeningBalanceCutoff == request.Cutoff && existing.MemberId == request.MemberId
                && existing.LoanProductId == request.LoanProductId && existing.PrincipalAmount == request.OriginalPrincipal
                ? AppResponses.Success(existing.Id)
                : AppResponses.Conflict<Guid>("This loan number already exists with different details.");
        }

        var product = await unitOfWork.LoanProductRepository.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.Id == request.LoanProductId, cancellationToken).ConfigureAwait(false);
        if (product is null)
        {
            return AppResponses.NotFound<Guid>("Loan product not found.");
        }

        var strategy = strategies.SingleOrDefault(s => s.SupportedMethod == product.InterestMethod);
        if (strategy is null)
        {
            return AppResponses.Failure<Guid>("The loan product's interest method has no schedule strategy.");
        }

        var actor = actorProvider.ActorId;
        var loan = LoanApplication.Create(
            tenantId, request.LoanNumber, request.MemberId, request.LoanProductId,
            request.OriginalPrincipal, request.OriginalTermMonths, request.InterestRate, product.InterestMethod, actor);
        loan.Status = LoanStatus.Active;
        loan.ApplicationDate = request.DisbursementDate;
        loan.DisbursementDate = request.DisbursementDate;
        loan.OutstandingPrincipal = request.OutstandingPrincipal;
        loan.OutstandingInterest = request.OpeningInterestArrears;
        loan.OpeningBalanceCutoff = request.Cutoff;

        // Regenerate the remaining schedule from the outstanding principal: a basis loan that "starts" one period before
        // the next due date yields instalments on the legacy due dates. The schedule rows belong to the real loan.
        var basis = LoanApplication.Create(
            tenantId, request.LoanNumber, request.MemberId, request.LoanProductId,
            request.OutstandingPrincipal, request.RemainingTermMonths, request.InterestRate, product.InterestMethod, actor);
        basis.Id = loan.Id;
        basis.DisbursementDate = request.NextDueDate.AddMonths(-1);

        await unitOfWork.LoanApplicationRepository.CreateAsync(loan, cancellationToken).ConfigureAwait(false);
        foreach (var installment in strategy.GenerateSchedule(basis))
        {
            await unitOfWork.LoanRepaymentScheduleRepository.CreateAsync(installment, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(loan.Id);
    }
}
