using FluentValidation;
using LS.Application.Features.ControlPlane.Tenants.Commands;

namespace LS.Application.Features.ControlPlane.Tenants.Validators;

internal sealed class AddTenantModuleCommandValidator : AbstractValidator<AddTenantModuleCommand>
{
    public AddTenantModuleCommandValidator()
    {
        RuleFor(request => request.TenantId).NotEmpty();
        RuleFor(request => request.Request).NotNull();
        RuleFor(request => request.Request.ModuleKey)
            .NotEmpty()
            .MaximumLength(128)
            .Matches(@"^\s*[A-Za-z0-9._-]+\s*$").WithMessage("Module key may contain only letters, numbers, dots, hyphens and underscores.")
            .When(request => request.Request is not null);
    }
}
