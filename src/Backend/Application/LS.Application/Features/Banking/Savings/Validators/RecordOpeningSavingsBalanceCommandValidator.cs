using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class RecordOpeningSavingsBalanceCommandValidator : AbstractValidator<RecordOpeningSavingsBalanceCommand>
{
    public RecordOpeningSavingsBalanceCommandValidator()
    {
        RuleFor(x => x.MemberId).NotEmpty();
        RuleFor(x => x.SavingsProductId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Cutoff).NotEmpty();
        RuleFor(x => x.Reference).NotEmpty().MaximumLength(100);
    }
}
