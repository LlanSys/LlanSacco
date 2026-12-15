using FluentValidation;
using LS.Application.Features.Shared.Branches.Commands;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class MakeHeadOfficeCommandValidator : AbstractValidator<MakeHeadOfficeCommand>
{
    public MakeHeadOfficeCommandValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty().WithMessage("Branch is required.");
    }
}
