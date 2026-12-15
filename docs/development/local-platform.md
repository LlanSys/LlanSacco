# Local Platform

LlanSacco runs application code from Visual Studio and runs replaceable infrastructure dependencies in Docker. This preserves normal .NET debugging while making a new developer machine reproducible.

Docker Desktop groups these services under the Compose project name `cg-llansacco`. The `cg-` prefix identifies the row as a container group rather than an individual service.

Data volumes retain stable `llansacco_*` names independently of the group label. The setup script creates missing volumes and reuses existing ones, allowing container-group renames and container recreation without abandoning local data.

## Runtime Boundary

Run from Visual Studio:

- `LS.Api`
- `LS.UI.Blazor`
- EF Core migrations and application debugging

Run in Docker:

- RabbitMQ for local MassTransit messaging
- Redis for distributed cache and HybridCache L2
- Mailpit for safe local email capture
- Seq when a locally installed Seq instance is not already available
- Azurite for local Azure Blob-compatible profile-image storage
- PostgreSQL 17 (core service, always started) on host port 5436, database `llansacco`
- API and Blazor app containers when testing local deployability instead of Visual Studio debugging

Azure Service Bus is an Azure-managed service and does not run in Docker. The same MassTransit consumers use RabbitMQ locally and Azure Service Bus in Azure by changing `Messaging:Transport` and its provider settings.

## First-Time Setup

Docker Desktop must be running. From the repository root:

```powershell
./scripts/setup-local-platform.ps1
```

The script:

1. Generates random local-only RabbitMQ, Redis, PostgreSQL (`POSTGRES_PASSWORD`; user `POSTGRES_USER`, default `lsdev`), and Azurite credentials in ignored `ops/local/.env`.
2. Writes matching RabbitMQ, Redis, and Mailpit provider values to API user-secrets, and sets `ConnectionStrings:DefaultConnection` to `Host=localhost;Port=5436;Database=llansacco;Username=...;Password=...`.
3. Pulls and starts PostgreSQL, RabbitMQ, Redis, Mailpit, and Azurite.
4. Waits for container health checks.

Run the script from the repository root, the folder containing `LlanSacco.sln`, `AGENTS.md`, and the `scripts` folder:

```powershell
cd path\to\LlanSacco
./scripts/setup-local-platform.ps1
```

It is a repository script, not a globally installed PowerShell command. You may invoke it from another folder only by supplying its full path.

Optional profiles:

```powershell
# Add Seq when port 5343 is not already used by a local Seq installation.
./scripts/setup-local-platform.ps1 -IncludeSeq
```

PostgreSQL is a core service and always starts; there is no separate database switch. pgAdmin or any PostgreSQL client can connect to `localhost:5436`.

The setup script is idempotent and can be run whenever Docker services or local user-secrets need to be aligned. It creates credentials only when the ignored `ops/local/.env` file does not exist; later runs reuse those credentials and safely reconcile containers. It is not required before every Visual Studio launch when the containers are already running and the secrets have not changed.

The standard Visual Studio setup selects `ProfileImageStorage:Provider=Azurite`, uses the separate `ProfileImageStorage:Azurite` section with `UseDevelopmentStorage=true`, and targets the private `profile-images` container. The containerized app profile uses the randomly generated `AZURITE_ACCOUNT_NAME` and `AZURITE_ACCOUNT_KEY` values from ignored `ops/local/.env`; no shared emulator key is committed. Filesystem storage remains available as an explicit fallback by selecting `Provider=Local`. The `ProfileImageStorage:AzureBlob` section remains independent and preserved for Azure production.

## Local App Deployment

Use this when you want the local machine to behave like a small deployment target: Docker builds the API and Blazor images, starts them with the same infrastructure dependencies, and injects configuration through environment variables instead of `dotnet user-secrets`.

From the repository root:

```powershell
./scripts/setup-local-app-deployment.ps1
```

The app containers (API on 8090, Blazor on 8091) connect to the Compose PostgreSQL service at `Host=postgres;Port=5432`, database `llansacco`, using the `POSTGRES_USER`/`POSTGRES_PASSWORD` values in ignored `ops/local/.env`.

The PostgreSQL password is not the LlanSacco sign-in password. The development admin user is seeded from `DevelopmentSeed:AdminEmail` and `DevelopmentSeed:AdminPassword`; by default that is `sysadmin@llansacco.local` / `Admin@12345`.

The app deployment overlay:

- Builds `LS.Api` from `ops/docker/api.Dockerfile`.
- Builds `LS.UI.Blazor` from `ops/docker/blazor.Dockerfile`.
- Uses RabbitMQ, Redis, Mailpit, and Azurite through Docker service names.
- Sets `DevelopmentSeed:ResetExistingAdminPassword=true` for app containers so stale local Identity password hashes and lockouts can be recovered predictably during Docker smoke tests. The reset uses `APP_DEV_ADMIN_PASSWORD` from `ops/local/.env` (generated by `scripts/setup-local-app-deployment.ps1` when missing), passed as `DevelopmentSeed:AdminPassword`; in Docker the admin signs in with that password, not `Admin@12345`.
- Points the API container's Serilog Seq sink at `http://seq:80` (the Compose service). Seq runs only with the `observability` profile and needs `SEQ_PASSWORD` in `ops/local/.env` for its first-run admin password; `scripts/setup-local-platform.ps1` generates it when missing. Compose interpolates every service, so the value must exist even when Seq is not started.
- Stores ASP.NET Core Data Protection keys in Redis using `DataProtection:KeyEncryptionMode=None` for local-only development.
- Keeps Azure Blob, Key Vault, Service Bus, and provider production settings untouched.

If the local Redis volume/key ring is deleted after an authenticator app has been enrolled, previously encrypted TOTP secrets cannot be decrypted. The API treats this as a stale local security artifact: it logs the key-ring failure, disables the stale authenticator enrollment, and asks the user to sign in again and set up the authenticator app. This does not change Visual Studio or cloud behavior; it only protects the local app-deployment flow from exposing Data Protection internals.

If an authenticator enrollment is reset this way, delete the old LlanSacco account entry from Microsoft Authenticator/Google Authenticator/1Password and scan the new QR code. Old 6-digit codes are tied to the old secret and will remain invalid.

Local Identity lockout is enabled to match production behavior. Five failed password attempts lock the account for five minutes. During local testing, wait for the lockout window to expire or reset the local user row intentionally in the development database; do not keep retrying because each failed password attempt increments the Identity lockout counter.

Default app endpoints:

| App | Endpoint |
| --- | --- |
| API | `http://localhost:8090` |
| Scalar | `http://localhost:8090/scalar/v1` |
| Blazor UI | `http://llansacco.localhost:8091` (plain `http://localhost:8091` also works, without passkeys) |

The full app deployment is for deployability confidence and local smoke tests. For day-to-day breakpoint debugging, continue running API and Blazor from Visual Studio while keeping the infrastructure containers running.

## Local Endpoints

| Service | Endpoint | Purpose |
| --- | --- | --- |
| RabbitMQ | `localhost:5673` | AMQP transport |
| RabbitMQ Management | `http://localhost:15673` | Exchanges, queues, consumers, and message rates |
| Redis | `localhost:6381` | HybridCache distributed layer; avoids common existing port `6379` |
| Mailpit | `http://localhost:8036` | Captured email UI |
| Mailpit SMTP | `localhost:1026` | Local-only capture relay used by `EmailSettings:Provider=LocalMailpit` |
| Seq | `http://localhost:5343` | Structured logs, optional profile |
| Grafana | `http://localhost:3010` | Error-queue alerts, `observability` profile; sign in as `admin` / `GRAFANA_ADMIN_PASSWORD` |
| Prometheus | `http://localhost:9190` | RabbitMQ queue metrics for Grafana, `observability` profile |
| Azurite Blob | `http://localhost:10010` | Storage emulator, optional profile |
| PostgreSQL 17 | `localhost:5436` | Database `llansacco`, core service |
| Containerized API | `http://localhost:8090` | Optional local deployment profile |
| Containerized Blazor | `http://llansacco.localhost:8091` | Optional local deployment profile |

### A web host name for LlanSacco

LlanSacco's local web app has its own host name under `.localhost`: `llansacco.localhost`. `APP_WEB_HOST` in `ops/local/.env` holds it, and the Compose file uses it as the default. `scripts/setup-local-app-deployment.ps1` writes it when the value is missing. Open the web app at `http://llansacco.localhost:<web port>`. Browsers resolve every `*.localhost` name to this machine and treat it as a secure context, so no hosts-file change is needed. Set `APP_WEB_HOST` yourself only to choose a different name.

- **Passkeys:** a passkey belongs to a domain, not a port. On plain `localhost`, every local application (StarterTemplate, LlanEd, LlanPharm, LlanSacco) shares one domain, so each one offers the others' passkeys and refuses those it has never seen. On `llansacco.localhost`, LlanSacco's passkey domain (`Passkeys:ServerDomain`) is that name, and only its own passkeys appear.
- **Tenant UI addresses** for local testing go under the same host, such as `alder.llansacco.localhost`. They share LlanSacco's passkey domain, but passkeys are accepted there only when `Passkeys:Origins` also lists that address's origin: add it as `Passkeys__Origins__1` in `ops/local/docker-compose.apps.yml`, for example `http://alder.llansacco.localhost:8091`. A plain `alder.localhost` address still routes, but it cannot use passkeys.
- **Cookies** are kept separate in the same way.
- **The API stays on `localhost`.**
- **Plain `localhost` still works** for password sign-in, but don't use it for passkeys.
- **Moving an existing checkout:** the Compose default already uses `llansacco.localhost`, so the next stack refresh (or `scripts/setup-local-app-deployment.ps1`) moves the app. Remove the old `localhost` passkeys from your device (Windows: Settings > Accounts > Passkeys, or the browser's password manager), because browsers offer them to every local application. Sign in at the new address and register a new passkey from the Security page. Your old passkeys stay on your account, marked as not usable at this address; remove them with Remove (see below).
- **Removing old passkeys:** each new passkey records the domain it was registered for (`Passkeys:ServerDomain` at the time). The Security page shows that domain and marks passkeys registered for another domain, or before the domain was recorded, as not usable at this address. Remove deletes one of your own passkeys from your account (an audited soft delete). It doesn't remove the passkey from your device; do that in the device or browser settings.
- **Outside local development** there is no default: `Passkeys:ServerDomain` (the web app's host name) and `Passkeys:Origins` (its HTTPS origins) must be set, or the API refuses to start.

### Microsoft and Google sign-in locally

Both are off by default. To try them, set these in the ignored `ops/local/.env` and refresh the stack (`scripts/refresh-local-stack.ps1`):

- Microsoft: `APP_ENTRA_SSO_ENABLED=true`, `APP_ENTRA_SSO_CLIENT_ID`, `APP_ENTRA_SSO_CLIENT_SECRET`. Register a **multi-tenant** Entra app ("Accounts in any organizational directory") with the web redirect URIs `http://localhost:8090/signin-oidc` and `http://localhost:8090/api/v1/iam/auth/sso/bind/consent` (or your API port), and the optional ID-token claim `xms_edov`.
- Google: `APP_GOOGLE_SSO_ENABLED=true`, `APP_GOOGLE_SSO_CLIENT_ID`, `APP_GOOGLE_SSO_CLIENT_SECRET`, with the redirect URI `http://localhost:8090/signin-google`.

Give LlanSacco its own app registration and Google client. The API stays on `localhost`, because both providers accept plain-HTTP callbacks only there. The web app opens the sign-in on `ExternalSignIn:PublicApiOrigin` (`http://localhost:<API port>`) and comes back to `/iam/sso-callback` on `llansacco.localhost` or plain `localhost`.

Sign-in only works from a directory bound to the workspace (Admin Center > Sign-In Directories). To bind your own test directory, temporarily set `APP_REQUIRE_SIGN_IN_DIRECTORY_BINDING=false`, create a link on that page, open it and sign in, then set it back.

Existing users connect a provider from Security > Connected Sign-In after confirming their password. An invited administrator can accept the activation link with Microsoft or Google instead of setting a password, if the provider proves the invited email. Nothing links accounts by email.

## RabbitMQ Error Queues

When a consumer fails a message on every retry (`MessageRetryPolicy`), MassTransit moves it to `<queue>_error`. A message there needs a person; nothing replays it automatically.

- **Alerting.** With the `observability` profile, Prometheus collects RabbitMQ per-queue counts (`/metrics/detailed?family=queue_coarse_metrics`), and Grafana evaluates the provisioned rule *RabbitMQ error queue has messages* (folder *LlanSacco*). Any `*_error` queue with a message for 1 minute emails `GRAFANA_ALERT_EMAIL` (default `ops@llansacco.local`), which arrives in Mailpit locally. The configuration lives in `ops/local/monitoring/`.
- **Inspect.** RabbitMQ Management → *Queues and Streams* → filter `_error` → open the queue → *Get messages*. The `MT-Fault-*` headers hold the exception.
- **Replay.** Fix the cause, then on the error queue page use *Move messages* (shovel plugins, enabled in `ops/local/rabbitmq/enabled_plugins`) with the source queue name as the destination.
- **Production.** Keep the same rule wherever RabbitMQ runs: alert on any `*_error` queue holding messages, and never give `_error` queues a message TTL or length limit, which would silently drop failed messages. Managed brokers (CloudAMQP, Amazon MQ) can use their own queue alarms instead.

## Operations

```powershell
# Inspect service state.
docker compose --env-file ops/local/.env -f ops/local/docker-compose.yml ps

# Stop containers while preserving data volumes.
./scripts/stop-local-platform.ps1

# Include the same optional profiles that were started.
./scripts/stop-local-platform.ps1 -IncludeSeq

# Restart the core platform.
docker compose --env-file ops/local/.env -f ops/local/docker-compose.yml up -d --wait

# Restart the deployable app profile.
docker compose --env-file ops/local/.env -f ops/local/docker-compose.yml -f ops/local/docker-compose.apps.yml --profile apps up -d --wait
```

The repository stop script deliberately exposes no volume-deletion option. It cannot prevent a developer from invoking Docker directly, so do not run `docker compose down -v` unless local RabbitMQ, Redis, PostgreSQL, Seq, and Azurite data should be permanently deleted.

## Messaging Licence Decision

LlanSacco pins MassTransit `8.5.12`, matching StarterTemplate. It targets .NET 10 and is published under Apache-2.0. MassTransit v9 is a commercial release: without a licence key the bus refuses to start, which stops the API at boot. Revisit this only as a deliberate purchase decision.

Version 8 supports one default scoped bus outbox, so each bounded context stages its messages through its own `EntityFrameworkScopedBusContext` (see `ContextEventPublisher`). Every outbox delivery worker shares one wake-up notifier (`OutboxDeliveryNotification`), because the default notifier only wakes one worker.

## Startup Check

### Keeping the local database current

The API does not apply migrations on startup. After pulling changes that add migrations, update the local database:

```powershell
./scripts/update-local-database.ps1 -LocalCompose          # report pending migrations for the ops/local stack
./scripts/update-local-database.ps1 -LocalCompose -Apply   # apply them, context by context
```

Without `-LocalCompose` the tool reads the API's user secrets and environment (or `LS_DATABASE_CONNECTION`). It walks every context in `ops/migrations/contexts.txt` in order. It refuses remote servers and system databases, a missing database, histories containing migrations this checkout does not know or skipping one, and models that differ from their snapshots. A stale database is how the menus once showed only Control Panel: the #23 menu-permission migration had not been applied.

`scripts/test-app-startup.ps1` builds the API, applies every migration in `ops/migrations/contexts.txt`, starts the API with RabbitMQ messaging and background jobs enabled, and requires `/health` and `/health/ready` to return 200. CI runs it as the required `Baseline / Startup` job against real PostgreSQL 17, RabbitMQ and Redis containers. Locally, pass a PostgreSQL connection string with `-ConnectionString`.

## RabbitMQ Outbox Certification

Run the real RabbitMQ round-trip test from the repository root:

```powershell
./scripts/test-local-messaging.ps1
```

Use `./scripts/test-local-messaging.ps1 -SkipStart` when the `cg-llansacco` Compose group is already running. The script reads credentials from the ignored local environment file without printing them, detects the published RabbitMQ port, and runs the `ExternalRabbitMq` integration test. The test performs these steps.

1. Starts MassTransit against the Docker RabbitMQ broker.
2. Publishes a uniquely identified event through the EF Core bus outbox.
3. Commits the SQLite transaction containing the outbox record.
4. Waits for MassTransit's outbox delivery service to publish the event.
5. Verifies a real RabbitMQ consumer receives the same event.
6. Verifies the EF outbox record is drained.

The ordinary integration suite skips this external test when Docker credentials are unavailable. This keeps CI deterministic while the dedicated script certifies the complete local transport path.

## Azure Deployment Dispatch

The Azure deployment workflow remains committed but is manual-only. Normal backend, frontend, mobile, full-solution, and architecture CI remain independent of Azure deployment.

1. Open **Actions > Deploy to Azure > Run workflow**.
2. Select `app-service`, `aca-acr`, or `aca-ghcr` for `deployment_target`.
3. Confirm the selected target's OIDC variables, SQL connection secret, managed identities, and production environment approval are ready before dispatching.

Pushes and pull-request merges must not create migration bundles, run Azure migrations, or deploy resources.

## Provider Mapping

| Concern | Local | Azure production |
| --- | --- | --- |
| Messaging | RabbitMQ | Azure Service Bus |
| Distributed cache | Redis container | Azure Managed Redis using managed identity |
| Database | PostgreSQL 17 container | Azure Database for PostgreSQL Flexible Server |
| Email | Mailpit | Approved email API provider, currently `SendGrid` |
| Logs | Seq | Azure Monitor/Application Insights, optionally Seq |
| Profile images | Local filesystem or Azurite | Private Azure Blob Storage |
| Data Protection | Local key ring | Azure Blob key ring encrypted by Key Vault |

The Azure OIDC workflow, migration bundles, App Service deployment jobs, managed-identity configuration, and Key Vault/Blob settings remain in the repository. Local configuration overrides them through `appsettings.Development.json` and user-secrets; it does not replace them.

Development explicitly disables external Data Protection key storage and selects the local Mailpit email provider. Existing Azure Blob/Key Vault URIs and production email provider secrets can remain configured without being contacted by the local runtime.

## Messaging License Decision

LlanSacco pins MassTransit `8.5.10`, which targets .NET 10 and is published under Apache-2.0. MassTransit v9 is a commercial release and is not used by the reusable template. Revisit this decision deliberately if a future application purchases MassTransit v9 support and features.

## Local port allocation

Ported from StarterTemplate (#28–#30). Every local host port is now a `*_HOST_PORT` value in `ops/local/.env`, with LlanSacco's existing ports as the Compose defaults (PostgreSQL 5436, RabbitMQ 5673/15673, Redis 6381, Mailpit 1026/8036, Seq 5343, Azurite 10010–10012, Docker apps 8090/8091). `scripts/setup-local-platform.ps1` runs `scripts/allocate-local-ports.ps1` first, which records LlanSacco's ports in the per-user registry shared with StarterTemplate and its clones (`%LOCALAPPDATA%\StarterTemplate\port-allocations.json`, or `$env:ST_PORT_REGISTRY`), so applications on one machine never claim each other's ports.

- When the current ports are free (other registered applications, other repositories' Docker containers and Compose services, and listening ports are checked), they are registered unchanged.
- When another application holds them, the script allocates the first free block in the template's slot layout and writes it to `ops/local/.env`, both `launchSettings.json` files and the `localhost:<port>` URLs in the API and Blazor `appsettings*.json`. Rerun `setup-local-platform.ps1` afterwards so user-secrets use the new ports, and recreate the containers.
- Containers started from another checkout of LlanSacco count as another application. Run local setup from the checkout that owns the stack.
- `allocate-local-ports.ps1 -WhatIf` previews; `-Force` allocates a new block.
## Git hooks and automatic local stack refresh

Ported from StarterTemplate (#31, #35). The first local `dotnet build` or `dotnet restore` installs the committed Husky.Net hooks: `Directory.Build.targets` runs `dotnet tool restore` and `dotnet husky install` while `.husky/_/husky.sh` is missing. It is skipped when `HUSKY=0` or `CI` is set and when there is no `.git` (Docker builds). To install them without building, run `dotnet tool restore` and `dotnet husky install`.

The `post-merge`, `post-rewrite` (rebase) and `post-checkout` (branch switch) hooks run `scripts/refresh-local-stack.ps1` through `.husky/refresh-local-stack`. When the local Docker stack is running, the PostgreSQL container gets pending migrations (`update-local-database.ps1 -LocalCompose -Apply`) and existing API and Blazor containers are rebuilt from the new checkout. Nothing that was stopped is started. A failure is reported but never fails the Git operation. It needs PowerShell 7 (`pwsh`). Set `SKIP_LOCAL_STACK_REFRESH=1` to skip it, for example during a long rebase, and run the script by hand afterwards.
