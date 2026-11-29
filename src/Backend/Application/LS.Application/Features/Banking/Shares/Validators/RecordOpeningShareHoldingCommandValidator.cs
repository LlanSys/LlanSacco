using FluentValidation;
using LS.Application.Features.Banking.Shares.Commands;

namespace LS.Application.Features.Banking.Shares.Validators;

internal sealed class RecordOpeningShareHoldingCommandValidator : AbstractValidator<RecordOpeningShareHoldingCommand>
{
    public RecordOpeningShareHoldingCommandValidator()
    {
        RuleFor(x => x.MemberId).NotEmpty();
        RuleFor(x => x.ShareProductId).NotEmpty();
        RuleFor(x => x.NumberOfShares).GreaterThan(0);
        RuleFor(x => x.BookValue).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Cutoff).NotEmpty();
        RuleFor(x => x.Reference).NotEmpty().MaximumLength(100);
    }
}
