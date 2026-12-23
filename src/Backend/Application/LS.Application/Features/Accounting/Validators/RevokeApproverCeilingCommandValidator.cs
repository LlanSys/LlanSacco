using FluentValidation;
using LS.Application.Features.Accounting.Commands;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class RevokeApproverCeilingCommandValidator : AbstractValidator<RevokeApproverCeilingCommand>
{
    public RevokeApproverCeilingCommandValidator()
    {
        RuleFor(x => x.CeilingId).NotEmpty();
    }
}
