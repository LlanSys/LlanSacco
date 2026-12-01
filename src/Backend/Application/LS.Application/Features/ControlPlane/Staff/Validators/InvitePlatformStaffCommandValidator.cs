using FluentValidation;
using LS.Application.Features.ControlPlane.Staff.Commands;
using LS.SharedKernel.Features.ControlPlane;

namespace LS.Application.Features.ControlPlane.Staff.Validators;

internal sealed class InvitePlatformStaffCommandValidator : AbstractValidator<InvitePlatformStaffCommand>
{
    public InvitePlatformStaffCommandValidator()
    {
        RuleFor(command => command.Request).NotNull();
        RuleFor(command => command.Request.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(command => command.Request.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(command => command.Request.LastName).NotEmpty().MaximumLength(100);
        RuleFor(command => command.Request.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
        RuleFor(command => command.Request.Permissions).NotEmpty();
        RuleForEach(command => command.Request.Permissions)
            .Must(PlatformPermissions.IsDefined).WithMessage("'{PropertyValue}' is not a platform permission.");
    }
}
