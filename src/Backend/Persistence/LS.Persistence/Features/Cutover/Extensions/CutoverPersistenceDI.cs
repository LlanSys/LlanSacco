using LS.Persistence.Features.Cutover.Repositories;
using LS.Domain.Features.Cutover.Contracts.Repositories;
using LS.Persistence.Features.Shared.Migrations.Generators;
using LS.Persistence.Features.Cutover.DataContext;
using LS.Domain.Features.Cutover.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Reflection;
using LS.Persistence.Common.Interceptors;
using System;

namespace LS.Persistence.Features.Cutover.Extensions;

public static class CutoverPersistenceDI
{
    public static IServiceCollection AddCutoverPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        // Cutover uses its own connection when configured, otherwise the default database.
        var connectionString = configuration.GetConnectionString("CutoverConnection")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("CutoverConnection (or DefaultConnection) not found.");


        services.TryAddScoped<TenantConnectionInterceptor>();

        void ConfigureDbContextOptions(IServiceProvider provider, DbContextOptionsBuilder options)
        {
            options.UseNpgsql(
                connectionString,
                pgOptions =>
                {
                    pgOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null);
                    pgOptions.CommandTimeout(30);
                    pgOptions.MigrationsAssembly(Assembly.GetExecutingAssembly().FullName);
                    pgOptions.MigrationsHistoryTable("__EFMigrationsHistory_Cutover");
                })
                .ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, IdempotentNpgsqlMigrationsSqlGenerator>();


            options.AddInterceptors(provider.GetRequiredService<TenantConnectionInterceptor>());
        }

        services.AddDbContext<CutoverDBContext, CutoverPostgreSqlDBContext>(ConfigureDbContextOptions);


        services.AddScoped<IOpeningBalanceBatchRepository, OpeningBalanceBatchRepository>();
        services.AddScoped<IOpeningBalanceRowRepository, OpeningBalanceRowRepository>();
        services.AddScoped<ICutoverUnitOfWork, CutoverUnitOfWork>();

        return services;
    }
}
