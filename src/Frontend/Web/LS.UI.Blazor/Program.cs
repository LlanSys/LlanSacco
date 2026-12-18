using LS.SharedKernel.Features.ControlPlane;
using LS.UI.Blazor.Components;
using LS.UI.Blazor.Components.Security;
using LS.UI.Blazor.Features.Accounting.Contracts.Implementations;
using LS.UI.Blazor.Features.Accounting.Contracts.Interfaces;
using LS.UI.Blazor.Features.Membership.Contracts.Implementations;
using LS.UI.Blazor.Features.Membership.Contracts.Interfaces;
using LS.UI.Blazor.Features.Loans.Contracts.Interfaces;
using LS.UI.Blazor.Features.Loans.Contracts.Implementations;
using LS.UI.Blazor.Features.CheckOff.Contracts.Interfaces;
using LS.UI.Blazor.Features.CheckOff.Contracts.Implementations;
using Microsoft.AspNetCore.Components.Authorization;
using LS.UI.Blazor.Configuration;
using LS.UI.Blazor.Features.HR.Departments.Contracts.Implementations;
using LS.UI.Blazor.Features.HR.Employees.Contracts.Implementations;
using LS.UI.Blazor.Features.IAM.Users.Contracts.Implementations;
using LS.UI.Blazor.Features.HR.Payroll.Contracts.Implementations;
using LS.UI.Blazor.Features.IAM.Users.Contracts.Interfaces;
using LS.UI.Blazor.Features.IAM.Users.Implementations;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Implementations;
using LS.UI.Blazor.Features.Shared.BackendApi.Contracts.Interfaces;
using LS.UI.Blazor.Features.Shared.Lookups.Contracts.Implementations;
using LS.UI.Blazor.Features.Shared.Messaging;
using LS.UI.Blazor.Features.ControlPlane.Tenants.Contracts;
using LS.UI.Blazor.Features.ControlPlane.Tenants.Implementations;
using LS.UI.Blazor.Features.ControlPlane.Auditing.Contracts;
using LS.UI.Blazor.Features.ControlPlane.Auditing.Implementations;
using LS.UI.Blazor.Features.ControlPlane.Stamps.Contracts;
using LS.UI.Blazor.Features.ControlPlane.Stamps.Implementations;
using LS.UI.Blazor.Features.Shared.Payments.Contracts.Implementations;
using LS.UI.Rcl.Features.HR.Departments.Contracts.Interfaces;
using LS.UI.Rcl.Features.HR.Employees.Contracts.Interfaces;
using LS.UI.Rcl.Features.HR.Payroll.Contracts.Interfaces;
using LS.UI.Rcl.Features.IAM.Users.Contracts.Interfaces;
using LS.UI.Rcl.Features.Shared.Lookups.Contracts.Interfaces;
using LS.UI.Rcl.Features.Shared.Payments.Contracts.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using MudBlazor;
using MudBlazor.Services;
using CurrieTechnologies.Razor.SweetAlert2;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);
ConfigurePlatformAssignedPort(builder.WebHost);


// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DetailedErrors = builder.Environment.IsDevelopment()
            && builder.Configuration.GetValue("DetailedErrors", false);
    });

ConfigureDataProtection(builder.Services, builder.Configuration);

builder.Services.AddMudServices();
builder.Services.AddSweetAlert2();

builder.Services.AddAuthorizationCore(options =>
{
    // Platform policies mirror StarterTemplate: explicit platform permission plus MFA; no role bypass.
    options.AddPolicy(
        "ControlPlane.Access",
        policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => PlatformAccess.CanOpenControlPanel(context.User)));

    foreach (var permission in PlatformPermissions.All)
    {
        options.AddPolicy(
            permission,
            policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => PlatformAccess.Can(context.User, permission)));
    }

    SaccoOperationPolicies.Configure(options);
});
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthenticationStateProvider>();
builder.Services
    .AddOptions<BackendApiSettings>()
    .Bind(builder.Configuration.GetSection(BackendApiSettings.SectionName))
    .ValidateDataAnnotations()
    .Validate(settings => Uri.TryCreate(settings.BaseUrl, UriKind.Absolute, out _), "Backend API base URL must be absolute.")
    .ValidateOnStart();

builder.Services
    .AddOptions<SessionLifecycleSettings>()
    .Bind(builder.Configuration.GetSection(SessionLifecycleSettings.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        settings => settings.WarningBeforeTimeoutMinutes < settings.IdleTimeoutMinutes,
        "Session lifecycle warning must happen before the idle timeout.")
    .Validate(
        settings => settings.KeepAliveIntervalMinutes < settings.IdleTimeoutMinutes,
        "Session lifecycle keep-alive interval must be shorter than the idle timeout.")
    .ValidateOnStart();

// Protected browser storage is the durable browser source. The scoped server
// store only bridges periods where JS interop is unavailable within a circuit.
builder.Services.AddScoped<ITokenStorage, TokenStorage>();
builder.Services.AddScoped<IServerTokenStore, ServerTokenStore>();

builder.Services.AddScoped<LS.UI.Blazor.Features.IAM.Users.Implementations.FrontendTenantContext>();
builder.Services.AddScoped<IAuthSession, AuthSession>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.IAM.ExternalSignIn.Contracts.Interfaces.ISignInBindingService, LS.UI.Blazor.Features.IAM.ExternalSignIn.Contracts.Implementations.SignInBindingService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.IAM.Users.State.PasswordRecoveryState>();

builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<LS.UI.Rcl.Features.Shared.Branches.Contracts.Interfaces.IBranchService, LS.UI.Blazor.Features.Shared.Branches.Contracts.Implementations.BranchService>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IPayrollService, PayrollService>();
builder.Services.AddScoped<IIamAdminService, IamAdminService>();
builder.Services.AddScoped<ILookupService, LookupService>();
builder.Services.AddScoped<IPaymentCheckoutService, PaymentCheckoutService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.Shared.OrgSettings.Contracts.IOrgSettingsService, LS.UI.Blazor.Features.Shared.OrgSettings.Implementations.OrgSettingsService>();
builder.Services.AddScoped<IFinanceService, FinanceService>();
builder.Services.AddSingleton(new LS.UI.Blazor.Features.Accounting.Components.LedgerRepairPanel(typeof(LS.UI.Blazor.Features.Banking.Components.PastTransactionsPanel)));
builder.Services.AddScoped<IMembershipService, MembershipService>();
builder.Services.AddScoped<ILoanService, LoanService>();
builder.Services.AddScoped<ICheckOffService, CheckOffService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.Banking.Contracts.Interfaces.ISharesService, LS.UI.Blazor.Features.Banking.Contracts.Implementations.SharesService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.Banking.Contracts.Interfaces.IBankingOperationsService, LS.UI.Blazor.Features.Banking.Contracts.Implementations.BankingOperationsService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.Banking.Contracts.Interfaces.ISavingsService, LS.UI.Blazor.Features.Banking.Contracts.Implementations.SavingsService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.Banking.Contracts.Interfaces.IDividendsService, LS.UI.Blazor.Features.Banking.Contracts.Implementations.DividendsService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IAuthenticatorQrCodeService, AuthenticatorQrCodeService>();
builder.Services.AddScoped<ITenantService, TenantService>();
builder.Services.AddScoped<LS.UI.Blazor.Features.ControlPlane.Modules.Contracts.IModuleService, LS.UI.Blazor.Features.ControlPlane.Modules.Implementations.ModuleService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IDeploymentStampService, DeploymentStampService>();
var httpClientBuilder = builder.Services.AddHttpClient<IBackendApiClient, BackendApiClient>((serviceProvider, client) =>
{
    var settings = serviceProvider.GetRequiredService<IOptions<BackendApiSettings>>().Value;
    client.BaseAddress = new Uri(settings.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
});

if (builder.Environment.IsDevelopment())
{
    httpClientBuilder.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
    });
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAntiforgery();

app.MapStaticAssets();
// The HTTP endpoint serves the interactive shell. Native AuthorizeRouteView evaluates the restored
// API identity inside the circuit; all data stays behind authorized APIs. Without AllowAnonymous the
// server-side authorization middleware challenges [Authorize] pages on a direct link or refresh and,
// with no HTTP authentication scheme registered, fails with a 500 (ported from StarterTemplate).
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AllowAnonymous();

app.Run();

static void ConfigureDataProtection(IServiceCollection services, IConfiguration configuration)
{
    services.AddOptions<DataProtectionSettings>()
        .Bind(configuration.GetSection(DataProtectionSettings.SectionName))
        .Validate(
            settings => !string.IsNullOrWhiteSpace(settings.ApplicationName),
            "DataProtection:ApplicationName is required and must remain stable after protected data has been issued.")
        .ValidateOnStart();

    var settings = configuration
        .GetSection(DataProtectionSettings.SectionName)
        .Get<DataProtectionSettings>();

    var applicationName = string.IsNullOrWhiteSpace(settings?.ApplicationName)
        ? "LlanSacco"
        : settings.ApplicationName.Trim();

    var dataProtectionBuilder = services.AddDataProtection()
        .SetApplicationName(applicationName);

    if (string.IsNullOrWhiteSpace(settings?.KeysPath))
    {
        return;
    }

    Directory.CreateDirectory(settings.KeysPath);
    dataProtectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(settings.KeysPath));
}

static void ConfigurePlatformAssignedPort(ConfigureWebHostBuilder webHost)
{
    var port = Environment.GetEnvironmentVariable("PORT");

    if (string.IsNullOrWhiteSpace(port))
    {
        return;
    }

    if (!int.TryParse(port, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedPort) ||
        parsedPort <= 0)
    {
        throw new InvalidOperationException("The PORT environment variable must be a positive integer.");
    }

    webHost.UseUrls($"http://+:{parsedPort}");
}
