using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class CancelSavingsInterestCommandValidator : AbstractValidator<CancelSavingsInterestCommand>
{
    public CancelSavingsInterestCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty();
    }
}
