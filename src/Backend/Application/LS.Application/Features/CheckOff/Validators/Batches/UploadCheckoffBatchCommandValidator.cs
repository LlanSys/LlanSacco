using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Batches;
using LS.SharedKernel.Features.CheckOff;

namespace LS.Application.Features.CheckOff.Validators.Batches;

internal sealed class UploadCheckoffBatchCommandValidator : AbstractValidator<UploadCheckoffBatchCommand>
{
    public UploadCheckoffBatchCommandValidator()
    {
        RuleFor(x => x.Request.EmployerId).NotEmpty().WithMessage("Choose an employer.");
        RuleFor(x => x.Request.BatchReference).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Request.ProcessingPeriod).NotEmpty();
        RuleFor(x => x.Request.Rows).NotEmpty().WithMessage("The batch has no deductions.");
        RuleFor(x => x.Request.Rows)
            .Must(rows => rows.Count <= CheckoffFile.MaxRows)
            .When(x => x.Request.Rows is not null)
            .WithMessage("The batch has too many members. Split it into smaller files.");

        RuleForEach(x => x.Request.Rows).ChildRules(row =>
        {
            row.RuleFor(r => r.PayrollNumber).NotEmpty().MaximumLength(100);
            row.RuleFor(r => r.MemberName).NotNull().MaximumLength(200);
            row.RuleFor(r => r.Total).GreaterThan(0).PrecisionScale(18, 2, true);
            row.RuleFor(r => r.Savings).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
            row.RuleFor(r => r.Shares).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
            row.RuleFor(r => r.Total)
                .Must((r, total) => total == r.Savings + r.Shares + (r.Loans?.Sum(loan => loan.Amount) ?? 0))
                .When(r => r.HasSplit)
                .WithMessage("Savings, shares and loans must add up to the total.");

            row.RuleForEach(r => r.Loans).ChildRules(loan =>
            {
                loan.RuleFor(l => l.LoanNumber).NotEmpty().MaximumLength(50);
                loan.RuleFor(l => l.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
            });
        });
    }
}
