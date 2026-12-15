using FluentValidation;
using LS.Application.Features.Shared.Branches.Commands;
using LS.Domain.Features.Shared.Branches.Entities;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class SetPrimaryStaffBranchCommandValidator : AbstractValidator<SetPrimaryStaffBranchCommand>
{
    public SetPrimaryStaffBranchCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().MaximumLength(StaffBranchAssignment.UserIdMaxLength);
        RuleFor(x => x.BranchId).NotEmpty().WithMessage("Branch is required.");
    }
}
