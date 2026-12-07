using FluentValidation;
using LS.Application.Features.Accounting.Commands;
using LS.Domain.Features.Accounting.Entities;

namespace LS.Application.Features.Accounting.Validators.UpsertLedgerAccountMapping;

internal sealed class UpsertLedgerAccountMappingCommandValidator : AbstractValidator<UpsertLedgerAccountMappingCommand>
{
    public UpsertLedgerAccountMappingCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();

        When(
            x => x.Request is not null,
            () =>
            {
                RuleFor(x => x.Request.Subject)
                    .Must(LedgerAccountSubjects.IsSupported)
                    .WithName("Subject")
                    .WithMessage($"Subject must be one of {string.Join(", ", LedgerAccountSubjects.All)}.");

                RuleFor(x => x.Request.SubjectId)
                    .Must(id => id.HasValue && id.Value != Guid.Empty)
                    .When(x => LedgerAccountSubjects.IsSupported(x.Request.Subject) && !LedgerAccountSubjects.IsTenantWide(x.Request.Subject))
                    .WithName("SubjectId")
                    .WithMessage("A product mapping requires the product identity.");

                RuleFor(x => x.Request.SubjectId)
                    .Must(id => !id.HasValue || id.Value == Guid.Empty)
                    .When(x => LedgerAccountSubjects.IsTenantWide(x.Request.Subject))
                    .WithName("SubjectId")
                    .WithMessage("This subject applies to the whole tenant and takes no subject identity.");

                RuleFor(x => x.Request.ControlGlAccountId).NotEmpty().WithName("ControlGlAccountId");

                RuleFor(x => x.Request.InterestGlAccountId)
                    .Null()
                    .When(x => LedgerAccountSubjects.IsSupported(x.Request.Subject) && LedgerAccountSubjects.InterestAccountType(x.Request.Subject) is null)
                    .WithName("InterestGlAccountId")
                    .WithMessage("This subject has no interest ledger account.");

                RuleFor(x => x.Request.InterestGlAccountId)
                    .Must((command, id) => id != command.Request.ControlGlAccountId)
                    .When(x => x.Request.InterestGlAccountId.HasValue)
                    .WithName("InterestGlAccountId")
                    .WithMessage("Control and interest must use different ledger accounts.");

                RuleFor(x => x.Request.Description).MaximumLength(250);
            });
    }
}
