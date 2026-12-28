using LS.Application.Features.CheckOff.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Application.Features.CheckOff;

public static class CheckoffReversalsDI
{
    public static IServiceCollection AddCheckoffReversals(this IServiceCollection services) =>
        services
            .AddScoped<CheckoffReversalChecks>()
            .AddScoped<CheckoffReversalDecisions>();
}
