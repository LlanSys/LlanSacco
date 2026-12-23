using FluentValidation;
using LS.Application.Features.Accounting.Queries;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Validators;

internal sealed class GetJournalRegisterQueryValidator : AbstractValidator<GetJournalRegisterQuery>
{
    public GetJournalRegisterQueryValidator()
    {
        // Bounded so that skipping to a page never overflows.
        RuleFor(query => query.Request.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(query => query.Request.PageSize).InclusiveBetween(1, JournalRegisterRequest.MaxPageSize);
        RuleFor(query => query.Request.Search).MaximumLength(200);
        RuleFor(query => query.Request.Kind).IsInEnum();
        RuleFor(query => query.Request.To)
            .GreaterThanOrEqualTo(query => query.Request.From!.Value)
            .When(query => query.Request.From is not null && query.Request.To is not null)
            .WithMessage("The last day cannot be before the first.");
    }
}
