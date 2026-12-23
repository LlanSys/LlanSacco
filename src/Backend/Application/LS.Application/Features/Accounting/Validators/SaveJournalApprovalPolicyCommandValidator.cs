using FluentValidation;
using LS.Application.Features.Accounting.Commands;
using LS.Domain.Features.Accounting.Entities;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class SaveJournalApprovalPolicyCommandValidator : AbstractValidator<SaveJournalApprovalPolicyCommand>
{
    public SaveJournalApprovalPolicyCommandValidator()
    {
        RuleFor(x => x.Request.BasedOnVersion).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Request.Bands).NotNull().Custom((bands, context) =>
        {
            if (bands is not null
                && JournalApprovalPolicyVersion.FindProblem(
                    [.. bands.Select(band => (band.UpTo, band.RequiredApprovals, band.RequiredSeniorApprovals))]) is { } problem)
            {
                context.AddFailure(problem);
            }
        });
    }
}
