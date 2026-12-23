using LS.Application.Features.IAM.Permissions;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Features.Shared.Notifications.Contracts.Implementations.Services;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.Users.Seeding;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Extensions;
using LS.Persistence.Features.IAM.Users.Stores;
using LS.Infrastructure.Features.IAM.Authorization;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.IAM.Extensions;

public static class IamModuleDI
{
    public static IServiceCollection AddIamModule(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddIamPersistence(configuration, environment);

        services.Configure<DevelopmentSeedSettings>(configuration.GetSection(DevelopmentSeedSettings.SectionName));

        services.AddIdentity<AppUser, AppRole>(DependencyInjection.ConfigureIdentityOptions)
            .AddEntityFrameworkStores<IamDBContext>()
            .AddUserStore<TenantUserStore>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<AccountActivationTokenProvider>(AccountActivationTokenProvider.ProviderName);

        services
            .AddOptions<AccountActivationTokenProviderOptions>()
            .Configure<IOptions<IamProvisioningSettings>>(static (options, provisioning) =>
                options.TokenLifespan = TimeSpan.FromHours(provisioning.Value.ActivationLinkLifetimeHours));

        DependencyInjection.ConfigureAuthentication(services, configuration);

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<Login>());

        services.AddScoped<IPasswordResetLinkInspector, PasswordResetLinkInspector>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IClaimsService, ClaimsService>();
        services.AddScoped<IAppUserService, AppUserService>();
        services.AddScoped<IStaffUserDirectory, LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.StaffUserDirectory>();
        services.AddScoped<IStaffPermissions, LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.StaffPermissions>();
        services.AddScoped<IamAccessActivator>();
        services.AddScoped<IamDelegation>();
        services.AddScoped<IWorkspaceAdministratorGrants, WorkspaceAdministratorGrants>();
        services.AddScoped<LS.Application.Features.IAM.Menus.IEffectiveNavigation, LS.Application.Features.IAM.Menus.EffectiveNavigation>();
        services.AddScoped<LS.Application.Features.IAM.ReferenceData.IWorkspaceReferenceData, LS.Application.Features.IAM.ReferenceData.WorkspaceReferenceData>();
        services.AddScoped<SsoCodeStore>();
        services.AddScoped<SignInChallengeFactory>();
        services.AddScoped<LS.Application.Features.IAM.ExternalSignIn.Contracts.Interfaces.ISignInDirectoryPolicy, LS.Infrastructure.Features.IAM.ExternalSignIn.Services.SignInDirectoryPolicy>();
        services.AddScoped<IExternalIdentityConnection, ExternalIdentityConnection>();
        services.AddScoped<IMemberPortalAccessService, MemberPortalAccessService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<ISmsComposer, SmsComposer>();
        services.AddScoped<IUserContextService, UserContextService>();
        services.AddScoped<IIdentityResolutionService, IdentityResolutionService>();
        services.AddScoped<DevelopmentIdentitySeeder>();

        return services;
    }
}
