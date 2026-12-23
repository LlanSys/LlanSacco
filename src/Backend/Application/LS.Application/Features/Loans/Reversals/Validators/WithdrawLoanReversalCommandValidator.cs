using FluentValidation;
using LS.Application.Features.Loans.Reversals.Commands;

namespace LS.Application.Features.Loans.Reversals.Validators;

internal sealed class WithdrawLoanReversalCommandValidator : AbstractValidator<WithdrawLoanReversalCommand>
{
    public WithdrawLoanReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
