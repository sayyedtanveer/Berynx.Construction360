# Berynx Construction 360

Multi-tenant SaaS construction ERP, India-first. First pilot: HAFA INFRA (per BRD).

## Source documents
- `docs/requirements/BRD_v2.2.md`: complete master business requirements baseline, including Phase 1 modules and Phase 2–5 epics.
- `AGENTS.md`: coding-agent instructions.
- `docs/architecture/overview.md`: proposed architecture contracts.
- `docs/implementation-plan.md`: implementation gates and phase ordering.
- `docs/decisions.md`: proposals, decisions and unresolved questions.
- `docs/testing/strategy.md`: testing expectations.

## Gate 0 project structure

```text
Berynx.Construction360/
├── backend/                     # independent .NET 10 solution and tests
│   ├── src/
│   │   ├── Berynx.Api/
│   │   ├── Berynx.Application/
│   │   ├── Berynx.Domain/
│   │   └── Berynx.Infrastructure/
│   └── tests/
├── frontend/                    # independent Angular 22 standalone workspace
│   ├── angular.json
│   └── src/
├── docs/
├── AGENTS.md
└── README.md
```

Open the repository root for both applications, `backend/` for .NET only, or
`frontend/` for Angular only. Both applications use this single root Git
repository. See the [Phase 1 checkpoint](docs/progress/PHASE-1-CHECKPOINT.md)
for workflow, database and test status.

## Toolchain

- Backend target: .NET 10 LTS (`net10.0`), exercised with SDK `10.0.404`.
- Frontend: Angular `22.3.0`, TypeScript `6.0.3`, Node `24.19.0`, npm `11.6.2`.
  Angular 22's published Node engine range includes Node 24.15 and newer.
- Approved development PostgreSQL target: `127.0.0.1:5432/berynx_construction_dev`.
  Follow the [database instructions](database/README.md) for migration, UAT and test isolation.

## Run locally

Load `ConnectionStrings__DefaultConnection` and `Jwt__SigningKey` from the
owner-approved local configuration. Keep credentials outside Git. Set the
development issuer and audience to the configured values in the same launch context:

```powershell
$env:Jwt__Issuer = "https://localhost:5001"
$env:Jwt__Audience = "berynx-construction360"
dotnet run --project backend/src/Berynx.Api --urls http://localhost:5000
```

In a separate terminal:

```powershell
cd frontend
npm install
npm start
```

The Angular dev server is at `http://localhost:4200`; it proxies `/api` and
`/health` to the API at port 5000. The API exposes development-only Swagger at
`/swagger` and an anonymous liveness endpoint at `/health`.

## Verification commands

Run from the repository root after installing the .NET 10 SDK:

```powershell
dotnet restore backend/Berynx.Construction360.slnx
dotnet build backend/Berynx.Construction360.slnx --no-restore
dotnet test backend/Berynx.Construction360.slnx --no-build
```

Run frontend verification from `frontend/`:

```powershell
npm run build
npm test
```

Use existing authorized tenant accounts for application UAT. Run schema-managing tests only against an explicitly authorized disposable `_test` database. [Test strategy](docs/testing/strategy.md)
