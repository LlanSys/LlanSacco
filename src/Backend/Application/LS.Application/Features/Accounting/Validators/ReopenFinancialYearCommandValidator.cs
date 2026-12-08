using FluentValidation;
using LS.Application.Features.Accounting.Commands;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class ReopenFinancialYearCommandValidator : AbstractValidator<ReopenFinancialYearCommand>
{
    public ReopenFinancialYearCommandValidator()
    {
        RuleFor(x => x.Request.Year).InclusiveBetween(2000, 2100);
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(500);
    }
}
