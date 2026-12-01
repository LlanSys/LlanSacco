using LS.Persistence.Features.Cutover.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Infrastructure.Features.Cutover.Extensions;

public static class CutoverModuleDI
{
    public static IServiceCollection AddCutoverModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddCutoverPersistence(configuration);
        return services;
    }
}
