using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class ApproveCheckoffReversalCommandValidator : AbstractValidator<ApproveCheckoffReversalCommand>
{
    public ApproveCheckoffReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
    }
}
