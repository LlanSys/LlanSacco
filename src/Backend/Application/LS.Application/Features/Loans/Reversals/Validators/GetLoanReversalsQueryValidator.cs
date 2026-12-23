using FluentValidation;
using LS.Application.Features.Loans.Reversals.Queries;
using LS.SharedKernel.Features.Loans.Reversals.Dtos;

namespace LS.Application.Features.Loans.Reversals.Validators;

internal sealed class GetLoanReversalsQueryValidator : AbstractValidator<GetLoanReversalsQuery>
{
    public GetLoanReversalsQueryValidator()
    {
        // Bounded so that skipping to a page never overflows.
        RuleFor(query => query.Request.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(query => query.Request.PageSize).InclusiveBetween(1, LoanReversalsRequest.MaxPageSize);
    }
}
