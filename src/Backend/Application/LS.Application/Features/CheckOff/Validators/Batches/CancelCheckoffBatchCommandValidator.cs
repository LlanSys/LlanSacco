using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Batches;

namespace LS.Application.Features.CheckOff.Validators.Batches;

internal sealed class CancelCheckoffBatchCommandValidator : AbstractValidator<CancelCheckoffBatchCommand>
{
    public CancelCheckoffBatchCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
    }
}
