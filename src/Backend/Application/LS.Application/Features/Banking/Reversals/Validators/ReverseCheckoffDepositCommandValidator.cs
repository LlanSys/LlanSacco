using FluentValidation;
using LS.Application.Features.Banking.Reversals.Commands;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class ReverseCheckoffDepositCommandValidator : AbstractValidator<ReverseCheckoffDepositCommand>
{
    public ReverseCheckoffDepositCommandValidator()
    {
        RuleFor(x => x.Reference).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(350);
    }
}
