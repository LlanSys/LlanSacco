using FluentValidation;
using LS.Application.Features.Loans.LoanApplications.Commands;

namespace LS.Application.Features.Loans.LoanApplications.Validators;

internal sealed class ReissueLoanLedgerEventCommandValidator : AbstractValidator<ReissueLoanLedgerEventCommand>
{
    public ReissueLoanLedgerEventCommandValidator()
    {
        RuleFor(request => request.EventType).NotEmpty().MaximumLength(255);
        RuleFor(request => request.SourceEventId).NotEmpty();
    }
}
