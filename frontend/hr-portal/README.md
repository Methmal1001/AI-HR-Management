# HR Portal (Nuxt 3)

Location: `E:\2026\AI-HR-Management\frontend\hr-portal`

| Package | Version |
|---|---|
| Node.js | **22.17.0** (`.nvmrc`) |
| Nuxt | 3.21.11 (Vue 3, Vite 7) |
| @nuxtjs/tailwindcss | 6.14.0 (Tailwind CSS 3.4) |
| TypeScript / vue-tsc | 5.9.3 / 3.4.1 |

## Commands (PowerShell)

Working directory: `E:\2026\AI-HR-Management\frontend\hr-portal`

```powershell
nvm use 22.17.0
npm install
Copy-Item .env.example .env      # optional: change NUXT_PUBLIC_API_BASE
npm run dev                      # http://localhost:3000
npm run typecheck
npm run build
```

The backend must be running at `https://localhost:7180` (see `backend/README.md`).

## `.npmrc` — why `legacy-peer-deps=true`

npm 10.9.2 (bundled with Node 22.17.0) crashes with
`Cannot read properties of null (reading 'edgesOut')` while resolving Nuxt 3.21's circular / optional
peer dependencies (`@nuxt/vite-builder` → peer `nuxt`, optional `rolldown`). Resolving peers the
legacy way avoids the npm bug; Nuxt's real dependencies (Vue, Vite) are regular dependencies and are
installed normally.

## Structure

```
assets/css/main.css     Tailwind + shared component classes
components/             AppSidebar, StatCard, LoadingState, ErrorState, AppToasts
composables/            useApi (typed $fetch), useToast, useNavigation
layouts/default.vue     sidebar + header shell
pages/                  dashboard, employees (list + detail), departments, modules/[slug] (planned modules)
types/api.ts            API DTO types
```

Rendering mode is SPA (`ssr: false`): the browser talks only to the .NET API, never to SQL Server.
