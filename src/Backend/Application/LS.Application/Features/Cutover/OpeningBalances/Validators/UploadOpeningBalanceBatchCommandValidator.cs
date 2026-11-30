using FluentValidation;
using LS.Application.Features.Cutover.OpeningBalances.Commands;
using LS.Domain.Features.Cutover.Enums;

namespace LS.Application.Features.Cutover.OpeningBalances.Validators;

internal sealed class UploadOpeningBalanceBatchCommandValidator : AbstractValidator<UploadOpeningBalanceBatchCommand>
{
    public const int MaxRows = 50_000;

    public UploadOpeningBalanceBatchCommandValidator()
    {
        RuleFor(x => x.Request).NotNull();
        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.Cutoff).NotEmpty();
            RuleFor(x => x.Request.MappingVersion).NotEmpty().MaximumLength(50);
            RuleFor(x => x.Request.Description).MaximumLength(250);
            RuleFor(x => x.Request.Rows).NotEmpty().Must(rows => rows.Count <= MaxRows)
                .WithMessage($"A batch holds at most {MaxRows:N0} rows; split larger books by kind.");
            RuleFor(x => x.Request.Rows)
                .Must(rows => rows.Select(r => r.SourceRowId?.Trim()).Distinct(StringComparer.Ordinal).Count() == rows.Count)
                .WithMessage("Every row needs a distinct source row identifier.");
            RuleForEach(x => x.Request.Rows).ChildRules(row =>
            {
                row.RuleFor(r => r.SourceRowId).NotEmpty().MaximumLength(100);
                row.RuleFor(r => r.Kind).Must(k => Enum.TryParse<OpeningBalanceRowKind>(k, ignoreCase: true, out _))
                    .WithMessage("Kind must be Savings, Deposit, Shares, Loan or LedgerLine.");
                row.RuleFor(r => r.MemberNumber).MaximumLength(50);
                row.RuleFor(r => r.ProductCode).MaximumLength(50);
                row.RuleFor(r => r.AccountCode).MaximumLength(50);
                row.RuleFor(r => r.LoanNumber).MaximumLength(50);
            });
        });
    }
}
