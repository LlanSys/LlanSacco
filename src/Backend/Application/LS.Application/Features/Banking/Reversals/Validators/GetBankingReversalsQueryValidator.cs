using FluentValidation;
using LS.Application.Features.Banking.Reversals.Queries;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class GetBankingReversalsQueryValidator : AbstractValidator<GetBankingReversalsQuery>
{
    public GetBankingReversalsQueryValidator()
    {
        // Bounded so that skipping to a page never overflows.
        RuleFor(query => query.Request.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(query => query.Request.PageSize).InclusiveBetween(1, BankingReversalsRequest.MaxPageSize);
    }
}
