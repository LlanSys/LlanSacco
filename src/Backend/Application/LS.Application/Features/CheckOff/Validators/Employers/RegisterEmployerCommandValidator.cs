using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Employers;

namespace LS.Application.Features.CheckOff.Validators.Employers;

internal sealed class RegisterEmployerCommandValidator : AbstractValidator<RegisterEmployerCommand>
{
    public RegisterEmployerCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.ContactPerson).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Request.Email).NotEmpty().EmailAddress().MaximumLength(150);
        RuleFor(x => x.Request.PhoneNumber).NotEmpty().MaximumLength(50);
    }
}
