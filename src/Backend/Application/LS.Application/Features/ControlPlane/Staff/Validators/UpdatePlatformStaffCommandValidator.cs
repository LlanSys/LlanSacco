using FluentValidation;
using LS.Application.Features.ControlPlane.Staff.Commands;
using LS.SharedKernel.Features.ControlPlane;

namespace LS.Application.Features.ControlPlane.Staff.Validators;

internal sealed class UpdatePlatformStaffCommandValidator : AbstractValidator<UpdatePlatformStaffCommand>
{
    public UpdatePlatformStaffCommandValidator()
    {
        RuleFor(command => command.UserId).NotEmpty().MaximumLength(450);
        RuleFor(command => command.Request).NotNull();
        RuleFor(command => command.Request.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
        RuleFor(command => command.Request.Permissions).NotNull();
        RuleForEach(command => command.Request.Permissions)
            .Must(PlatformPermissions.IsDefined).WithMessage("'{PropertyValue}' is not a platform permission.");
    }
}
