using FluentValidation;
using LS.Application.Features.Banking.Savings.Commands;

namespace LS.Application.Features.Banking.Savings.Validators;

internal sealed class ApproveSavingsInterestCommandValidator : AbstractValidator<ApproveSavingsInterestCommand>
{
    public ApproveSavingsInterestCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty();
        RuleFor(x => x.Request.ApprovalReference).NotEmpty().MaximumLength(200);
    }
}
