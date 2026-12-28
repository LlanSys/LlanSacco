using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.GuarantorReservations.Services;
using LS.Application.Features.Banking.Reversals.Contracts.Interfaces;
using LS.Application.Features.Banking.Reversals.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Application.Features.Banking.Reversals;

public static class BankingReversalsDI
{
    public static IServiceCollection AddBankingReversals(this IServiceCollection services) =>
        services
            .AddScoped<InterestDates>()
            .AddScoped<GuaranteeRestorer>()
            .AddScoped<ReversalPlanner>()
            .AddScoped<ReversalCompletion>()
            .AddScoped<ICheckoffDepositReversals, CheckoffDepositReversals>()
            .AddScoped<ITransactionReverser, SavingsReverser>()
            .AddScoped<ITransactionReverser, TermDepositReverser>()
            .AddScoped<ITransactionReverser, ShareReverser>()
            .AddScoped<ITransactionReverser, CounterCashReverser>()
            .AddScoped<ITransactionReverser, BankCashReverser>();
}
