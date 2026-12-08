using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class PrepareSavingsInterestCommandValidator : AbstractValidator<PrepareSavingsInterestCommand>
{
    public PrepareSavingsInterestCommandValidator()
    {
        RuleFor(x => x.Request.SavingsProductId).NotEmpty();
        RuleFor(x => x.Request.Year).InclusiveBetween(2000, 2100);
        RuleFor(x => x.Request.Rate).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(x => x.Request.WithholdingTaxRate).InclusiveBetween(0, 100).When(x => x.Request.WithholdingTaxRate is not null);
    }
}
