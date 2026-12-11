# Local development authentication fixture

This package provisions M02 role templates and, only when the database has no tenant rows, a clearly labelled local-only tenant with one branch. It does not insert Identity users, password hashes, refresh tokens, MFA secrets, or production credentials.

## Required migration and seed order

Do not use these scripts to replace EF migration deployment. Apply the reviewed module scripts manually, in this order:

1. Apply P1-M01 schema from the user's verified baseline, using `database/scripts/P1-M01/README.md`. Do not rerun M01 migrations already recorded in `__EFMigrationsHistory`.
2. Apply P1-M02 schema/auth alterations from `database/scripts/P1-M02/README.md`.
3. Run `database/scripts/P1-M02/04-seed.sql`.
4. Apply P1-M03 schema and alterations from `database/scripts/P1-M03/README.md`.
5. Run `database/scripts/P1-M03/04-seed.sql` so the M03 permission catalog exists.
6. Run `database/scripts/DEV-AUTH/01-prerequisites.sql`.
7. Run `database/scripts/DEV-AUTH/02-roles-permissions.sql`.
8. Run `database/scripts/DEV-AUTH/03-development-tenant.sql`.
9. Run `database/scripts/DEV-AUTH/04-verification.sql`, choose the intended tenant ID, and make sure a branch is configured.
10. Run the local Identity provisioning command below.

Each P1 module's `99-rollback.sql` is guarded and is not part of deployment. Never run rollback scripts as a cleanup shortcut.

## Secure local Identity provisioning

From the repository root, in an interactive PowerShell terminal:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:BERYNX_ENABLE_DEV_AUTH_PROVISIONING = '1'
$env:BERYNX_DEV_TENANT_ID = '<TenantId selected from 04-verification.sql>'
dotnet run --project backend/tools/Berynx.DevAuthProvisioner/Berynx.DevAuthProvisioner.csproj --configuration Release
```

When `ConnectionStrings__DefaultConnection` is not present, the tool prompts for it with input hidden. It refuses all environments except `Development`, requires the explicit enable flag, and refuses any host other than localhost or any database other than `berynx_construction_dev`. It does not run migrations or DDL. The normal provisioning mode creates the eight deterministic development identities through ASP.NET Core `UserManager`, prompting for new passwords without echo. Normal provisioning never resets existing passwords or silently activates accounts. M02 memberships and role assignments are inserted idempotently; inactive or conflicting memberships stop the run.

### Test Forgot Password without email

For local Forgot Password UI testing, start the API with `ASPNETCORE_ENVIRONMENT=Development` and `BERYNX_ENABLE_LOCAL_PASSWORD_RESET=1`, then access it only through loopback (`localhost`, `127.0.0.1`, or `::1`). Only confirmed `@berynx.local` accounts qualify. In the sign-in screen, choose **Forgot your password?**, enter the account email and select **Send Reset Instructions**. The UI displays **Development: Open reset form** when the one-time link is available. The URL stays in the local browser. The default return URL is `http://localhost:4200/login`. An override must remain loopback on port 4200 at `/login`. Normal Forgot Password uses configured email delivery.

For ongoing owner-local UAT, the same flag can be stored in the API project's private .NET User Secrets while both the API and Angular listeners are bound to loopback. Process and launch-profile environment settings take precedence. Newly invited users complete their invitation first and become eligible for local recovery once their `@berynx.local` email is confirmed.

### Local Client UAT module testing

Use the [role and module guide](../../../docs/audits/PHASE-1-FINALIZATION-CHECKPOINT.md#local-uat-accounts-and-access-checks) for the eight owner-local fixture accounts and two existing administrator logins. The generated fixture credentials are encrypted for the current Windows user in `%LOCALAPPDATA%\BerynxConstruction360\phase1-uat-logins.clixml`. To retrieve a fixture password for immediate paste into the local sign-in page, run the following in your own PowerShell terminal. The password goes to the Windows clipboard without printing to the terminal.

```powershell
$uatLogins = Import-Clixml -LiteralPath (Join-Path $env:LOCALAPPDATA 'BerynxConstruction360\phase1-uat-logins.clixml')
$account = Read-Host 'UAT account email'
$fixture = $uatLogins | Where-Object UserName -eq $account | Select-Object -First 1
if ($fixture) { Set-Clipboard -Value $fixture.GetNetworkCredential().Password }
```

Use the current passwords for the existing Platform Admin and Tenant Admin. The guarded [module enablement tool](../../../backend/tools/Berynx.DevAuthProvisioner/Enable-WorkspaceUatModules.ps1) prompts privately for the existing Platform Admin password and uses the normal subscription API for Local Client UAT.

### Reset one fixture password directly without email

For local testing, the same guarded tool also supports an explicit, interactive password reset for one of the documented fixture identities:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:BERYNX_ENABLE_DEV_AUTH_PROVISIONING = '1'
dotnet run --project backend/tools/Berynx.DevAuthProvisioner/Berynx.DevAuthProvisioner.csproj --configuration Release -- --reset-password platform.admin@berynx.local
```

The command still requires a localhost connection to `berynx_construction_dev`; set `ConnectionStrings__DefaultConnection` locally or enter it at the hidden prompt. It accepts only the documented fixture emails, requires an existing confirmed Identity account with active tenant membership, prompts twice for a new password without echo, and applies it through ASP.NET Core Identity's reset-token/password validation APIs. It updates the security stamp, revokes active sessions and refresh tokens, and writes an audit event for each tenant membership. It prints neither the password nor reset token. Use `--reset-password <fixture-email>` explicitly; ordinary provisioning never resets passwords.

Emails and role mappings:

| Local email | M02 role | Additional treatment |
|---|---|---|
| `platform.admin@berynx.local` | `TenantAdmin` | Global `PlatformAdmin` only when its printed identity ID is explicitly configured server-side |
| `tenant.admin@berynx.local` | `TenantAdmin` | All-tenant scope |
| `branch.manager@berynx.local` | `BranchManager` | One M02 assignment per configured branch |
| `sales.manager@berynx.local` | `SalesManager` | All-tenant scope |
| `procurement.manager@berynx.local` | `ProcurementManager` | All-tenant scope |
| `fleet.manager@berynx.local` | `FleetManager` | All-tenant scope |
| `accountant@berynx.local` | `Accountant` | Existing M02 system role |
| `read.only@berynx.local` | `ReadOnly` | No write grants |

The tool prints `PlatformAdmin__IdentityUserIds__0=<guid>` after provisioning the platform account. Supply that value through local backend environment configuration (or another trusted server-side secret/configuration provider) before starting the API. Never put a browser-provided value, password, credential hash, or this local bootstrap setting in committed source. Platform entitlement is issued only by the backend for IDs in this trusted allowlist; an ordinary tenant role cannot grant it.

The platform fixture also has an active tenant membership because this version's session model is tenant-scoped. The local `PlatformAdmin` role claim authorizes only platform routes on the server; it is not inferred from the user's M02 tenant role.

## Test login

Start the backend in `Development` with the manually supplied local connection string, JWT settings, and the server-side platform identity ID if required. Start Angular with `cd frontend; npm start`, open `http://localhost:4200`, and sign in with one of the emails above and the password entered for it during provisioning. MFA is not disabled; if enabled for an account, complete the authenticator challenge.

No database was contacted by this package authoring task. The owner must execute the SQL manually and verify login against the local application.
