# Deployment Options

This document explains the supported deployment paths for LlanSacco and cloned products. It keeps Azure-ready work intact while allowing local-first and non-Azure deployment when Azure credits or subscriptions are unavailable.

## Principles

- Deployment target is a CI/CD and environment choice, not an application feature flag.
- Runtime providers are selected through typed configuration: messaging transport, cache provider, storage provider, email provider, and payment provider.
- Azure configuration stays committed and documented even when Azure deployment is disabled.
- Local development uses Visual Studio for app hosts and Docker Compose for replaceable infrastructure.
- Production deployments should build immutable artifacts, run migrations as a release step, and smoke-test the deployed application.
- Deployment stamp strategy is defined in [SaaS Multitenancy Strategy](../architecture/saas-multitenancy-strategy.md). Deployment target chooses the host; the stamp model chooses the tenant isolation and configuration boundary.

## Supported Deployment Models

| Model | Flow | Status | Best Use |
| --- | --- | --- | --- |
| Azure DevOps to Azure Container Apps | Visual Studio -> Azure Repos -> Azure Pipelines -> Docker image -> ACR or Docker Hub -> Azure Container Apps | Planned | Azure-first clients who standardize on Azure DevOps |
| GitHub Actions to Azure Container Apps or App Service | Visual Studio -> GitHub -> GitHub Actions -> Docker image or app artifact -> ACR/GHCR/Docker Hub -> Azure | Wired; manually dispatch `deploy-azure.yml` and select the target | Recommended Azure path once subscription is active |
| GitHub Actions to non-Azure container host | Visual Studio -> GitHub -> GitHub Actions -> Docker image -> GHCR/Heroku Registry -> Heroku, DigitalOcean, or VPS | Wired for manual deployment certification | When Azure is unavailable or a client chooses another host |
| Local Docker deployment | Visual Studio or CLI -> local Docker image -> local Docker Compose runtime | Planned | Local demos, smoke testing, and offline proof-of-concept work |

## Current Recommendation

Use this sequence until Azure credits or a paid subscription are available:

1. Keep Azure deployment workflows and settings in the repository.
2. Do not dispatch the Azure deployment workflow until the chosen Azure target is ready.
3. Run the app from Visual Studio with local Docker infrastructure.
4. Use the provider-neutral container publish workflow to build/lint API/UI images and push them to GHCR when publishing is enabled.
5. Add a local app-compose profile only after the Dockerfiles have passed CI and local smoke.
6. Use the non-Azure workflow when we choose DigitalOcean, Heroku, or a generic Docker host to certify.

This lets us keep moving without throwing away the Azure production path.

## Azure Paths

### Azure DevOps To Azure Container Apps

This path is viable when a client uses Azure Repos and Azure Pipelines.

Required pieces:

- Azure Container Registry or Docker Hub/GHCR credentials.
- Azure Container Apps environment.
- Azure Database for PostgreSQL Flexible Server.
- Azure Key Vault.
- Azure Blob Storage.
- Azure Service Bus for production messaging, or RabbitMQ if the client deliberately hosts RabbitMQ.
- Azure Redis or another distributed cache.
- Pipeline service connection or workload identity.

Use this model for enterprise Azure clients who want all governance inside Azure DevOps.

### GitHub Actions To Azure

This is the current preferred Azure path for this repository.

The existing deployment workflow is intentionally manual-only:

- Use **Actions > Deploy to Azure > Run workflow**.
- Select `app-service`, `aca-acr`, or `aca-ghcr` for `deployment_target`.
- The selected input is the only deployment-target decision. A push or pull-request merge runs CI only and never migrates or deploys Azure resources.

This workflow should remain in the repo even while Azure is unavailable. It can be deliberately dispatched once the selected target's subscription, cost setup, permissions, and configuration are ready.

#### Container Apps Provisioning Rule

`Provision Azure Infrastructure` creates the Container Apps Environment, registry, identity boundaries, and the initial public bootstrap revisions. It has a `manage_container_apps` input:

- Select `true` only for the first Container Apps provisioning run or an intentional bootstrap-revision repair.
- Select `false` for later infrastructure-only runs. This preserves the API and UI revisions, images, and registry configuration last applied by `Deploy to Azure`.

If an existing Container App has reached Azure's terminal `Failed` provisioning state, ARM cannot read it to update it. The workflow therefore has a second, intentionally separate `recreate_failed_container_apps` input:

- Select both `manage_container_apps=true` and `recreate_failed_container_apps=true` only to recover a terminally failed bootstrap app.
- The workflow deletes only `${resourcePrefix}-api` and `${resourcePrefix}-ui` when Azure reports their state as exactly `Failed`; it refuses to delete a healthy or unknown-state app.
- This removes Container App revision history for those two compute resources only. It does not delete the Container Apps Environment, registry, SQL database, Key Vault, Storage account, Service Bus, or Redis.
- Immediately run `Deploy to Azure` after a successful repair so the temporary public bootstrap images are replaced by the production API and UI images.

The deployment workflow, not the provisioning workflow, owns the production application image and its GHCR or ACR registry credentials. This prevents an infrastructure refresh from sending traffic back to a placeholder image.

### Isolated Stamp Provisioning

`Provision Isolated Stamp` (`.github/workflows/provision-isolated-stamp.yml`) is dispatched by the control plane when KYC is approved for a tenant on an isolated stamp. It is not meant to be run by hand: the control plane accepts a result only for the attempt it dispatched. It validates its inputs, deploys `ops/azure/stamp-isolated/main.bicep` (PostgreSQL), and reports success or failure to `POST /api/v1/control-plane/provisioning/{tenantId}/attempts/{operationId}` with a GitHub OIDC token (`scripts/report-stamp-provisioning.ps1`). See [SaaS multitenancy strategy](../architecture/saas-multitenancy-strategy.md#automated-isolated-stamp-provisioning) for the trust model.

GitHub settings (the job runs in the `azure-prod` environment):

| Kind | Name | Purpose |
|---|---|---|
| Variable | `LLANSACCO_DEPLOYMENT_ENABLED` | Must be `true`, or the job is skipped and the attempt times out. |
| Variable | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | Azure OIDC sign-in for the provisioning service principal. |
| Variable | `AZURE_REGION` | Stamp region. Defaults to `eastus`. |
| Variable | `AZURE_POSTGRES_ADMIN_LOGIN` | PostgreSQL administrator login. Defaults to `lsadmin`. |
| Variable | `AZURE_PROVISIONER_OBJECT_ID` | Object ID of the provisioning service principal. It is granted Key Vault Secrets User on the new stamp Key Vault so the workflow can read the connection string it reports. |
| Variable | `PROVISIONING_CALLBACK_ORIGIN` | HTTPS origin of the central control-plane API, for example `https://api.example.com`. |
| Variable | `PROVISIONING_CALLBACK_AUDIENCE` | Optional. OIDC audience; defaults to `urn:llansacco:provisioning` and must match the API setting. |
| Secret | `AZURE_POSTGRES_ADMIN_PASSWORD` | PostgreSQL administrator password. Replaces `AZURE_SQL_ADMIN_PASSWORD` for this workflow. |

The provisioning service principal also needs rights to create the resource group and deploy into it (for example Contributor and User Access Administrator, or Owner, on the subscription), because the template creates role assignments.

Control-plane API configuration:

| Setting | Value |
|---|---|
| `ControlPlane:GitHub:Pat`, `ControlPlane:GitHub:RepoOwner`, `ControlPlane:GitHub:RepoName` | Token and repository used to dispatch the workflow. The token needs Actions write on the repository. |
| `ControlPlane:GitHub:Ref` | Optional dispatch ref. Defaults to `main`; must match `ControlPlane:Provisioning:Authentication:Ref`. |
| `ControlPlane:Provisioning:Enabled` | `true` on the central control plane to run `ProvisioningTimeoutWorker`. |
| `ControlPlane:Provisioning:Authentication:Enabled` | `true` to accept provisioning results. |
| `ControlPlane:Provisioning:Authentication:Repository` | `owner/repo`, exactly as GitHub reports it. |
| `ControlPlane:Provisioning:Authentication:RepositoryId` | The immutable numeric repository ID (`gh api repos/OWNER/REPO --jq .id`). |
| `ControlPlane:Provisioning:Authentication:Subject` | `repo:OWNER/REPO:environment:azure-prod`. |
| `ControlPlane:Provisioning:Authentication:Ref` | Defaults to `refs/heads/main`. |
| `ControlPlane:Provisioning:Authentication:Audience` | Defaults to `urn:llansacco:provisioning`. |

## Non-Azure Container Hosts

### DigitalOcean

DigitalOcean App Platform can deploy applications from container images and supports DigitalOcean Container Registry, Docker Hub, and GitHub Container Registry. Its container-image path is a good fit if we want a managed host without Azure. DigitalOcean also supports Docker-based VPS deployments through Droplets when we want more control.

Important fit notes:

- Prefer Linux AMD64 container images.
- Use App Platform environment variables for configuration.
- Use managed PostgreSQL and Redis. LlanSacco uses PostgreSQL as its only database provider.
- Use RabbitMQ if the app needs the same broker model outside Azure.

Reference: [DigitalOcean App Platform container image deployment](https://docs.digitalocean.com/products/app-platform/how-to/deploy-from-container-images/).

### Heroku

Heroku supports container deployment through Heroku Container Registry and Runtime. It is useful for smaller demos or simple production workloads, but it has platform constraints that matter for this template.

Important fit notes:

- The app must listen on Heroku's assigned `$PORT`.
- Dyno filesystem is ephemeral, so profile images and Data Protection keys must use external storage.
- Containers should be built for `linux/amd64`.
- Heroku recommends buildpacks unless a custom Docker image is specifically needed.
- Use a PostgreSQL database reachable from the dyno; LlanSacco uses PostgreSQL as its only database provider.

Reference: [Heroku Container Registry and Runtime](https://devcenter.heroku.com/articles/container-registry-and-runtime).

Detailed setup for DigitalOcean, Heroku, and generic Docker hosts lives in [Non-Azure Deployment Configuration](non-azure-deployment.md).

### VPS Or Generic Docker Host

This path is:

```text
Visual Studio -> GitHub -> GitHub Actions -> Docker image -> GHCR/Docker Hub -> VPS Docker Compose
```

It is the most flexible non-Azure option. It also requires the most operational ownership:

- TLS and reverse proxy.
- Backups.
- OS patching.
- Container restarts and monitoring.
- Secret storage.
- Database operations.
- RabbitMQ and Redis operations.

This is acceptable for learning and some client budgets, but it is less managed than Azure, DigitalOcean App Platform, or Heroku.

## Local Docker Deployment

Local Docker deployment is different from the current local platform.

Current local platform:

- Runs infrastructure only: RabbitMQ, Redis, Mailpit, Azurite, PostgreSQL 17, optional Seq.
- Runs `LS.Api` and `LS.UI.Blazor` from Visual Studio.

Future local app deployment:

- Builds API/UI Docker images.
- Runs API/UI plus infrastructure through Compose.
- Uses the same local secrets and `.env` conventions.

This is useful for demoing a deployable system locally, but Visual Studio remains the preferred development/debugging path.

## Switching Rules

Use configuration for runtime providers:

| Concern | Local default | Azure default | Non-Azure default |
| --- | --- | --- | --- |
| Messaging | RabbitMQ | Azure Service Bus | RabbitMQ |
| Cache | Redis container | Azure Redis | Redis |
| Email | Mailpit | Approved email API provider | Approved email API provider |
| Profile images | Azurite or local filesystem | Private Azure Blob | S3-compatible storage or private volume |
| Data Protection | Local key ring | Azure Blob plus Key Vault | Redis or shared file share |
| Database | PostgreSQL 17 container | Azure Database for PostgreSQL Flexible Server | PostgreSQL host |

Use CI/CD variables for deployment target:

```text
DEPLOY_TARGET=none
DEPLOY_TARGET=azure-app-service
DEPLOY_TARGET=azure-container-apps
DEPLOY_TARGET=digitalocean-app-platform
DEPLOY_TARGET=heroku-container
DEPLOY_TARGET=generic-docker
```

Do not use application feature flags to choose deployment platform. Feature flags control product behavior at runtime. Deployment variables control where CI/CD sends artifacts.

## Messaging Decision

RabbitMQ is the correct local and non-Azure transport for now. Azure Service Bus remains the Azure production transport. The same MassTransit consumers should work across both, with differences isolated in configuration and transport registration.

## Payment Provider Setup

Payment provider configuration is separate from deployment platform. A cloned application can use Stripe, M-Pesa, both, or neither.

### Stripe

From Stripe, collect:

- Test mode secret key, such as `sk_test_...`.
- Publishable key, such as `pk_test_...`, if frontend checkout uses Stripe-hosted UI or Stripe.js.
- Webhook signing secret, such as `whsec_...`, when enabling webhook callbacks.
- Success and cancel URLs.
- Enabled payment methods and currency rules.

Store values in user-secrets locally and Key Vault or host secrets in production. Never commit them.

### M-Pesa Daraja

From the M-Pesa developer portal, collect:

- Consumer key.
- Consumer secret.
- Sandbox or production base URL.
- ShortCode, PayBill, or Till number.
- STK Push PassKey.
- Callback URL reachable by Safaricom.
- Initiator name and security credential for flows that need them.

For local callback testing, use a tunnel such as ngrok or Cloudflare Tunnel. The callback URL cannot be only `localhost` because Safaricom must call it from outside your machine.

## What Happens On Commit And PR

When Azure is disabled:

- Backend, frontend, mobile, full-solution, and architecture workflows can still run.
- Azure deployment does not run unless someone explicitly dispatches `deploy-azure.yml`.
- Container publish jobs can still build and publish images to GHCR without deploying to Azure.
- The non-Azure deployment workflow can deploy to DigitalOcean, Heroku, or hand off GHCR images to a generic Docker host when manually dispatched.

When Azure is ready:

- A user selects the target in the **Run workflow** dialog; the workflow may then run migrations and deploy according to the protected GitHub environment.
- Azure failures should be treated as deployment-environment failures, not local-development failures.

## Container Publish Baseline

LlanSacco uses GHCR as the first neutral image registry because it is already attached to GitHub Actions and does not require Azure credits.

Current image workflow:

```text
Visual Studio -> GitHub Repo -> GitHub Actions -> lint Dockerfiles -> build API/UI images -> GHCR
```

The image must remain tenant-neutral. SaaS differences belong in stamp-scoped environment variables, Key Vault references, managed identity permissions, database bindings, storage bindings, cache bindings, and messaging bindings.

The workflow is `.github/workflows/container-publish.yml`.

- Pull requests build and lint images but do not publish.
- Pushes to `main` publish images to GHCR.
- Manual workflow runs can publish images when `publish_images=true`.
- The images are `ghcr.io/<owner>/llan-sacco-api` and `ghcr.io/<owner>/llan-sacco-blazor`.

GHCR is the staging point for future host-specific deployments:

```text
GHCR -> Azure Container Apps
GHCR -> DigitalOcean App Platform
GHCR -> VPS Docker Compose
GHCR or Heroku Registry -> Heroku
```

Heroku is the one exception because Heroku can require pushing to `registry.heroku.com/<app>/web` before releasing. The manual non-Azure deployment workflow includes this path so it can be certified when Heroku app names and credentials are available.

## Next Implementation Steps

1. Add local app Docker Compose using the published or locally built images.
2. Add S3-compatible profile image storage before certifying non-Azure production profile uploads.
3. Use Redis Data Protection key persistence for Heroku, DigitalOcean, or other hosts with ephemeral filesystems.
4. Keep Azure workflow disabled until subscription billing is active again.
