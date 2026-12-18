using FluentValidation;
using LS.Application.Features.ControlPlane.Modules.Commands;

namespace LS.Application.Features.ControlPlane.Modules.Validators;

internal sealed class SaveModuleFlagCommandValidator : AbstractValidator<SaveModuleFlagCommand>
{
    public SaveModuleFlagCommandValidator()
    {
        RuleFor(command => command.ModuleKey).NotEmpty().MaximumLength(80);
        RuleFor(command => command.Request).NotNull();

        When(command => command.Request is not null, () =>
        {
            RuleFor(command => command.Request.Key).NotEmpty().MaximumLength(120).Matches("^[A-Za-z0-9._-]+$").WithMessage("A flag key may contain only letters, numbers, dots, hyphens and underscores.");
            RuleFor(command => command.Request.Name).NotEmpty().MaximumLength(120);
        });
    }
}
