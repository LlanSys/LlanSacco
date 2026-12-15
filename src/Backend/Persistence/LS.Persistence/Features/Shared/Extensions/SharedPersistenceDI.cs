using LS.Domain.Features.Shared.Branches.Contracts.Repositories;
using LS.Persistence.Features.Shared.Branches.Repositories;
using LS.Persistence.Features.Shared.Migrations.Generators;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.HR.Employees.Contracts.Repositories;
using LS.Domain.Features.IAM.Users.Contracts.Repositories;
using LS.Domain.Features.Shared.Payments.Contracts.Repositories;
using LS.Domain.Shared.Contracts.Repositories;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.Persistence.Features.Shared.EmailTemplates.Repositories;
using LS.Persistence.Features.Shared.FailedMessages.Repositories;

using LS.Persistence.Features.Shared.Payments.Repositories;
using LS.Domain.Features.Shared.OrgSettings.Contracts.Repositories;
using LS.Persistence.Features.Shared.OrgSettings.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Reflection;
using LS.Persistence.Common.Interceptors;

namespace LS.Persistence.Features.Shared.Extensions;

public static class SharedPersistenceDI
{
    public static IServiceCollection AddSharedPersistence(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("SharedConnection")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("SharedConnection (or DefaultConnection) not found.");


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
                    pgOptions.MigrationsHistoryTable("__EFMigrationsHistory_Shared");
                })
                .ReplaceService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator, IdempotentNpgsqlMigrationsSqlGenerator>();


            // SQL parameter values are personal data; log them only on an explicit Development opt-in.
            if (LS.Persistence.Common.SensitiveDataLogging.IsEnabled(configuration, environment))
            {
                options.EnableSensitiveDataLogging();
            }

            options.AddInterceptors(provider.GetRequiredService<TenantConnectionInterceptor>());
        }

        services.AddDbContext<SharedDBContext, SharedPostgreSqlDBContext>(ConfigureDbContextOptions);



        services.AddScoped<IEmailTemplateRepository, SharedEmailTemplateRepository>();
        services.AddScoped<IFailedMessageRepository, SharedFailedMessageRepository>();
        services.AddScoped<IPaymentRecordRepository, SharedPaymentRecordRepository>();
        services.AddScoped<IOrgSettingRepository, OrgSettingRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IStaffBranchAssignmentRepository, StaffBranchAssignmentRepository>();
        services.AddScoped<IStaffBranchAssignmentChangeRepository, StaffBranchAssignmentChangeRepository>();
        services.TryAddSingleton<LS.Domain.Shared.Contracts.Common.IWriteConflicts, LS.Persistence.Common.PostgresWriteConflicts>();
        services.AddScoped<ISharedUnitOfWork, SharedUnitOfWork>();

        return services;
    }
}


