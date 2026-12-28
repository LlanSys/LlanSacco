using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class WithdrawCheckoffReversalCommandValidator : AbstractValidator<WithdrawCheckoffReversalCommand>
{
    public WithdrawCheckoffReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
