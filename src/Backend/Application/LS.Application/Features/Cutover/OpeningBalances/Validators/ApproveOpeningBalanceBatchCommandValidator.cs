using FluentValidation;
using LS.Application.Features.Cutover.OpeningBalances.Commands;

namespace LS.Application.Features.Cutover.OpeningBalances.Validators;

internal sealed class ApproveOpeningBalanceBatchCommandValidator : AbstractValidator<ApproveOpeningBalanceBatchCommand>
{
    public ApproveOpeningBalanceBatchCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
    }
}
