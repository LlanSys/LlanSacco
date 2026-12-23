using FluentValidation;
using LS.Application.Features.Banking.Reversals.Commands;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.SharedKernel.Extensions;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class RequestBankingReversalCommandValidator : AbstractValidator<RequestBankingReversalCommand>
{
    public RequestBankingReversalCommandValidator()
    {
        RuleFor(x => x.Request.TransactionId).NotEmpty();
        RuleFor(x => x.Request.Kind)
            .Must(kind => kind.TryToEnum<BankingTransactionKind>(out _))
            .WithMessage("Choose a transaction to reverse.");

        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(350);
    }
}
