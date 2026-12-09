using FluentValidation;
using LS.Application.Features.Banking.Dividends.Commands;

namespace LS.Application.Features.Banking.Dividends.Validators;

internal sealed class ApproveDividendCommandValidator : AbstractValidator<ApproveDividendCommand>
{
    public ApproveDividendCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty();
        RuleFor(x => x.Request.ApprovalReference).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.RequirementsConfirmed).Equal(true)
            .WithMessage("Confirm that the accounts are audited, reserves are set aside and capital requirements are met.");
    }
}
