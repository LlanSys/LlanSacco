using FluentValidation;
using LS.Application.Features.IAM.ExternalSignIn.Commands;

namespace LS.Application.Features.IAM.ExternalSignIn.Validators;

internal sealed class RevokeSignInBindingRequestCommandValidator : AbstractValidator<RevokeSignInBindingRequestCommand>
{
    public RevokeSignInBindingRequestCommandValidator()
    {
        RuleFor(command => command.RequestId).NotEmpty();
    }
}
