using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Loans.Reversals.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Application.Features.Loans.Reversals;

public static class LoanReversalsDI
{
    public static IServiceCollection AddLoanReversals(this IServiceCollection services) =>
        services
            .AddScoped<LoanReversalPlanner>()
            .AddScoped<LoanReversalCompletion>()
            .AddScoped<ICheckoffRepaymentReversals, CheckoffRepaymentReversals>();
}
