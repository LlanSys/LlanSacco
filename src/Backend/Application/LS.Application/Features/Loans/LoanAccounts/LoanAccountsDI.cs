using LS.Application.Features.Accounting.Contracts.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Application.Features.Loans.LoanAccounts;

public static class LoanAccountsDI
{
    public static IServiceCollection AddLoanAccounts(this IServiceCollection services) =>
        services
            .AddScoped<LoanAccountWriter>()
            .AddScoped<ILedgerLockCheck, LoanInterestLockCheck>();
}
