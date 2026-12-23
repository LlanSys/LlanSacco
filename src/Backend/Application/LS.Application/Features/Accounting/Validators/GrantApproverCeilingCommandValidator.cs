using FluentValidation;
using LS.Application.Features.Accounting.Commands;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class GrantApproverCeilingCommandValidator : AbstractValidator<GrantApproverCeilingCommand>
{
    public GrantApproverCeilingCommandValidator()
    {
        RuleFor(x => x.Request.UserId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.MaxAmount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(500);
    }
}
