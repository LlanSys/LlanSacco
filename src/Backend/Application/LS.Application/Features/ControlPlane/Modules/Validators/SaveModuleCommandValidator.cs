using FluentValidation;
using LS.Application.Features.ControlPlane.Modules.Commands;

namespace LS.Application.Features.ControlPlane.Modules.Validators;

internal sealed class SaveModuleCommandValidator : AbstractValidator<SaveModuleCommand>
{
    public SaveModuleCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Request).NotNull();

        When(command => command.Request is not null, () =>
        {
            RuleFor(command => command.Request.Name).NotEmpty().MaximumLength(120);
            RuleFor(command => command.Request.Description).NotNull().MaximumLength(500);
        });
    }
}
