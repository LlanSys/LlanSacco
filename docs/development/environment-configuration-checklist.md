# Environment Configuration Checklist

This checklist explains how LlanSacco should be configured locally, when developing locally against Azure services, when deployed to Azure, and when deployed to supported non-Azure container hosts.

Configuration is stamp-scoped. Before adding or renaming cloud settings, confirm the selected SaaS model in `docs/architecture/saas-multitenancy-strategy.md`: local development, pooled production stamp, or isolated tenant stamp.

## Configuration Modes

LlanSacco uses `ASPNETCORE_ENVIRONMENT` for application behavior and normal .NET configuration precedence for values.

- `Development`: local developer experience. Non-secret defaults live in `appsettings.Development.json`; developer-specific secrets live in user-secrets.
- `Production`: deployed runtime behavior. Secrets come from App Service settings, Key Vault references, Key Vault configuration provider, or managed identity.
- Azure-backed local development: still uses `Development`, but selected services point at Azure through user-secrets. This is not a separate environment name; it is a configuration choice.

Avoid creating a custom environment name such as `Native` unless we have a clear hosting reason. It is simpler and safer to keep `Development` plus explicit Azure-backed settings.

## Where Values Belong

- `appsettings.json`: safe defaults, placeholders, feature structure, and non-secret values.
- `appsettings.Development.json`: safe local defaults and local-only toggles.
- User-secrets: local developer secrets such as SQL connection strings, JWT secret, Key Vault URI, provider API keys, and Azure storage connection strings.
- Environment variables: CI/CD, containers, App Service settings, and temporary overrides.
- Azure Key Vault: production secrets and managed secrets used by deployed apps.
- Azure App Service settings: runtime settings, Key Vault references, and non-secret deployment configuration.
- Non-Azure host environment/config variables: production runtime settings for DigitalOcean, Heroku, and generic Docker hosts.

In Azure Container Apps and App Service, the host receives stamp-specific environment variables and Key Vault references. The same container image should run in different stamps without code changes.

Never commit real passwords, account keys, connection strings, API keys, or temporary provisioning passwords.

`DataProtection:ApplicationName` is a cryptographic compatibility identifier, not a display label. Rename the template before its first run, then keep this value stable after protected cookies, TOTP secrets, or tokens have been issued. A later change requires an explicit key/ciphertext migration or security reset plan.

## Naming Rules

- .NET configuration sections use `:` locally, for example `DataProtection:BlobKeyUri`.
- App Service environment variables use `__`, for example `DataProtection__BlobKeyUri`.
- Key Vault secret names use `--`, for example `DataProtection--BlobKeyUri`.

When a Key Vault belongs to an isolated stamp, keep secret names simple and aligned with the POCO section path. Use product or tenant prefixes only for genuinely shared vaults or control-plane secrets.

## Azure Services Used By The Template

| Concern | Azure service | Primary configuration keys | Status |
| --- | --- | --- | --- |
| PostgreSQL database | Azure Database for PostgreSQL Flexible Server or PostgreSQL 17 | `ConnectionStrings:DefaultConnection` | Required for API runtime |
| Data Protection key ring | Azure Blob Storage | `DataProtection:BlobKeyUri` | Implemented |
| Data Protection key encryption | Azure Key Vault key | `DataProtection:KeyEncryptionMode`, `DataProtection:KeyVaultKeyIdentifier` | Implemented |
| Profile images | Azure Blob Storage | `ProfileImageStorage:Provider`, `ProfileImageStorage:AzureBlob:ContainerUri` | Implemented |
| UI-to-API calls | Blazor `HttpClient` | `BackendApi:BaseUrl`, `BackendApi:TransientRetryCount`, `BackendApi:TransientRetryDelayMilliseconds` | Implemented |
| Secret loading | Azure Key Vault | `KeyVault:Uri` | Implemented |
| App hosting | Azure App Service | App settings and managed identity | Ready for deployment work |
| Observability | Application Insights / Azure Monitor | `Observability:AzureMonitor:ConnectionString`, `ApplicationInsights:ConnectionString`, or `APPLICATIONINSIGHTS_CONNECTION_STRING` | Implemented with fallbacks |
| Messaging | RabbitMQ locally; Azure Service Bus in Azure | `Messaging:Transport`, provider-specific settings | Implemented; local Compose smoke remains |
| Caching | Redis locally; Azure Managed Redis in Azure | `CacheSettings:Provider`, provider-specific settings | Implemented with memory fallback and managed-identity support |
| Email delivery | Mailpit locally; provider API in Azure | `EmailSettings:Provider`, provider-specific settings | Implemented; SMTP credentials are not a production standard |
| HTTP output caching | ASP.NET Core OutputCache | `AddOutputCache`, `UseOutputCache`, endpoint policies | Implemented |
| Response compression | ASP.NET Core ResponseCompression | `ResponseCompression:Enabled`, `ResponseCompression:EnableForHttps` | Implemented |
| Feature flags | Configuration-backed feature gate | `FeatureFlags:Provider`, `FeatureFlags:Flags` | Implemented; fail-closed by default |
| SignalR | Authenticated notification hub | `/hubs/notifications` | Implemented baseline |
| Reporting | QuestPDF via reporting abstraction | `Reporting:QuestPdf:License` | Implemented baseline |
| Payments | Payment gateway abstraction with NoOp, Stripe, and M-Pesa adapters | `Payments:Provider`, `Payments:Stripe:*`, `Payments:Mpesa:*` | Code-wired; provider credentials/callback smoke tests are environment-specific certification |
| Entra ID SSO | Microsoft sign-in (one multi-tenant app registration) | `EntraId:Enabled`, `EntraId:ClientId`, `EntraId:ClientSecret`; optional ID-token claim `xms_edov` on the app registration (needed to accept an invitation with Microsoft) | Accounts are reached only by their linked identity: an invitation accepted with a proven email, or Connect from the Security page. Nothing links or creates accounts by email |
| Google sign-in | Google OAuth client | `GoogleSso:Enabled`, `GoogleSso:ClientId`, `GoogleSso:ClientSecret` (callback `/signin-google`) | Same rules as Entra ID; `email_verified` must be true to accept an invitation |
| Sign-in directory bindings | Which Microsoft directories and Google domains may sign in to a workspace | `ExternalSignIn:RequireDirectoryBinding` (default `true`; set `false` only while workspaces bind their directories); Entra redirect URI `{PublicApiOrigin}/api/v1/iam/auth/sso/bind/consent` | Invitation-only: a binding never creates accounts. See `docs/architecture/multi-tenant-external-sign-in.md` |
| External sign-in | Where Microsoft and Google sign-in runs | `ExternalSignIn:PublicApiOrigin` (the API as browsers and providers reach it), `ExternalSignIn:ClientOrigins` (shared UI origins); UI `BackendApi:PublicBaseUrl` | Required when either provider is enabled, or the API refuses to start. A tenant's own UI address is always accepted for that tenant |
| Passkeys/WebAuthn | Browser passkey authentication | `Passkeys:Enabled`, `Passkeys:ServerDomain` (the web app's host name), `Passkeys:ServerName`, `Passkeys:Origins` (the web app's HTTPS origins) | Configured from settings only. With passkeys enabled (the default), outside Development the domain and origins must be set, or start-up fails. Choose the final domain first: a passkey works only on the domain it was registered for, so changing `ServerDomain` later stops existing passkeys from working. To run without passkeys, set `Passkeys:Enabled=false`. Each passkey records its domain; users remove their own from the Security page |
| Password recovery | Email OTP or email reset link | `PasswordRecovery:Mode`, `PasswordRecovery:ResetPath`, `EmailSettings:ClientBaseUrl` | Implemented; exactly one mode is active per deployment |
| Account activation | One-time set-password link, forced password change | `IamProvisioning:ActivationLinkLifetimeHours`, `IamProvisioning:SignInUrl`, `EmailSettings:ClientBaseUrl`, `PasswordRecovery:ResetPath` | Implemented |

## Recommended Local Setup

Use user-secrets for local development:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<local-sql-connection>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "JwtSettings:Secret" "<strong-local-jwt-secret>" --project src\Backend\Api\LS.Api\LS.Api.csproj
```

Staff-initiated account activation (employee **Grant System Access**, member **Grant Portal Access**) never sends a password.
The account gets an unknown random password and the user receives a one-time set-password link built from
`EmailSettings:ClientBaseUrl` + `PasswordRecovery:ResetPath` (set `ClientBaseUrl` to the Blazor origin in every environment;
activation is refused while it is missing). The link lifetime is `IamProvisioning:ActivationLinkLifetimeHours` (default 72, 1–168);
`IamProvisioning:SignInUrl` is the sign-in page named in the email. Until the password is changed, the API answers
`403 PASSWORD_CHANGE_REQUIRED` (claim `pwd_change_required`) for everything except sign-in/out, token refresh, `me`,
password change/reset and authenticator setup.

Password recovery is selected once per deployment. Use `EmailOtp` to send and verify a six-digit code before accepting a new password, or `EmailLink` to send an ASP.NET Identity reset-token link. Do not expose both flows simultaneously.

```powershell
dotnet user-secrets set "PasswordRecovery:Mode" "EmailOtp" --project src\Backend\Api\LS.Api\LS.Api.csproj

# Alternative deployment mode:
dotnet user-secrets set "PasswordRecovery:Mode" "EmailLink" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "EmailSettings:ClientBaseUrl" "https://localhost:7049" --project src\Backend\Api\LS.Api\LS.Api.csproj
```

Local email should normally be captured by Mailpit through the setup script:

```powershell
dotnet user-secrets set "EmailSettings:Provider" "LocalMailpit" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "EmailSettings:LocalMailpit:Host" "localhost" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "EmailSettings:LocalMailpit:Port" "1025" --project src\Backend\Api\LS.Api\LS.Api.csproj
```

Do not use personal mailbox SMTP credentials as the production email path. Production email should use an approved provider API, currently represented by `EmailSettings:Provider=SendGrid`.
SendGrid is Twilio SendGrid. It is managed from the Twilio/SendGrid platform, but it is separate from Twilio SMS or WhatsApp credentials.
The local setup script removes legacy SMTP-style secrets such as `EmailSettings:Username`, `EmailSettings:Password`, and `SmtpSettings:Password` so old personal-mailbox settings cannot accidentally confuse local testing.

Payment providers are selected explicitly:

```powershell
dotnet user-secrets set "Payments:Provider" "NoOp" --project src\Backend\Api\LS.Api\LS.Api.csproj

# Stripe
dotnet user-secrets set "Payments:Provider" "Stripe" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Stripe:SecretKey" "<stripe-secret-key>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Stripe:WebhookSigningSecret" "<stripe-webhook-signing-secret>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Stripe:SuccessUrl" "https://localhost:7049/payments/success" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Stripe:CancelUrl" "https://localhost:7049/payments/cancel" --project src\Backend\Api\LS.Api\LS.Api.csproj

# M-Pesa Daraja
dotnet user-secrets set "Payments:Provider" "Mpesa" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Mpesa:Workspaces:<workspace-id>:ConsumerKey" "<daraja-consumer-key>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Mpesa:Workspaces:<workspace-id>:ConsumerSecret" "<daraja-consumer-secret>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Mpesa:Workspaces:<workspace-id>:ShortCode" "<paybill>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Mpesa:Workspaces:<workspace-id>:PassKey" "<daraja-passkey>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "Payments:Mpesa:CallbackUrlBase" "https://<public-callback-host>" --project src\Backend\Api\LS.Api\LS.Api.csproj
```

Each workspace has its own PayBill and Daraja credentials, because Safaricom keeps one C2B confirmation URL per PayBill:

- A workspace that is not listed under `Payments:Mpesa:Workspaces` cannot take M-Pesa payments. The API refuses to start if a key is not a workspace ID or, with `Environment=Live`, if two workspaces list the same PayBill.
- Set `C2BShortCode` only when customers pay a different short code from the one that sends STK pushes. Safaricom's sandbox does this: STK uses `174379` and C2B a test short code from the portal.
- `CallbackUrlBase` is the API's public HTTPS address, without a path. The API adds `/api/v1/shared/payments/mobile-money/<action>/<workspace-id>`, followed by `/<payment-id>` for STK callbacks; Safaricom rejects addresses containing words such as `mpesa` or `safaricom`.
- After setting a workspace's PayBill, register its C2B URLs from that workspace's Payments page. In production Safaricom accepts this once; to change them, first delete the old ones in its portal.
- Stripe has one webhook address for all workspaces, `https://<api>/api/v1/shared/payments/stripe/webhook`. The checkout session carries the workspace ID in its metadata.

Entra ID SSO is off by default. Enable it only after registering the application in Microsoft Entra ID and adding the redirect URI matching `EntraId:CallbackPath`:

```powershell
dotnet user-secrets set "EntraId:Enabled" "true" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "EntraId:ClientId" "<app-client-id>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "EntraId:ClientSecret" "<app-client-secret>" --project src\Backend\Api\LS.Api\LS.Api.csproj
```

## Provider Readiness Without Enabling Providers

LlanSacco keeps provider integrations code-ready and configuration-ready without forcing every cloned application to use every provider.

The standard is:

- Keep typed JSON sections and settings POCOs present for every supported provider.
- Keep local defaults safe: `Payments:Provider=NoOp`, `EntraId:Enabled=false`, `EmailSettings:Provider=LocalMailpit`, and `Messaging:Transport=RabbitMq`.
- Add real provider secrets only when that provider is selected for a local smoke test or deployed environment.
- Fail fast when a provider is selected but required values are missing.

Do not store placeholder API keys in user-secrets. Empty placeholders belong in JSON; user-secrets should contain real local developer values only.

Provider-specific values to collect when enabling each integration:

| Provider | Enable when | Required local user-secrets |
| --- | --- | --- |
| Twilio SendGrid email | Testing production-style email delivery | `EmailSettings:Provider=SendGrid`, `EmailSettings:SendGrid:ApiKey`, `EmailSettings:FromAddress`, `EmailSettings:ClientBaseUrl` |
| Stripe payments | Testing card/checkout flow | `Payments:Provider=Stripe` or per-request provider selection, `Payments:Stripe:SecretKey`, `Payments:Stripe:WebhookSigningSecret`, `Payments:Stripe:SuccessUrl`, `Payments:Stripe:CancelUrl` |
| M-Pesa Daraja | Testing STK Push/query flow | `Payments:Provider=Mpesa` or per-request provider selection, `ConsumerKey`, `ConsumerSecret`, `ShortCode` and `PassKey` under `Payments:Mpesa:Workspaces:<workspace-id>`, and `Payments:Mpesa:CallbackUrlBase` |
| Entra ID SSO | Testing corporate OIDC login | `EntraId:Enabled=true`, `EntraId:ClientId`, `EntraId:ClientSecret` |
| Azure Service Bus | Testing Azure messaging transport | `Messaging:Transport=AzureServiceBus`, `Messaging:AzureServiceBus:ConnectionString` |

If Azure subscription access is unavailable, leave Entra ID and Azure Service Bus disabled. The JSON sections, settings POCOs, DI registration, and fail-fast validation remain ready for the future subscription upgrade.

For local-only development, leave these values empty so the app uses filesystem/local storage:

```powershell
dotnet user-secrets remove "DataProtection:BlobKeyUri" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets remove "DataProtection:KeyVaultKeyIdentifier" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "ProfileImageStorage:Provider" "Local" --project src\Backend\Api\LS.Api\LS.Api.csproj
# For local Redis, prefer the setup script because it generates matching ignored credentials.
./scripts/setup-local-platform.ps1
```

Azure deployment is intentionally manual-only. After completing the production Azure checklist, use **Actions > Deploy to Azure > Run workflow** and explicitly select `app-service`, `aca-acr`, or `aca-ghcr`. Pushes and pull-request merges run CI only.

## Recommended Azure-Backed Local Setup

Use this when testing Azure integrations from your machine. Your Visual Studio or Azure CLI identity must have the required Azure RBAC roles.

```powershell
dotnet user-secrets set "DataProtection:KeyEncryptionMode" "KeyVault" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "DataProtection:BlobKeyUri" "https://<storage-account>.blob.core.windows.net/dataprotection-keys/keyring.xml" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "DataProtection:KeyVaultKeyIdentifier" "https://<vault>.vault.azure.net/keys/<key>/<version>" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "ProfileImageStorage:Provider" "AzureBlob" --project src\Backend\Api\LS.Api\LS.Api.csproj
dotnet user-secrets set "ProfileImageStorage:AzureBlob:ContainerUri" "https://<storage-account>.blob.core.windows.net/profile-images" --project src\Backend\Api\LS.Api\LS.Api.csproj
```

If your local Azure identity is not ready, use `ProfileImageStorage:AzureBlob:ConnectionString` and `ProfileImageStorage:AzureBlob:ContainerName` only as a controlled local fallback.

## Recommended Azure Production Setup

In Azure App Service:

```text
ASPNETCORE_ENVIRONMENT=Production
KeyVault__Uri=https://<vault>.vault.azure.net/
Passkeys__ServerDomain=<web-app-host>
Passkeys__Origins__0=https://<web-app-host>
DataProtection__ApplicationName=LlanSacco
DataProtection__KeyEncryptionMode=KeyVault
DataProtection__BlobKeyUri=https://<storage-account>.blob.core.windows.net/dataprotection-keys/keyring.xml
DataProtection__KeyVaultKeyIdentifier=https://<vault>.vault.azure.net/keys/<key>/<version>
ProfileImageStorage__Provider=AzureBlob
ProfileImageStorage__AzureBlob__ContainerUri=https://<storage-account>.blob.core.windows.net/profile-images
ProfileImageStorage__AzureBlob__BlobPrefix=profile-images
EmailSettings__Provider=SendGrid
EmailSettings__SendGrid__Endpoint=https://api.sendgrid.com/v3/mail/send
EmailSettings__SendGrid__ApiKey=<key-vault-reference-or-app-setting>
EmailSettings__FromAddress=noreply@your-domain.example
EmailSettings__DisplayName=LlanSacco
PasswordRecovery__Mode=EmailOtp
PasswordRecovery__ResetPath=/iam/reset-password

# Payments
Payments__Provider=NoOp|Stripe|Mpesa
Payments__Stripe__SecretKey=<key-vault-reference>
Payments__Stripe__WebhookSigningSecret=<key-vault-reference>
Payments__Stripe__SuccessUrl=https://your-app/payments/success
Payments__Stripe__CancelUrl=https://your-app/payments/cancel

Payments__Mpesa__Environment=Live
Payments__Mpesa__CallbackUrlBase=https://your-api
# Repeat for each workspace that takes M-Pesa payments
Payments__Mpesa__Workspaces__<workspace-id>__ConsumerKey=<key-vault-reference>
Payments__Mpesa__Workspaces__<workspace-id>__ConsumerSecret=<key-vault-reference>
Payments__Mpesa__Workspaces__<workspace-id>__ShortCode=<paybill>
Payments__Mpesa__Workspaces__<workspace-id>__PassKey=<key-vault-reference>

# Entra ID SSO
EntraId__Enabled=false
EntraId__ClientId=<client-id>
EntraId__ClientSecret=<key-vault-reference>

# Messaging
Messaging__Transport=AzureServiceBus
Messaging__AzureServiceBus__ConnectionString=<key-vault-reference-or-app-setting>

# Redis Cache - Option 1: Access Keys (Standard)
CacheSettings__Provider=AzureManagedRedis
CacheSettings__Azure__ConnectionString=your-redis-name.redis.cache.windows.net:6380,password=PRIMARY_ACCESS_KEY,ssl=True,abortConnect=False
CacheSettings__Azure__UseEntraId=false

# Redis Cache - Option 2: Microsoft Entra ID (Passwordless / Managed Identity)
CacheSettings__Provider=AzureManagedRedis
CacheSettings__Azure__ConnectionString=your-redis-name.redis.cache.windows.net:6380,ssl=True,abortConnect=False
CacheSettings__Azure__UseEntraId=true
CacheSettings__Azure__PrincipalId=<User-Assigned-Identity-Client-ID-Or-Leave-Blank-For-System-Assigned>

Optional observability keys:

```text
APPLICATIONINSIGHTS_CONNECTION_STRING=<application-insights-connection-string>
```

or Key Vault:

```text
ApplicationInsights--ConnectionString=<application-insights-connection-string>
```

## Recommended Non-Azure Production Setup

Use this when deploying through `.github/workflows/non-azure-deploy.yml`.

Minimum API settings:

```text
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=<postgresql-connection>
JwtSettings__Secret=<strong-secret>
Passkeys__ServerDomain=<web-app-host>
Passkeys__Origins__0=https://<web-app-host>
KeyVault__Uri=
DataProtection__ApplicationName=LlanSacco
DataProtection__UseExternalKeyStore=true
DataProtection__RedisKeyRingConnectionString=<redis-connection>
DataProtection__RedisKeyRingKey=DataProtection-Keys
EmailSettings__Provider=SendGrid
EmailSettings__SendGrid__Endpoint=https://api.sendgrid.com/v3/mail/send
EmailSettings__SendGrid__ApiKey=<sendgrid-key>
EmailSettings__FromAddress=<verified-sender>
EmailSettings__DisplayName=LlanSacco
PasswordRecovery__Mode=EmailOtp
PasswordRecovery__ResetPath=/iam/reset-password
Messaging__Transport=RabbitMq
Messaging__RabbitMq__Host=<rabbitmq-host>
Messaging__RabbitMq__Username=<rabbitmq-user>
Messaging__RabbitMq__Password=<rabbitmq-password>
CacheSettings__Provider=Redis
CacheSettings__Redis__ConnectionString=<redis-connection>
```

Minimum Blazor settings:

```text
ASPNETCORE_ENVIRONMENT=Production
BackendApi__BaseUrl=https://<api-host>/
```

DigitalOcean and Heroku both expose environment variables/config vars. These are the non-Azure equivalent of App Service app settings, not a full Key Vault replacement. For stronger secret governance, use an external vault or the platform's managed secret integration when available.

For Heroku, the application reads the platform-assigned `PORT` variable automatically. Do not hardcode `ASPNETCORE_URLS` to a fixed port unless the host supports that port.

For non-Azure production profile images and Data Protection keys, avoid ephemeral local filesystems. Use Redis for Data Protection key-ring persistence, and use an implemented durable provider or add the required provider before certification:

- S3-compatible object storage for profile images.
- Durable private volume for profile images only when the host documents persistence, backup, and restore ownership.

See [Non-Azure Deployment Configuration](non-azure-deployment.md).

## Azure RBAC Checklist

Grant these roles before testing Azure-backed local development or App Service deployment:

- Developer user or App Service managed identity: `Storage Blob Data Contributor` on the storage account or required containers.
- Developer user or App Service managed identity: `Key Vault Crypto User` on the Data Protection key.
- Developer user who creates keys: `Key Vault Crypto Officer` or `Key Vault Administrator`.
- App Service: system-assigned managed identity enabled.
- Developer user or App Service managed identity (when UseEntraId=true): `Redis Data Contributor` (or `Redis Data Owner`) role on the Azure Cache for Redis instance.

## Current Configuration Review Rules

When checking screenshots or app settings, verify:

- Mode/provider/transport settings use supported values exactly: `DataProtection__KeyEncryptionMode` = `Auto`, `KeyVault`, `Certificate`, or `None`; `ProfileImageStorage__Provider` = `Local` or `AzureBlob`; `Messaging__Transport` = `RabbitMq` or `AzureServiceBus`; `CacheSettings__Provider` = `Auto`, `Memory`, `Redis`, or `AzureManagedRedis`.
- `DataProtection__BlobKeyUri` points to the `dataprotection-keys` container and a blob name such as `keyring.xml`.
- `DataProtection__RedisKeyRingConnectionString` is set for non-Azure production hosts that use Redis for Data Protection key persistence.
- `DataProtection__ApplicationName` is identical across every instance and deployment slot and remains unchanged after protected data is issued.
- `DataProtection__KeyEncryptionMode` is `KeyVault` or `Auto` for Azure.
- `DataProtection__KeyVaultKeyIdentifier` points to a Key Vault key version, not a secret or certificate.
- `DataProtection__CertificateThumbprint` is empty unless deliberately using certificate mode.
- `ProfileImageStorage__Provider` is `AzureBlob` when testing Azure profile image uploads.
- `ProfileImageStorage__Provider` is not `Local` for non-Azure production unless the host provides a durable private volume and backup plan.
- `ConnectionStrings--DefaultConnection` exists in Key Vault or `ConnectionStrings__DefaultConnection` exists in App Service.
- Cache settings: If `CacheSettings:Azure:UseEntraId` is `true`, ensure the API connection string does not contain a password and has RESP3 enabled. For a user-assigned managed identity, `CacheSettings:Azure:PrincipalId` must contain its client ID.
- `JwtSettings--Secret` or `JwtSettings--SecretKey` exists in Key Vault.
- `EmailSettings:Provider` is `LocalMailpit` only in Development, `SendGrid` in Production, and `EmailSettings:FromAddress` is a verified sender/domain with the selected provider.
- Use `OutputCache` for API response caching. Do not add legacy `ResponseCaching` unless a future requirement specifically needs HTTP header/proxy cache semantics.
- `Microsoft.OpenApi` is pinned directly to a non-vulnerable compatible 2.x version because the ASP.NET OpenAPI source generator is not yet compatible with the 3.x package line.
- `Microsoft.AspNetCore.WebUtilities` and `System.Formats.Cbor` are pinned directly to patched versions in the projects that pull them in transitively (SharedKernel and Infrastructure). Remove each pin once its parent package depends on a patched version.

## CI/CD Pipeline and Deployments

LlanSacco includes a manually dispatched CI/CD pipeline in `.github/workflows/deploy-azure.yml` that handles compiling, testing, migrating Azure Database for PostgreSQL Flexible Server, and deploying the backend API and frontend Blazor UI to the explicitly selected target. Pushes and pull-request merges run CI only; they do not migrate or deploy Azure resources.

### Deployment Prerequisites

1. Configure the `production` GitHub environment and Microsoft Entra OIDC federation.
2. Grant the GitHub deployment identity rights to manage firewall rules on the PostgreSQL Flexible Server, and create a database role able to run migrations.
3. Add the required Azure resource-name variables and the `AZURE_POSTGRES_CONNECTION_STRING` secret.
4. Keep the App Service managed identities configured separately for runtime Azure access.

Follow [Azure CI/CD Configuration](azure-cicd-configuration.md) for the complete portal, GitHub, PostgreSQL, RBAC, networking, and troubleshooting steps.

## Troubleshooting

- If sign-in shows “The identity service is unavailable,” first confirm the API is running and the UI `BackendApi:BaseUrl` points at the API URL.
- If the first sign-in click fails after starting from Visual Studio but the second succeeds, check whether the API was still warming up. The UI retries transport-level API failures using `BackendApi:TransientRetryCount` and `BackendApi:TransientRetryDelayMilliseconds`; backend logs should still be reviewed if retries are frequent.
- If sign-in fails with a Data Protection `403`, the identity used by the app lacks `Storage Blob Data Contributor` for the key-ring blob/container.
- If Data Protection fails with Key Vault authorization errors, the identity lacks `Key Vault Crypto User` for the key.
- If profile upload succeeds visually but no blob appears, confirm the backend response succeeded, `ProfileImageStorage:Provider=AzureBlob`, and the current user has completed required MFA enrollment.
- If old package errors mention `FluentEmail.MailKit`, clean stale build output and rebuild; source code should no longer reference FluentEmail.
- If migration bundles report `DefaultAzureCredential failed`, GitHub OIDC is missing or its federated subject does not match the `production` environment. App Service managed identity is not available to a GitHub-hosted runner.

## Remediation Deployment Gate

Deployment and provisioning workflows are manual-only and require the repository variable `LLANSACCO_DEPLOYMENT_ENABLED=true`. Container image publishing additionally requires manual dispatch with publish_images and `LLANSACCO_PUBLISH_ENABLED=true`. Leave both unset during source import. Do not enable them until the LlanSacco target resources, OIDC identity, environment controls, and rollback procedure are verified. CI and local verification use `scripts/verify-baseline.ps1`; no application host is started by this script.

Initial import moves non-empty development passwords, provider keys, license keys, and connection strings into the API user-secrets store. New developers must populate these locally; committed Development settings retain empty fields. Existing user-secret overrides are preserved.
