using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Dtos;
using LS.SharedKernel.Features.Loans.Dtos;
using MediatR;

namespace LS.Application.Features.Loans.Guarantors.Queries;

internal sealed class GetGuarantorReviewAccountsQueryHandler(ILoansUnitOfWork unitOfWork, IMemberFundsQueries funds)
    : IRequestHandler<GetGuarantorReviewAccountsQuery, AppResponse<List<GuarantorSavingsAccountResponse>>>
{
    public async Task<AppResponse<List<GuarantorSavingsAccountResponse>>> Handle(GetGuarantorReviewAccountsQuery request, CancellationToken ct)
    {
        var pledge = await unitOfWork.LoanGuarantorRepository.FirstOrDefaultAsync(x => x.Id == request.PledgeId && x.LoanApplicationId == request.LoanId, ct).ConfigureAwait(false);

        if (pledge is null)
        {
            return AppResponses.NotFound<List<GuarantorSavingsAccountResponse>>("Loan pledge not found.");
        }

        var accounts = await funds.ListGuarantorReviewAccountsAsync(pledge.GuarantorMemberId, ct).ConfigureAwait(false);

        return AppResponses.Success(accounts);
    }
}
