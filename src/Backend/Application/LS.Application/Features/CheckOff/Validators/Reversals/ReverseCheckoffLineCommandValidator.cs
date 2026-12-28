using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class ReverseCheckoffLineCommandValidator : AbstractValidator<ReverseCheckoffLineCommand>
{
    public ReverseCheckoffLineCommandValidator()
    {
        RuleFor(x => x.LineId).NotEmpty();
    }
}
