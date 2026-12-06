using FluentValidation;
using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.SharedKernel.Features.IAM.ExternalSignIn;

namespace LS.Application.Features.IAM.ExternalSignIn.Validators;

internal sealed class RequestSignInBindingCommandValidator : AbstractValidator<RequestSignInBindingCommand>
{
    public RequestSignInBindingCommandValidator()
    {
        RuleFor(command => command.Provider).Must(ExternalSignInProviders.IsKnown).WithMessage("Choose Microsoft or Google.");
    }
}
