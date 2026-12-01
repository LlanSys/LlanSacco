using FluentValidation;
using LS.Application.Features.Cutover.OpeningBalances.Commands;

namespace LS.Application.Features.Cutover.OpeningBalances.Validators;

internal sealed class ValidateOpeningBalanceBatchCommandValidator : AbstractValidator<ValidateOpeningBalanceBatchCommand>
{
    public ValidateOpeningBalanceBatchCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
    }
}
