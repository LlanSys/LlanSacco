# Tenant Onboarding Workflow

This document outlines the end-to-end operational workflows for onboarding new tenants to the LlanSacco SaaS platform. Because the platform supports both **Pooled** and **Isolated** isolation tiers, the onboarding steps vary based on the level of isolation required by the client.

## 1. Onboarding a Pooled Tenant

A pooled tenant shares compute, database, and caching infrastructure with other pooled tenants. Data is logically isolated via row-level security and EF Core Global Query Filters. This is the fastest and cheapest way to onboard a new customer.

### Workflow

1. **No Infrastructure Changes Needed:** 
   Because pooled tenants share infrastructure, you do not need to run any Terraform or Bicep pipelines. The shared resources (e.g., `default-pooled-stamp`) already exist.
   
2. **Register the Tenant (Control Panel):**
   - An administrator logs into the LlanSacco Control Panel.
   - Navigates to **Tenants** -> **Add Tenant**.
   - Fills in the tenant details (e.g., Name, Domain).
   - Chooses **New customer** (a customer reference is generated) or **Existing customer** (enters the reference the customer already has in another product).
   - Selects the existing **Pooled Deployment Stamp** (e.g., `default-pooled-stamp`).
   - Saves the tenant.

3. **Provisioning Complete:**
   - The system creates the tenant record in the Control Plane database.
   - The tenant is immediately active. When users for this tenant log in, the application routes their traffic to the shared infrastructure and uses their `TenantId` to filter data automatically.

---

## 2. Onboarding an Isolated Tenant

An isolated tenant receives their own dedicated physical infrastructure. They do not share compute, databases, or key vaults with any other tenant. This tier requires provisioning new Azure resources before the tenant can be registered in the software.

### Workflow

1. **Provision Infrastructure (IaC Pipeline):**
   - The infrastructure team (or automated CI/CD pipeline) runs the Bicep/Terraform scripts to provision a new **Deployment Stamp** for the client.
   - This provisions a new Azure Resource Group, App Service / Container App, SQL Database, Redis Cache, and a dedicated **Azure Key Vault**.
   - The pipeline securely saves the connection strings (Database, Cache, etc.) into the newly provisioned Azure Key Vault using our standard convention (e.g., `ConnectionStrings--Database`).

2. **Retrieve the Key Vault URI:**
   - Once the infrastructure pipeline completes, it will output the URI of the newly created Key Vault (e.g., `https://kv-clientxyz-prod.vault.azure.net/`).

3. **Register the Deployment Stamp (Control Panel):**
   - An administrator logs into the LlanSacco Control Panel.
   - Navigates to **Deployment Stamps** -> **Add Stamp**.
   - Creates a new stamp record representing the infrastructure provisioned in Step 1.
   - Sets the Tier to **Isolated**.
   - Inputs the **Key Vault URI** obtained in Step 2. (The application will use its Managed Identity to read the actual connection strings from this vault at runtime).

4. **Register the Tenant (Control Panel):**
   - The administrator navigates to **Tenants** -> **Add Tenant**.
   - Fills in the tenant details (e.g., Name, Domain).
   - Chooses **New customer** (a customer reference is generated) or **Existing customer** (enters the reference the customer already has in another product).
   - Links the tenant to the **newly created Isolated Deployment Stamp** from Step 3.
   - Saves the tenant.

5. **Provisioning Complete:**
   - The system creates the tenant record in the Control Plane.
   - When traffic arrives for this tenant, the Control Plane resolves the Isolated Stamp.
   - The ASP.NET Core backend dynamically reads the connection strings from the tenant's isolated Key Vault and establishes a connection to their dedicated database.

---

## Summary of Differences

| Phase | Pooled Tenant | Isolated Tenant |
| :--- | :--- | :--- |
| **Infrastructure** | Uses existing shared resources. | Requires running IaC pipelines to provision dedicated resources (App, DB, Key Vault). |
| **Deployment Stamp** | Reuses an existing `Pooled` stamp. | Requires creating a new `Isolated` stamp in the Control Panel using the new Key Vault URI. |
| **Cost & Time** | Instant onboarding, lowest cost. | Slower onboarding (infrastructure deployment time), premium cost. |
| **Data Isolation** | Logical (Row-Level Security, EF Filters). | Physical (Dedicated Database). |

---

## 3. Automated Provisioning and Activation (Isolated Tenants)

Approving KYC for a tenant on an isolated stamp starts a tracked **provisioning attempt** and dispatches `provision-isolated-stamp.yml`. The workflow reports its result back to the control plane, which activates the tenant on success. No operator activation step is needed. See [SaaS multitenancy strategy: automated isolated-stamp provisioning](saas-multitenancy-strategy.md#automated-isolated-stamp-provisioning) for the trust model.

1. `approve-kyc` moves the tenant to `Provisioning`, records a new `ProvisioningOperationId` and a `ProvisioningDeadline` two hours ahead, saves, and only then dispatches the workflow with `tenant_id`, `operation_id`, `stamp_id` and `resource_group`.
2. The workflow validates its inputs, deploys `ops/azure/stamp-isolated/main.bicep`, reads `ConnectionStrings--DefaultConnection` from the new stamp Key Vault, and posts the result with its GitHub OIDC token to `POST /api/v1/control-plane/provisioning/{tenantId}/attempts/{operationId}` (`scripts/report-stamp-provisioning.ps1`).
3. On success the control plane stores the encrypted connection string, the provider (`PostgreSql`) and the stamp's frontend origin, and moves the tenant to `Active`. `TenantResolutionMiddleware` then resolves it.
4. If any workflow step fails, the workflow reports failure and the tenant moves to `ProvisioningFailed`.
5. If no report arrives before the deadline (the workflow was disabled, cancelled, or could not reach the API), `ProvisioningTimeoutWorker` moves the tenant to `ProvisioningFailed`. A report for an older or expired attempt is rejected.

### Verify end-to-end

- Make a test request to the tenant's hostname and confirm the correct tenant ID is resolved.
- Confirm the connection interceptor routes to the isolated database (check logs for the `TenantDbMetadata_<tenantId>` cache key).

---

## 4. ProvisioningFailed Recovery

A tenant moves to `ProvisioningFailed` when the workflow cannot be dispatched (for example, an expired token or wrong repository), when the workflow reports failure, or when the attempt times out.

### Recovery Steps

1. **Diagnose.** Check the API logs for `Stamp provisioning dispatch failed` or `Provisioning attempt ... timed out`, and the **Provision Isolated Stamp** run in GitHub Actions. Confirm `ControlPlane:GitHub:Pat`, `RepoOwner` and `RepoName`, and the GitHub variables and secrets listed in [deployment options](../development/deployment-options.md#isolated-stamp-provisioning).
2. **Fix the root cause.** Rotate the token, fix the variable, or repair the Azure resources.
3. **Activate manually if the stamp is healthy.** There is no automated retry endpoint yet. If the infrastructure exists and is healthy, store the stamp details and call `POST /api/v1/control-plane/tenants/{tenantId}/activate`. Re-running the workflow by hand cannot complete the failed attempt, because the control plane accepts only the current, unexpired attempt.

