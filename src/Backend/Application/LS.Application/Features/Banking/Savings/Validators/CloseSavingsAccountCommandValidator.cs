using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class CloseSavingsAccountCommandValidator : AbstractValidator<CloseSavingsAccountCommand>
{
    public CloseSavingsAccountCommandValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(400);
    }
}
