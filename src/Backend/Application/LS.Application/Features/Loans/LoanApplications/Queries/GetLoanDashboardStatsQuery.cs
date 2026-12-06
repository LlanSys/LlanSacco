using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Utilities;
using LS.Domain.Features.Loans.Contracts.Repositories;
using LS.Domain.Features.Loans.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Loans.Dtos;
using MediatR;

namespace LS.Application.Features.Loans.LoanApplications.Queries;

public record GetLoanDashboardStatsQuery() : IRequest<AppResponse<LoanDashboardStatsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Loan totals reflect committed applications, disbursements and repayments.";
}

internal class GetLoanDashboardStatsQueryHandler(ILoanApplicationRepository loanRepository, TimeProvider clock)
    : IRequestHandler<GetLoanDashboardStatsQuery, AppResponse<LoanDashboardStatsResponse>>
{
    public async Task<AppResponse<LoanDashboardStatsResponse>> Handle(GetLoanDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        var statuses = await loanRepository.ListAsync(
            q => q.GroupBy(l => l.Status).Select(g => new { Status = g.Key, Count = g.Count() }),
            cancellationToken)
            .ConfigureAwait(false);

        int Count(params LoanStatus[] wanted) => statuses.Where(s => wanted.Contains(s.Status)).Sum(s => s.Count);

        // Loans carried over at cutover have no disbursement date, because this system never paid them out.
        var totalDisbursed = await loanRepository.ListAsync(
            q => q.Where(l => l.DisbursementDate != null).GroupBy(l => 1).Select(g => g.Sum(l => l.PrincipalAmount)),
            cancellationToken)
            .ConfigureAwait(false);

        var months = new DashboardMonths(clock.GetUtcNow(), 6);
        var start = months.Start;
        var disbursed = await loanRepository.ListAsync(
            q => q.Where(l => l.DisbursementDate >= start).Select(l => new { l.DisbursementDate, l.PrincipalAmount }),
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(new LoanDashboardStatsResponse(
            // A paid-out loan stays Disbursed, so it is active too.
            TotalActiveLoans: Count(LoanStatus.Disbursed, LoanStatus.Active, LoanStatus.Arrears),
            PendingApplications: Count(LoanStatus.Submitted, LoanStatus.UnderReview),
            LoansInArrears: Count(LoanStatus.Arrears),
            TotalDisbursedAmount: totalDisbursed.Sum(),
            DisbursedByMonth: months.Total(disbursed.Select(l => (l.DisbursementDate!.Value, l.PrincipalAmount))),
            LoansByStatus: [.. statuses.OrderBy(s => s.Status).Select(s => new DashboardPointResponse(s.Status.ToString(), s.Count))]));
    }
}
