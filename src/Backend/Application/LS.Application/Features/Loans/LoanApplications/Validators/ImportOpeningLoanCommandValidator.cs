using FluentValidation;
using LS.Application.Features.Loans.LoanApplications.Commands;

namespace LS.Application.Features.Loans.LoanApplications.Validators;

internal sealed class ImportOpeningLoanCommandValidator : AbstractValidator<ImportOpeningLoanCommand>
{
    public ImportOpeningLoanCommandValidator()
    {
        RuleFor(x => x.LoanNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.MemberId).NotEmpty();
        RuleFor(x => x.LoanProductId).NotEmpty();
        RuleFor(x => x.OriginalPrincipal).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.OutstandingPrincipal).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .LessThanOrEqualTo(x => x.OriginalPrincipal).WithMessage("Outstanding principal cannot exceed the original principal.");
        RuleFor(x => x.InterestRate).InclusiveBetween(0, 100);
        RuleFor(x => x.OriginalTermMonths).InclusiveBetween(1, 600);
        RuleFor(x => x.RemainingTermMonths).InclusiveBetween(1, 600)
            .LessThanOrEqualTo(x => x.OriginalTermMonths).WithMessage("Remaining term cannot exceed the original term.");
        RuleFor(x => x.OpeningInterestArrears).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Cutoff).NotEmpty();
        RuleFor(x => x.DisbursementDate).LessThanOrEqualTo(x => x.Cutoff).WithMessage("A carried-over loan must have been disbursed by the cutoff.");
        RuleFor(x => x.NextDueDate).GreaterThan(x => x.Cutoff).WithMessage("The next instalment must fall after the cutoff.");
    }
}
