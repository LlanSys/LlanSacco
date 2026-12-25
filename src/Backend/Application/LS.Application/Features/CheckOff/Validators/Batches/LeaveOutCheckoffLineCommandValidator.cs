using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Batches;

namespace LS.Application.Features.CheckOff.Validators.Batches;

internal sealed class LeaveOutCheckoffLineCommandValidator : AbstractValidator<LeaveOutCheckoffLineCommand>
{
    public LeaveOutCheckoffLineCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
        RuleFor(x => x.RowId).NotEmpty();
    }
}
