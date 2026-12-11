# Berynx Construction 360 — Backend

Independent ASP.NET Core Web API targeting `net10.0`. The modular monolith contains the Phase 1 ERP modules and shared tenancy, accounting and evidence services. See the [current Phase 1 checkpoint](../docs/audits/PHASE-1-FINALIZATION-CHECKPOINT.md) for implementation and verification status. The local build was exercised with .NET SDK `10.0.404`.

## Project references

```text
Berynx.Domain
    ↑
Berynx.Application
    ↑                 ↑
Berynx.Infrastructure ┘
    ↑
Berynx.Api
```

The API is the composition root and references Application and Infrastructure.
Infrastructure references Application and Domain. Domain has no project
dependencies. Unit and integration test projects are kept separate.

## Configure and run

Set `ConnectionStrings__DefaultConnection` and JWT settings in the process
environment; `backend/.env.example` documents their names without containing
credentials. Supply the connection string and JWT settings through the owner-approved, local secret configuration. Provision a platform operator through the documented operator workflow, then use the existing invitation flow to activate tenant users and assign approved roles.

The Development API can load the connection string from local .NET User Secrets under `ConnectionStrings:DefaultConnection`. A process environment setting named `ConnectionStrings__DefaultConnection` takes precedence. Keep credential values out of tracked launch profiles.

The owner-approved local target is `127.0.0.1:5432/berynx_construction_dev`. Reuse its existing configuration, tenant and approved UAT records. Record migration and schema checks from a read-only session. Use UI/API operations for persisted UAT. [Safety and synchronization](../database/README.md#development-verification-and-isolated-tests)

```powershell
dotnet run --project backend/src/Berynx.Api --urls http://localhost:5000
```

`GET /health` is an anonymous liveness check. `/api/v1` is the API path-version
convention. Swagger is exposed only in Development. Development CORS permits
only `http://localhost:4200`; no production wildcard policy is registered.

## Migrations

EF Core migrations belong to `Berynx.Infrastructure`. The API is the startup project for design-time model checks. The database owner verifies the environment's current migration history, then applies reviewed SQL in the [manual deployment order](../database/scripts/PHASE-1-DEPLOYMENT-ORDER.md), including the [M07 supplier invoice package](../database/scripts/P1-M07/README.md) where applicable. Use the documented verification and separate guarded rollback scripts. Application startup leaves schema deployment to the owner.

## Tests

```powershell
dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release
```

For schema-managing PostgreSQL integration tests, reuse an existing authorized disposable localhost database ending in `_test` with a role able to create and remove the fixture schemas. Creating a database requires separate permission. Load its connection string from approved secret storage into the test process under `BERYNX_TEST_POSTGRES`. Run `dotnet test backend/tests/Berynx.IntegrationTests/Berynx.IntegrationTests.csproj -c Release` and remove the variable from that process afterward. When a disposable target is unavailable, only the isolated fixture cases remain pending. Ordinary application verification uses the approved development instance.
