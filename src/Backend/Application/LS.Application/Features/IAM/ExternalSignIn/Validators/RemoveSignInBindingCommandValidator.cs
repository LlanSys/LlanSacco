using FluentValidation;
using LS.Application.Features.IAM.ExternalSignIn.Commands;

namespace LS.Application.Features.IAM.ExternalSignIn.Validators;

internal sealed class RemoveSignInBindingCommandValidator : AbstractValidator<RemoveSignInBindingCommand>
{
    public RemoveSignInBindingCommandValidator()
    {
        RuleFor(command => command.BindingId).NotEmpty();
    }
}
