using FluentValidation;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.SharedKernel.Features.ControlPlane.Tenants;

namespace LS.Application.Features.ControlPlane.Tenants.Validators;

internal sealed class SetTenantFrontendAddressCommandValidator : AbstractValidator<SetTenantFrontendAddressCommand>
{
    public SetTenantFrontendAddressCommandValidator()
    {
        RuleFor(request => request.TenantId).NotEmpty();
        RuleFor(request => request.Origin)
            .Must(origin => FrontendOrigin.TryNormalize(origin, out _))
            .When(request => !string.IsNullOrWhiteSpace(request.Origin))
            .WithMessage("Enter an https origin with no path, for example https://sacco.example.com (http is allowed only for localhost).");
    }
}
