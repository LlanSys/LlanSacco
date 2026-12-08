using FluentValidation;
using LS.Application.Features.Banking.FOSA.Commands;

namespace LS.Application.Features.Banking.FOSA.Validators;

internal sealed class CreateVaultCommandValidator : AbstractValidator<CreateVaultCommand>
{
    public CreateVaultCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(100);
    }
}
