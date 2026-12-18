using FluentValidation;
using LS.Application.Features.ControlPlane.Modules.Commands;

namespace LS.Application.Features.ControlPlane.Modules.Validators;

internal sealed class ChangeModuleLifecycleCommandValidator : AbstractValidator<ChangeModuleLifecycleCommand>
{
    public ChangeModuleLifecycleCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Action).IsInEnum();
    }
}
