using FluentValidation;
using LS.Application.Features.Banking.FOSA.Commands;

namespace LS.Application.Features.Banking.FOSA.Validators;

internal sealed class MoveCashCommandValidator : AbstractValidator<MoveCashCommand>
{
    public MoveCashCommandValidator()
    {
        RuleFor(x => x.Request.RequestId).NotEmpty();
        RuleFor(x => x.Request.VaultId).NotEmpty();
        RuleFor(x => x.Request.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Request.Reference).NotEmpty().MaximumLength(200);
    }
}
