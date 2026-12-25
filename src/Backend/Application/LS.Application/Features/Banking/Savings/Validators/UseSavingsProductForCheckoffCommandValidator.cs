using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class UseSavingsProductForCheckoffCommandValidator : AbstractValidator<UseSavingsProductForCheckoffCommand>
{
    public UseSavingsProductForCheckoffCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
    }
}
