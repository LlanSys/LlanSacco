using FluentValidation;
using LS.Application.Features.Banking.Dividends.Commands;

namespace LS.Application.Features.Banking.Dividends.Validators;

internal sealed class PrepareDividendCommandValidator : AbstractValidator<PrepareDividendCommand>
{
    public PrepareDividendCommandValidator()
    {
        RuleFor(x => x.Request.SavingsProductId).NotEmpty();
        RuleFor(x => x.Request.Year).InclusiveBetween(2000, 2100);
        RuleFor(x => x.Request.Rate).GreaterThan(0).LessThanOrEqualTo(100).PrecisionScale(7, 4, ignoreTrailingZeros: true);
    }
}
