using FluentValidation;
using LS.Application.Features.Banking.Dividends.Commands;

namespace LS.Application.Features.Banking.Dividends.Validators;

internal sealed class RecordReserveTransferCommandValidator : AbstractValidator<RecordReserveTransferCommand>
{
    public RecordReserveTransferCommandValidator()
    {
        RuleFor(x => x.Request.Year).InclusiveBetween(2000, 2100);
    }
}
