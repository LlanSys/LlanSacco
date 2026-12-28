using FluentValidation;
using LS.Application.Features.CheckOff.Commands.Reversals;
using LS.SharedKernel.Features.CheckOff;

namespace LS.Application.Features.CheckOff.Validators.Reversals;

internal sealed class RequestCheckoffReversalCommandValidator : AbstractValidator<RequestCheckoffReversalCommand>
{
    public RequestCheckoffReversalCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
        RuleFor(x => x.Request.RowIds).NotEmpty().WithMessage("Choose the lines to reverse.");
        RuleFor(x => x.Request.RowIds).Must(ids => ids.Count <= CheckoffFile.MaxRows).When(x => x.Request.RowIds is not null);
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(350);
    }
}
