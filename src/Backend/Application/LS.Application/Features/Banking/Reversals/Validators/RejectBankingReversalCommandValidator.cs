using FluentValidation;
using LS.Application.Features.Banking.Reversals.Commands;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class RejectBankingReversalCommandValidator : AbstractValidator<RejectBankingReversalCommand>
{
    public RejectBankingReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
