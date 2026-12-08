using FluentValidation;
using LS.Application.Features.Banking.FOSA.Commands;

namespace LS.Application.Features.Banking.FOSA.Validators;

internal sealed class CreateTillCommandValidator : AbstractValidator<CreateTillCommand>
{
    public CreateTillCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Request.MaxLimit).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
    }
}
