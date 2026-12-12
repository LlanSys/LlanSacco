using FluentValidation;
using LS.Application.Features.Accounting.Commands;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class ApproveJournalCommandValidator : AbstractValidator<ApproveJournalCommand>
{
    public ApproveJournalCommandValidator()
    {
        RuleFor(x => x.JournalId).NotEmpty();
    }
}
