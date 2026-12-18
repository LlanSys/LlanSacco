using FluentValidation;
using LS.Application.Features.IAM.Permissions.Commands;

namespace LS.Application.Features.IAM.Permissions.Validators;

internal sealed class ApplyRoleTemplateCommandValidator : AbstractValidator<ApplyRoleTemplateCommand>
{
    public ApplyRoleTemplateCommandValidator()
    {
        RuleFor(command => command.Request).NotNull();

        When(command => command.Request is not null, () =>
        {
            RuleFor(command => command.Request.TemplateKey).NotEmpty().MaximumLength(160);
            RuleFor(command => command.Request.RoleName).NotEmpty().MaximumLength(120);
            RuleFor(command => command.Request.ExpectedVersion).GreaterThan(0);
        });
    }
}
