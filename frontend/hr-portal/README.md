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
# no .env needed: the dev server forwards /api to the API (nitro.devProxy in nuxt.config.ts)
npm run dev                      # http://localhost:3000
npm run typecheck
npm run build
```

The backend must be running at `https://localhost:7180` (see `backend/README.md`). The browser only calls
`/api` on the portal itself; the dev server proxies it, so the HttpOnly sign-in cookie is first-party. Open
http://localhost:3000 (or the port `npm run dev` prints) and sign in with a sample account
(`backend/scripts/README.md`). The menu shows only the modules your roles may open; the API enforces the same rules.
In production, put the portal and the API behind one reverse proxy (same origin) the same way.

## `.npmrc` — why `legacy-peer-deps=true`

npm 10.9.2 (bundled with Node 22.17.0) crashes with
`Cannot read properties of null (reading 'edgesOut')` while resolving Nuxt 3.21's circular / optional
peer dependencies (`@nuxt/vite-builder` → peer `nuxt`, optional `rolldown`). Resolving peers the
legacy way avoids the npm bug; Nuxt's real dependencies (Vue, Vite) are regular dependencies and are
installed normally.

## Structure

```
assets/css/main.css     Tailwind + shared component classes
components/             AppSidebar, DataTable, PageHeader, StatusBadge, EmployeeCell, StatCard, LoadingState, ErrorState, AppToasts
composables/            useApi (typed $fetch), usePagedList, useLoad, useDepartments, useToast, useNavigation
layouts/default.vue     sidebar + header shell
pages/                  dashboard, employees, departments, modules/<module>.vue (one page per module), modules/[slug] (planned)
utils/format.ts         date / time / LKR formatting (Asia/Colombo)
types/api.ts            API DTO types
```

Rendering mode is SPA (`ssr: false`): the browser talks only to the .NET API, never to SQL Server.

## Day / night mode

The ☀️ / 🌙 button in the top bar (and on the sign-in page) switches between day and night mode. The choice is saved in
the browser (`hr-portal-theme`); without a saved choice the Windows / browser setting is used. An inline script in
`nuxt.config.ts` applies it before the first paint. Tailwind uses `darkMode: 'class'`; the shared colours are remapped
for night mode at the end of `assets/css/main.css`, so new pages that use the same slate / brand / status colours switch
automatically.

## AI Assistant page

Chat history (kept until the user deletes it), New chat, a Stop button, progress messages, and confirmation cards for
changes such as adding an attendance record (nothing is saved until Confirm).
