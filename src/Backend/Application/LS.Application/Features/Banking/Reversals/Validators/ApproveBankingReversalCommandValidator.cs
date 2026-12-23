using FluentValidation;
using LS.Application.Features.Banking.Reversals.Commands;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class ApproveBankingReversalCommandValidator : AbstractValidator<ApproveBankingReversalCommand>
{
    public ApproveBankingReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
    }
}
