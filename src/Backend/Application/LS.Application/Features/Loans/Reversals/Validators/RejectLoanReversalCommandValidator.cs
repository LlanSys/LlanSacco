using FluentValidation;
using LS.Application.Features.Loans.Reversals.Commands;

namespace LS.Application.Features.Loans.Reversals.Validators;

internal sealed class RejectLoanReversalCommandValidator : AbstractValidator<RejectLoanReversalCommand>
{
    public RejectLoanReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
