using FluentValidation;
using LS.Application.Features.IAM.Menus.Commands;

namespace LS.Application.Features.IAM.Menus.Validators;

public sealed class ResetMenuCommandValidator : AbstractValidator<ResetMenuCommand>
{
    public ResetMenuCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Menu ID is required.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Current user is required.");
    }
}
