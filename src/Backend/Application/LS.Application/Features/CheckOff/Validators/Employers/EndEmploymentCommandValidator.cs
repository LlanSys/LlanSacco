using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Employers;

namespace LS.Application.Features.CheckOff.Validators.Employers;

internal sealed class EndEmploymentCommandValidator : AbstractValidator<EndEmploymentCommand>
{
    public EndEmploymentCommandValidator()
    {
        RuleFor(x => x.EmploymentId).NotEmpty();
    }
}
