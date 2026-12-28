using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class RequestEmployerPaymentReversalCommandValidator : AbstractValidator<RequestEmployerPaymentReversalCommand>
{
    public RequestEmployerPaymentReversalCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(350);
    }
}
