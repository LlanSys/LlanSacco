using FluentValidation;
using LS.Application.Features.Shared.Branches.Commands;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class CreateBranchCommandValidator : AbstractValidator<CreateBranchCommand>
{
    public CreateBranchCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().SetValidator(new SaveBranchRequestValidator());
    }
}
