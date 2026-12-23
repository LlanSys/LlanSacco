using FluentValidation;
using LS.Application.Features.Accounting.Commands;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class ReverseJournalCommandValidator : AbstractValidator<ReverseJournalCommand>
{
    /// <summary>Leaves room in the journal's description (500) for "Reversal of", the longest reference and the reason.</summary>
    public const int ReasonMaxLength = 350;

    public ReverseJournalCommandValidator()
    {
        RuleFor(command => command.JournalId).NotEmpty();
        RuleFor(command => command.Request).NotNull();
        When(
            command => command.Request is not null,
            () =>
            {
                RuleFor(command => command.Request.ReferenceNumber).NotEmpty().MaximumLength(100);
                RuleFor(command => command.Request.Reason).NotEmpty().MaximumLength(ReasonMaxLength);
            });
    }
}
