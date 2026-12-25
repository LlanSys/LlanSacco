using FluentValidation;
using LS.Application.Features.CheckOff.Queries.Employers;

namespace LS.Application.Features.CheckOff.Validators.Employers;

internal sealed class GetEmployerDetailsQueryValidator : AbstractValidator<GetEmployerDetailsQuery>
{
    public GetEmployerDetailsQueryValidator()
    {
        RuleFor(x => x.EmployerId).NotEmpty();
    }
}
