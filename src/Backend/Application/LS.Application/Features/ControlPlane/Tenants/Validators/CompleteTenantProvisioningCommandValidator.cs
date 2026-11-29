using FluentValidation;
using LS.Application.Features.ControlPlane.Tenants.Commands;

namespace LS.Application.Features.ControlPlane.Tenants.Validators;

internal class CompleteTenantProvisioningCommandValidator : AbstractValidator<CompleteTenantProvisioningCommand>
{
    public CompleteTenantProvisioningCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.OperationId).NotNull().NotEqual(Guid.Empty);
        RuleFor(x => x.DatabaseConnectionString)
            .NotEmpty().MaximumLength(4096).When(x => x.Succeeded);
        RuleFor(x => x.ClientOrigin)
            .NotEmpty().MaximumLength(2048).When(x => x.Succeeded);
        RuleFor(x => x.DatabaseProvider)
            .Must(provider => provider is null
                || string.Equals(provider, CompleteTenantProvisioningCommandHandler.SupportedDatabaseProvider, StringComparison.OrdinalIgnoreCase))
            .WithMessage("LlanSacco provisions PostgreSQL stamps only.");
    }
}
