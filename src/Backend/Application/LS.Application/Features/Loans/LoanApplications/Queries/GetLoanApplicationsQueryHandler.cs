using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Loans.Dtos;
using LS.Domain.Features.Loans.Contracts;
using MediatR;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LS.Application.Features.Loans.LoanApplications.Queries;

internal sealed class GetLoanApplicationsQueryHandler(ILoansUnitOfWork unitOfWork, IMemberDirectory members)
    : IRequestHandler<GetLoanApplicationsQuery, AppResponse<List<LoanApplicationResponse>>>
{
    public async Task<AppResponse<List<LoanApplicationResponse>>> Handle(GetLoanApplicationsQuery request, CancellationToken cancellationToken)
    {
        var applications = await unitOfWork.LoanApplicationRepository.ListAsync(
            q =>
            {
                var query = q.AsQueryable();

                if (request.MemberId.HasValue)
                {
                    query = query.Where(l => l.MemberId == request.MemberId.Value);
                }

                return query.OrderByDescending(l => l.ApplicationDate)
                    .Select(a => new LoanApplicationResponse
                    {
                        Id = a.Id,
                        ApplicationNumber = a.ApplicationNumber,
                        MemberId = a.MemberId,
                        LoanProductId = a.LoanProductId,
                        PrincipalAmount = a.PrincipalAmount,
                        TermInMonths = a.TermInMonths,
                        InterestRate = a.InterestRate,
                        Status = a.Status.ToString(),
                        ApplicationDate = a.ApplicationDate,
                        OutstandingPrincipal = a.OutstandingPrincipal,
                        OutstandingInterest = a.OutstandingInterest,
                        PendingRecoveryPrincipal = a.PendingRecoveryPrincipal,
                        Guarantors = a.Guarantors.Select(g => new LoanGuarantorResponse
                        {
                            Id = g.Id,
                            GuarantorMemberId = g.GuarantorMemberId,
                            GuaranteedAmount = g.GuaranteedAmount,
                            AcceptedAmount = g.AcceptedAmount,
                            LockedAmount = g.LockedAmount,
                            SavingsAccountId = g.SavingsAccountId,
                            Status = g.Status.ToString(),
                            ReservationFailure = g.ReservationFailure
                        })
                            .ToList()
                    });
            },
            cancellationToken);

        var memberIds = applications.Select(a => a.MemberId).Distinct().ToArray();
        var memberNames = await members.GetDisplayNamesAsync(memberIds, cancellationToken);
        var productIds = applications.Select(a => a.LoanProductId).Distinct().ToArray();
        var products = await unitOfWork.LoanProductRepository.ListAsync(
            q => q.Where(p => productIds.Contains(p.Id)).Select(p => new { p.Id, p.ProductName }),
            cancellationToken);

        var productNames = products.ToDictionary(p => p.Id, p => p.ProductName);

        return AppResponses.Success(applications
            .Select(
                a => a with
                {
                    MemberName = memberNames.GetValueOrDefault(a.MemberId, "Member unavailable"),
                    ProductName = productNames.GetValueOrDefault(a.LoanProductId, "Product unavailable")
                })
            .ToList());
    }
}


