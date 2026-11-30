using FluentValidation;
using LS.Application.Features.Cutover.OpeningBalances.Commands;

namespace LS.Application.Features.Cutover.OpeningBalances.Validators;

internal sealed class RejectOpeningBalanceBatchCommandValidator : AbstractValidator<RejectOpeningBalanceBatchCommand>
{
    public RejectOpeningBalanceBatchCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
