# Berynx Construction 360 — Frontend

Independent Angular 22 standalone application. The workspace includes lazy
route loading, shared API and error handling, authenticated module routes,
accessible loading and empty states, and a responsive Crystal Glass shell. See the [current Phase 1 checkpoint](../docs/audits/PHASE-1-FINALIZATION-CHECKPOINT.md) for verified workflows and open acceptance items.
Angular Forms is included; future standalone feature components can import
`ReactiveFormsModule` without changing the workspace foundation.

## Requirements

- Node.js `24.15+` (verified locally with `24.19.0`)
- npm `11.6.2` (verified locally)

The workspace pins Angular packages to the `22.3` release line. Use the local
workspace CLI through npm scripts rather than the machine's global CLI.

## Run

```powershell
cd frontend
npm install
npm start
```

The development server listens at `http://localhost:4200`. Requests under
`/api` and `/health` are proxied to `http://localhost:5000` as configured in
`proxy.conf.json`.

## Build and tests

```powershell
npm run build
npm test
```

Vitest is Angular CLI's configured unit-test runner. Authentication and guarded workflows use the configured backend API. Use the owner-approved test workspace and role when checking signed-in routes.
