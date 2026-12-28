using FluentValidation;
using LS.Application.Features.Loans.Reversals.Commands;

namespace LS.Application.Features.Loans.Reversals.Validators;

internal sealed class ReverseCheckoffRepaymentCommandValidator : AbstractValidator<ReverseCheckoffRepaymentCommand>
{
    public ReverseCheckoffRepaymentCommandValidator()
    {
        RuleFor(x => x.ReceiptNumber).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(350);
        RuleFor(x => x.RequestedBy).NotEmpty().MaximumLength(200);
    }
}
