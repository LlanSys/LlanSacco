using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Employers;

namespace LS.Application.Features.CheckOff.Validators.Employers;

internal sealed class LinkMemberToEmployerCommandValidator : AbstractValidator<LinkMemberToEmployerCommand>
{
    public LinkMemberToEmployerCommandValidator()
    {
        RuleFor(x => x.EmployerId).NotEmpty();
        RuleFor(x => x.Request.MemberId).NotEmpty().WithMessage("Choose a member.");
        RuleFor(x => x.Request.PayrollNumber).NotEmpty().MaximumLength(100);
    }
}
