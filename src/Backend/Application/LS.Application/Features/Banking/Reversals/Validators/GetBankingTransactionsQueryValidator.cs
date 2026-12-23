using FluentValidation;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.Application.Features.Banking.Reversals.Queries;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;

namespace LS.Application.Features.Banking.Reversals.Validators;

internal sealed class GetBankingTransactionsQueryValidator : AbstractValidator<GetBankingTransactionsQuery>
{
    public GetBankingTransactionsQueryValidator()
    {
        // Bounded so that skipping to a page never overflows.
        RuleFor(query => query.Request.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(query => query.Request.PageSize).InclusiveBetween(1, BankingTransactionsRequest.MaxPageSize);
        RuleFor(query => query.Request.Search).MaximumLength(200);
        RuleFor(query => query.Request.Kind)
            .Must(kind => kind.TryToEnum<BankingTransactionKind>(out _))
            .When(query => !string.IsNullOrEmpty(query.Request.Kind))
            .WithMessage("Choose a kind of transaction from the list.");

        RuleFor(query => query.Request.To)
            .GreaterThanOrEqualTo(query => query.Request.From!.Value)
            .When(query => query.Request.From is not null && query.Request.To is not null)
            .WithMessage("The last day cannot be before the first.");
    }
}
