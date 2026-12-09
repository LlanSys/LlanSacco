using FluentValidation;
using LS.Application.Features.Banking.Settings.Commands;

namespace LS.Application.Features.Banking.Settings.Validators;

internal sealed class UpdateBankingSettingsCommandValidator : AbstractValidator<UpdateBankingSettingsCommand>
{
    public UpdateBankingSettingsCommandValidator()
    {
        RuleFor(x => x.Settings.InterestTaxRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.DividendTaxRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.NonResidentInterestTaxRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.NonResidentDividendTaxRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.ReserveTransferRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.MinimumCoreCapital).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.MinimumCoreToAssets).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.MinimumCoreToDeposits).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.MinimumInstitutionalToAssets).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.MinimumInstitutionalToCore).InclusiveBetween(0, 100).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.CapitalDeductions).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Settings.FinancialYearEndMonth).InclusiveBetween(1, 12);
    }
}
