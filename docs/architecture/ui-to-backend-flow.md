# UI-to-Backend Flow

The default product-building flow is:

1. Start from the UI journey.
2. Call backend APIs through typed HTTP clients.
3. Keep DTO contracts in `LS.SharedKernel`.
4. Keep UI state, presentation models, and browser/session concerns in the UI layer.
5. Push business rules into Application and Domain when the journey exposes them.

## Default Rule

Frontend projects must not reference backend Application, Domain, Persistence, EF Core contexts, repositories, or MediatR handlers directly.

Use this boundary:

```text
Blazor UI -> typed HTTP client -> LS.Api -> Application -> Domain -> Persistence/Infrastructure
```

This keeps the API contract real from day one. The same backend endpoints can later serve Blazor, mobile, external API clients, API Management, integration tests, and deployment probes.

## Why Not Call Application Directly?

Direct Application calls can reduce HTTP serialization overhead, but they also couple the UI deployment to backend internals. That coupling makes these things harder:

- Independent API/UI deployment.
- Azure API Management adoption.
- Mobile and external client reuse.
- Authentication and authorization consistency.
- Contract testing.
- Observability at the API boundary.
- Versioning and backward compatibility.

For this base template, the HTTP boundary is the enterprise default.

## Allowed Exception

Direct in-process Application calls are allowed only when a module is explicitly designed as one deployable unit and does not need to expose the same capability to API, mobile, external clients, or API Management.

Document the exception before using it.

## Operation permissions

Check-off uses separate grants for viewing batches, preparing uploads, and posting deductions. Payroll uses separate read, run, close, and settings grants. The corresponding Blazor routes and action visibility use the API permission keys. The accounting integration error page separates viewing failures from retrying them. The API returns a sanitized error summary and keeps provider details in the diagnostic record.

IAM role mappings remain tenant-owned. Apply the provider catalog migrations to populate the default tenant's definitions. For other tenants, register the required context, resource and action in the access catalog, create the matching permission, and grant it to the relevant operator roles. Refresh the operator session after granting access. No existing role receives these new grants through the migration.

The member self-service policy requires an authenticated actor. Dividends and guarantor handlers resolve the active membership linked to that actor inside the current tenant and apply ownership checks before returning data or staging a write.

## Startup click gate

Ported from StarterTemplate #33. The router is not prerendered, so until the Blazor Server circuit connects and `Routes` has resolved the session, the page shows only the static loading card, and a click in that window used to be dropped silently ("the first click is ignored"). `wwwroot/js/appStartup.js` loads before `blazor.web.js`. Until an element with `data-app-ready` exists it marks `<html>` with `app-starting` and `aria-busy` (progress cursor) and holds pointer clicks. `Routes` sets `data-app-ready` once routed content or the host-error card can take input. On release, if the last held click landed where a form field now sits, that field gets focus. A held click is never replayed on a button or link. The reconnect modal and `#blazor-error-ui` are exempt. Keep `data-app-ready` on `Routes` and keep the script ahead of `blazor.web.js` when changing `App.razor`.

## Passkey autofill lifetime

Ported from StarterTemplate #33. Sign-in starts a conditional (autofill) WebAuthn request. The browser ends it with `NotAllowedError` when the server's timeout elapses, when another tab or frame starts its own WebAuthn request, or when the user dismisses the picker. `webauthn.js` treats that as a normal end (debug log, not an error) and, the next time the page is visible and focused, calls `SignIn.RestartConditionalAssertionAsync`, which requests fresh options because each challenge is single-use. Starting a new conditional request always cancels the pending one first. A restart is skipped while sign-in is busy and after the page is disposed.

## Errors shown to users

Expected failures are handled where they happen: an API failure returns an `AppResponse` whose message is shown as a MudBlazor notification, and the page keeps working. Users never see exception text, types or stack traces.

Anything that escapes a page is caught by `PageErrorBoundary`, which wraps every page in `MainLayout` (control-plane pages render inside it through `ControlPlaneLayout`) and keeps the menu, header and sign-in usable. `PageErrorMessages` picks the message by kind of failure:

- Passing failures (timeouts, an unreachable service, a dropped browser connection) offer **Try Again**.
- Failures that retrying cannot fix offer only **OK**, which leaves the page for the dashboard. Missing access says to ask the administrator.
- Faults that need technical attention also show a reference such as `7F3K-92QD`. `LoggedErrorBoundary` logs the full exception with that reference, so an administrator can find it by searching the logs.

Add a new kind of failure to `PageErrorMessages` (with a test in `PageErrorMessagesTests`) rather than showing raw exception messages.
