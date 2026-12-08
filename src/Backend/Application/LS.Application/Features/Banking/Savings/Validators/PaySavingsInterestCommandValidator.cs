using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class PaySavingsInterestCommandValidator : AbstractValidator<PaySavingsInterestCommand>
{
    public PaySavingsInterestCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty();
    }
}
