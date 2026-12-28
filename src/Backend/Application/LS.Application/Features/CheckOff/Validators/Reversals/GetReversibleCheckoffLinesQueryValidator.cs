using FluentValidation;
using LS.Application.Features.CheckOff.Queries.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class GetReversibleCheckoffLinesQueryValidator : AbstractValidator<GetReversibleCheckoffLinesQuery>
{
    public GetReversibleCheckoffLinesQueryValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
    }
}
