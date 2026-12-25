using FluentValidation;
using LS.Application.Features.Banking.Shares.Commands;

namespace LS.Application.Features.Banking.Shares.Validators;

internal sealed class UseShareProductForCheckoffCommandValidator : AbstractValidator<UseShareProductForCheckoffCommand>
{
    public UseShareProductForCheckoffCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
    }
}
