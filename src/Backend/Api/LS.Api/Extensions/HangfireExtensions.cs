using Hangfire.Dashboard;
using Hangfire;
using Hangfire.PostgreSql;
using LS.Infrastructure.Features.ControlPlane.Tenants.Jobs;
using LS.Infrastructure.Features.Banking.Savings.Jobs;
using LS.Infrastructure.Features.Banking.GuarantorReservations.Jobs;
using LS.Infrastructure.Features.Loans.Jobs;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;

namespace LS.Api.Extensions;

public static class HangfireExtensions
{
    public static IServiceCollection AddHangfireServices(this IServiceCollection services, IConfiguration configuration)
    {

        var connectionString = configuration.GetConnectionString("SharedConnection")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("SharedConnection (or DefaultConnection) not found for Hangfire.");

        services.AddHangfire(config =>
        {
            config.SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings();

            config.UsePostgreSqlStorage(options =>
                options.UseNpgsqlConnection(connectionString));

        });

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Environment.ProcessorCount * 2;
        });

        services.AddTransient<TenantSavingsInterestJob>();
        services.AddTransient<TenantGuarantorReservationJob>();
        services.AddTransient<TenantLoanInterestJob>();
        services.AddTransient<WorkspaceSetupJob>();
        services.AddTransient<LS.Application.Features.Banking.Savings.Jobs.CalculateSavingsInterestJob>();
        services.AddTransient<LS.Application.Features.Banking.Deposits.Jobs.CalculateDepositInterestJob>();
        services.AddTransient<LS.Application.Features.Banking.Deposits.Jobs.ProcessDepositMaturitiesJob>();

        return services;
    }

    public static IApplicationBuilder UseHangfireDashboard(this IApplicationBuilder app)
    {
        // The dashboard can trigger and delete jobs across every tenant and cannot use the API's bearer tokens, so it
        // is exposed only to local requests in Development. Deployed environments operate jobs through logs and the API.
        var environment = app.ApplicationServices.GetRequiredService<IWebHostEnvironment>();

        if (environment.IsDevelopment())
        {
            app.UseHangfireDashboard(
                "/hangfire",
                new DashboardOptions
                {
                    Authorization = [new LocalRequestsOnlyAuthorizationFilter()],
                });
        }

        // Schedule Background Jobs
        RecurringJob.AddOrUpdate<TenantGuarantorReservationJob>(
            "expire-guarantor-reservations", job => job.ScheduleAsync(CancellationToken.None), "*/5 * * * *");

        RecurringJob.AddOrUpdate<WorkspaceSetupJob>(
            "set-up-workspaces", job => job.ScheduleAsync(CancellationToken.None), "*/5 * * * *");

        RecurringJob.AddOrUpdate<TenantSavingsInterestJob>(
            "calculate-savings-interest",
            job => job.ScheduleAsync(CancellationToken.None),
            Cron.Daily(23, 0) // Run daily at 11:00 PM
        );

        RecurringJob.AddOrUpdate<TenantLoanInterestJob>(
            "charge-loan-interest",
            job => job.ScheduleAsync(CancellationToken.None),
            Cron.Daily(21, 30) // UTC: half past midnight in Kenya, so interest is charged on the day it falls due
        );

        return app;
    }
}
