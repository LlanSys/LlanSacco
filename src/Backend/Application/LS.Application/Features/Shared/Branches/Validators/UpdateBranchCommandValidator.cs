using FluentValidation;
using LS.Application.Features.Shared.Branches.Commands;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class UpdateBranchCommandValidator : AbstractValidator<UpdateBranchCommand>
{
    public UpdateBranchCommandValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty().WithMessage("Branch is required.");
        RuleFor(x => x.Request).NotNull().SetValidator(new SaveBranchRequestValidator());
    }
}
