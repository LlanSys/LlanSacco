using FluentValidation;
using LS.Application.Features.Accounting.Commands;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class WithdrawJournalCommandValidator : AbstractValidator<WithdrawJournalCommand>
{
    public WithdrawJournalCommandValidator()
    {
        RuleFor(x => x.JournalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
