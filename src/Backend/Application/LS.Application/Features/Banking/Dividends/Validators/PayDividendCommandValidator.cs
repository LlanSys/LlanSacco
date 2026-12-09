using FluentValidation;
using LS.Application.Features.Banking.Dividends.Commands;

namespace LS.Application.Features.Banking.Dividends.Validators;

internal sealed class PayDividendCommandValidator : AbstractValidator<PayDividendCommand>
{
    public PayDividendCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty();
    }
}
