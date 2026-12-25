using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Employers;

namespace LS.Application.Features.CheckOff.Validators.Employers;

internal sealed class RecordEmployerPaymentCommandValidator : AbstractValidator<RecordEmployerPaymentCommand>
{
    public RecordEmployerPaymentCommandValidator()
    {
        RuleFor(x => x.EmployerId).NotEmpty();
        RuleFor(x => x.Request.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Request.PaidOn).NotEmpty();
        RuleFor(x => x.Request.Reference).NotEmpty().MaximumLength(100);
    }
}
