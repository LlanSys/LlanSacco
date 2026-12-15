using FluentValidation;
using LS.Application.Features.Shared.Branches.Commands;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class SetBranchActiveCommandValidator : AbstractValidator<SetBranchActiveCommand>
{
    public SetBranchActiveCommandValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty().WithMessage("Branch is required.");
    }
}
