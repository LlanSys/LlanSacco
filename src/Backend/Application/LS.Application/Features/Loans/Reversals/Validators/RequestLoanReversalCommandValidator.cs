using FluentValidation;
using LS.Application.Features.Loans.Reversals.Commands;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.SharedKernel.Extensions;

namespace LS.Application.Features.Loans.Reversals.Validators;

internal sealed class RequestLoanReversalCommandValidator : AbstractValidator<RequestLoanReversalCommand>
{
    public RequestLoanReversalCommandValidator()
    {
        RuleFor(x => x.Request.TransactionId).NotEmpty();
        RuleFor(x => x.Request.Kind)
            .Must(kind => kind.TryToEnum<LoanTransactionKind>(out _))
            .WithMessage("Choose a transaction to reverse.");

        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(350);
    }
}
