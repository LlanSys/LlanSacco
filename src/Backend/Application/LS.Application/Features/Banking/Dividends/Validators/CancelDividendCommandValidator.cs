using FluentValidation;
using LS.Application.Features.Banking.Dividends.Commands;

namespace LS.Application.Features.Banking.Dividends.Validators;

internal sealed class CancelDividendCommandValidator : AbstractValidator<CancelDividendCommand>
{
    public CancelDividendCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty();
    }
}
