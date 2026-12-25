using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Employers;

namespace LS.Application.Features.CheckOff.Validators.Employers;

internal sealed class SetCheckoffInstructionCommandValidator : AbstractValidator<SetCheckoffInstructionCommand>
{
    public SetCheckoffInstructionCommandValidator()
    {
        RuleFor(x => x.EmploymentId).NotEmpty();
        RuleFor(x => x.Request.Savings).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Request.Shares).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Request.LoanAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Request.LoanNumber)
            .NotEmpty()
            .MaximumLength(50)
            .When(x => x.Request.LoanAmount > 0)
            .WithMessage("Enter the loan number.");
    }
}
