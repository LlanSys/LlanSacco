using FluentValidation;
using LS.Application.Features.Banking.Ledger.Commands;

namespace LS.Application.Features.Banking.Ledger.Validators;

internal sealed class PostPastTransactionsCommandValidator : AbstractValidator<PostPastTransactionsCommand>
{
    public PostPastTransactionsCommandValidator() => RuleFor(x => x.From).NotEmpty();
}
