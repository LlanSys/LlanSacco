using FluentValidation;
using LS.Application.Features.Shared.Branches.Commands;
using LS.Domain.Features.Shared.Branches.Entities;

namespace LS.Application.Features.Shared.Branches.Validators;

internal sealed class AssignStaffBranchCommandValidator : AbstractValidator<AssignStaffBranchCommand>
{
    public AssignStaffBranchCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().MaximumLength(StaffBranchAssignment.UserIdMaxLength);
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.BranchId).NotEmpty().WithMessage("Branch is required.").When(x => x.Request is not null);
    }
}
