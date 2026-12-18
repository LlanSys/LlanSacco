using FluentValidation;
using LS.Application.Features.ControlPlane.Modules.Commands;

namespace LS.Application.Features.ControlPlane.Modules.Validators;

internal sealed class CreateRoleTemplateCommandValidator : AbstractValidator<CreateRoleTemplateCommand>
{
    public CreateRoleTemplateCommandValidator()
    {
        RuleFor(command => command.ModuleKey).NotEmpty().MaximumLength(80);
        RuleFor(command => command.Request).NotNull();

        When(command => command.Request is not null, () =>
        {
            RuleFor(command => command.Request.Title).NotEmpty().MaximumLength(120);
            RuleFor(command => command.Request.Description).NotNull().MaximumLength(300);
            RuleFor(command => command.Request.PermissionKeys).Must(keys => keys is null || keys.Count <= 200).WithMessage("Choose at most 200 permissions.");
            RuleFor(command => command.Request.OptionalPermissionKeys).Must(keys => keys is null || keys.Count <= 200).WithMessage("Choose at most 200 permissions.");
        });
    }
}
