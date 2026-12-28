using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Reversals;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class RetryCheckoffReversalCommandValidator : AbstractValidator<RetryCheckoffReversalCommand>
{
    public RetryCheckoffReversalCommandValidator()
    {
        RuleFor(x => x.ReversalId).NotEmpty();
    }
}
