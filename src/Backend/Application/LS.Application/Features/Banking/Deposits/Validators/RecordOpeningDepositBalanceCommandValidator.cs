using FluentValidation;
using LS.Application.Features.Banking.Deposits.Commands;

namespace LS.Application.Features.Banking.Deposits.Validators;

internal sealed class RecordOpeningDepositBalanceCommandValidator : AbstractValidator<RecordOpeningDepositBalanceCommand>
{
    public RecordOpeningDepositBalanceCommandValidator()
    {
        RuleFor(x => x.MemberId).NotEmpty();
        RuleFor(x => x.DepositProductId).NotEmpty();
        RuleFor(x => x.Principal).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.AccruedInterest).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Cutoff).NotEmpty();
        RuleFor(x => x.MaturityDate).GreaterThan(x => x.Cutoff)
            .WithMessage("A deposit carried over at cutover must mature after the cutoff; matured deposits are paid out or rolled over first.");
        RuleFor(x => x.Reference).NotEmpty().MaximumLength(100);
    }
}
