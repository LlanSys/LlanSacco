using FluentValidation;
using LS.Application.Features.Loans.Reversals.Commands;

namespace LS.Application.Features.Loans.Reversals.Validators;

internal sealed class ApproveLoanReversalCommandValidator : AbstractValidator<ApproveLoanReversalCommand>
{
    public ApproveLoanReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
    }
}
