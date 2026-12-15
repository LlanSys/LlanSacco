using FluentValidation;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.SharedKernel.Features.Shared.Branches.Dtos;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class SaveBranchRequestValidator : AbstractValidator<SaveBranchRequest>
{
    public SaveBranchRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .WithMessage("Code is required.")
            .MaximumLength(Branch.CodeMaxLength)
            .WithMessage($"Code must not exceed {Branch.CodeMaxLength} characters.")
            .Matches("^[A-Za-z0-9-]+$")
            .WithMessage("Code may contain only letters, digits and hyphens.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required.")
            .MaximumLength(Branch.NameMaxLength)
            .WithMessage($"Name must not exceed {Branch.NameMaxLength} characters.");
    }
}
