using FluentValidation;
using LS.Application.Features.CheckOff.Queries.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class GetCheckoffReversalLinesQueryValidator : AbstractValidator<GetCheckoffReversalLinesQuery>
{
    public GetCheckoffReversalLinesQueryValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
    }
}
