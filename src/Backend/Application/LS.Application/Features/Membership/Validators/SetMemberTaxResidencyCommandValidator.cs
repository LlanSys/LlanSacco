using FluentValidation;
using LS.Application.Features.Membership.Commands;

namespace LS.Application.Features.Membership.Validators;

internal sealed class SetMemberTaxResidencyCommandValidator : AbstractValidator<SetMemberTaxResidencyCommand>
{
    public SetMemberTaxResidencyCommandValidator()
    {
        RuleFor(x => x.MemberId).NotEmpty();
        RuleFor(x => x.Request).NotNull();
    }
}
