using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Batches;

namespace LS.Application.Features.CheckOff.Validators.Batches;

internal sealed class RetryCheckoffBatchCommandValidator : AbstractValidator<RetryCheckoffBatchCommand>
{
    public RetryCheckoffBatchCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
    }
}
