using FluentValidation;
using LS.Application.Features.CheckOff.Queries.Reversals;
using LS.SharedKernel.Features.CheckOff.Dtos;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class GetCheckoffReversalsQueryValidator : AbstractValidator<GetCheckoffReversalsQuery>
{
    public GetCheckoffReversalsQueryValidator()
    {
        // Bounded so that skipping to a page never overflows.
        RuleFor(query => query.Request.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(query => query.Request.PageSize).InclusiveBetween(1, CheckoffReversalsRequest.MaxPageSize);
    }
}
