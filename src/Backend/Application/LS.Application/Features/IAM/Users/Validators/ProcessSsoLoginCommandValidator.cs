using FluentValidation;
using LS.Application.Features.IAM.Users.Commands;

namespace LS.Application.Features.IAM.Users.Validators;

internal sealed class ProcessSsoLoginCommandValidator : AbstractValidator<ProcessSsoLoginCommand>
{
    public ProcessSsoLoginCommandValidator()
    {
        RuleFor(request => request.Provider).NotEmpty().Must(provider => provider is "EntraId" or "Google");
        RuleFor(request => request.ProviderKey).NotEmpty().MaximumLength(128);
        RuleFor(request => request.InvitationToken).NotEmpty().When(request => request.InvitationEmail is not null);
    }
}
