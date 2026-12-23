using FluentValidation;
using LS.Application.Features.Banking.Reversals.Commands;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class WithdrawBankingReversalCommandValidator : AbstractValidator<WithdrawBankingReversalCommand>
{
    public WithdrawBankingReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
