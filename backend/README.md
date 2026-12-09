# HRManagement.API (ASP.NET Core 8)

Location: `E:\2026\AI-HR-Management\backend\HRManagement.API`

| Item | Version |
|---|---|
| Target framework | `net8.0` (ASP.NET Core 8) |
| Entity Framework Core | 8.0.34 (`Microsoft.EntityFrameworkCore.SqlServer`, `.Design`) |
| dotnet-ef (local tool) | 8.0.34 (`.config/dotnet-tools.json`) |
| Swashbuckle.AspNetCore | 6.9.0 |
| Database | `AI_HR_Management_DB` on `ISDU02\SQLEXPRESS` (Windows Authentication) |

> **SDK note:** this machine currently has only the .NET 9 SDK installed. The .NET 9 SDK builds `net8.0`
> projects and the app runs on the installed **.NET 8.0.18 runtime**. Installing the .NET 8 SDK
> (`winget install Microsoft.DotNet.SDK.8`) is recommended; no project change is needed.

## Folder layout

```
HRManagement.API
├── Authorization/      role names + authorization policies
├── Configuration/      options classes, Sri Lanka time helper
├── Controllers/        Health, Dashboard, Employees, Departments + Organization / HR operations / Admin controllers
├── Data/               HRDbContext
│   └── Seed/           idempotent sample-data seeder (fictional data)
├── DTOs/
├── Entities/           25 tables
├── Interfaces/
├── Middleware/         exception → ProblemDetails
├── Migrations/         EF Core migrations
└── Services/
```

## Commands (PowerShell)

Working directory: `E:\2026\AI-HR-Management\backend`

```powershell
dotnet tool restore                      # installs dotnet-ef 8.0.34 locally
dotnet build HRManagement.sln
```

Create / update the database and seed the sample data (safe to re-run — idempotent):

```powershell
.\scripts\db-seed.ps1
# same as: cd HRManagement.API; $env:ASPNETCORE_ENVIRONMENT = "Development"; dotnet run --no-launch-profile -- --seed
```

Other database scripts (reset, schema SQL, sample-data SQL export) are in [scripts/](scripts/README.md).

Run the API:

```powershell
cd E:\2026\AI-HR-Management\backend\HRManagement.API
dotnet run --launch-profile https
# Swagger: https://localhost:7180/swagger
```

Add a new migration (working directory `E:\2026\AI-HR-Management\backend`):

```powershell
dotnet dotnet-ef migrations add <Name> --project HRManagement.API --output-dir Migrations
.\scripts\db-update.ps1
.\scripts\db-generate-schema-script.ps1   # keeps scripts/sql/001_Schema_idempotent.sql current
```

## Configuration

| Key | Development value |
|---|---|
| `ConnectionStrings:HRDatabase` | `Server=ISDU02\SQLEXPRESS;Database=AI_HR_Management_DB;Trusted_Connection=True;TrustServerCertificate=True;` |
| `Reports:OutputDirectory` | `E:\2026\AI-HR-Management\reports` (change per environment) |
| `Attendance:DefaultCutoffTime` | `09:00` |
| `Cors:AllowedOrigins` | `http://localhost:3000` |

`appsettings.json` deliberately has an empty connection string; production values must come from
environment variables or protected configuration, never from source control.

## Current endpoints (read-only)

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/health` | API + database connectivity |
| GET | `/api/dashboard/summary` | headcount, pending leave, latest-day attendance |
| GET | `/api/employees?search=&departmentId=&sortBy=&sortDir=&page=&pageSize=` | paged employee list |
| GET | `/api/employees/{id}` | employee detail |
| GET | `/api/departments` | departments with headcount |
| GET | `/api/designations?departmentId=` | designations with grade and headcount |
| GET | `/api/shifts` | shifts with headcount |
| GET | `/api/holidays?year=` | holidays |
| GET | `/api/employee-documents?documentType=` | document metadata (paged) |
| GET | `/api/attendance?from=&to=&departmentId=&status=&suspiciousOnly=` | attendance records (paged; default = last 7 days with data) |
| GET | `/api/attendance/summary` | record count per status for the same filters |
| POST | `/api/attendance` · `/api/attendance/preview` | add a manual attendance record (HR staff): status, work minutes and duplicates are checked; preview checks without saving |
| GET | `/api/leave/applications?status=&leaveTypeId=&departmentId=` | leave applications (paged) |
| GET | `/api/leave/balances?year=&leaveTypeId=&departmentId=` | leave balances (paged) |
| GET | `/api/leave/summary` | counts by status, leave types |
| GET | `/api/payroll?year=&month=&departmentId=` | payroll summaries (paged) |
| GET | `/api/payroll/summary?year=&month=&departmentId=` | period totals + available periods |
| GET | `/api/policies?categoryId=&search=` · `/api/policies/{id}` | HR policies, detail with versions |
| GET | `/api/performance-reviews?departmentId=&status=` | performance reviews (paged) |
| GET | `/api/training?status=&departmentId=` | training records (paged) |
| GET | `/api/disciplinary?status=&category=` | disciplinary cases (paged) |
| GET | `/api/users?roleId=&isActive=` | user accounts with roles, no credentials (paged) |
| GET | `/api/roles` | roles with members |
| GET | `/api/audit-logs?action=&from=&to=` · `/api/audit-logs/actions` | audit trail (paged) |
| GET | `/api/settings` | system settings |
| GET | `/api/reports/periods` · `attendance-monthly?year=&month=` · `late-arrivals?from=&to=&top=` · `leave-usage?year=` · `headcount` | computed HR reports |

Paged endpoints also accept `search`, `sortBy`, `sortDir` (`asc`/`desc`), `page` and `pageSize` (max 100).

## Sign-in and access

Cookie authentication (`hr.portal.auth`: HttpOnly, Secure, SameSite=Lax, 8 h sliding). `POST /api/auth/login`
verifies the PBKDF2 hash, locks the account for 30 minutes after 5 failed attempts and writes `LOGIN_SUCCESS` /
`LOGIN_FAILED` audit rows. `GET /api/auth/me`, `POST /api/auth/logout`.

Every endpoint requires a signed-in user (fallback policy) except `/api/health` and `/api/auth/login`.
Role policies (`Authorization/Policies.cs`):

| Policy | Roles | Endpoints |
|---|---|---|
| (signed in) | any | holidays, policies, `/api/ai/*` (AI tools re-check roles; employees see only their own leave), auth/me |
| `HrStaff` | System Administrator, HR Manager, HR Officer, HR Portal Operating Officer | dashboard, employees, departments, designations, shifts, documents, attendance, leave, payroll, performance, training, disciplinary, reports |
| `SystemAdmin` | System Administrator | users, roles, audit-logs, settings |

No session returns 401, a missing role returns 403. The Nuxt portal calls the API through its own `/api` proxy,
so the cookie stays first-party. Finer rules (e.g. payroll only for HR Manager) are a later step.

## AI HR Assistant (local Ollama only, free, CPU-friendly)

Everything runs on this PC with free local models; no data leaves the network. Two models are needed:

```powershell
ollama pull llama3.1:8b   # planner: understands the question and picks the lookup
ollama pull qwen2.5:3b    # writer: reads the database rows and writes the answer
```

| Method | Path | Purpose |
|---|---|---|
| POST | `/api/ai/chat/stream` | ask a question; newline-delimited JSON: `status` lines, `delta` lines (the answer as it is written), an optional `reset` (written text rejected), then one `result` line (used by the portal) |
| POST | `/api/ai/chat` | same, single JSON response |
| POST | `/api/ai/chat/clear` · GET `/api/ai/health` · `/api/ai/capabilities` · `/api/ai/reports/{id}` | clear history, status, Excel download |
| POST | `/api/ai/actions/{id}/confirm` · `/api/ai/actions/{id}/cancel` | carry out / cancel a change the assistant prepared (only the user who asked, within 15 min) |
| GET · DELETE | `/api/ai/conversations` · `/api/ai/conversations/{id}/messages` · `DELETE /api/ai/conversations/{id}` | chat history: list, read, delete (hidden from the user, kept for the audit trail) |

How a question is answered (`Services/AI`):

1. **Plan** (`AIQuestionRouter`, model `Model`): the planner turns the question into a short JSON command such as
   `{"tool":"employee_attendance","period":"this_month","employee":"Dilani"}` (Ollama structured output, 10–30 tokens).
   The system prompt is a constant, so Ollama keeps it in its prompt cache and reads only the new question.
   Tools: attendance summary / early / late / missing / per department / per employee, Excel report, own leave
   balance, leave applications, who is on leave, holidays, employee directory, headcount, policy search, add attendance.
2. The backend turns the period into real dates. A single day without data (e.g. "today" before the device sync)
   falls back to the latest day with data and says so.
3. **Read**: the approved, role-checked tool runs (`AIToolRegistry`). The backend also writes a checked summary
   sentence and the formatted table (`AIAgentService.Compose`).
4. **Answer** (`AIAnswerWriter`, model `WriterModel`): the rows become compact FACTS (at most `FactsMaxChars`), with
   pre-calculated highest / lowest / earliest / most recent / totals / counts, so the small model only has to read
   them. The writer answers the actual question in its own words, streamed word by word to the page.
   Before it is saved the answer is checked; it is replaced by the checked summary when it was cut off, copied rows
   one by one, or contains a number that is not in the data. He/she is rewritten as they/their (no gender guessing).
   The writer is skipped when there are no rows (nothing found, draft policy, ambiguous name) and for plain
   "give me all …" requests, where the summary plus the full table is the answer.
   Policies are quoted only when approved; matching drafts are named, not quoted.

   Greetings, thanks, small talk and "how do I use you" questions get a short friendly reply written by the model
   in the same call (the `chat` command, greeting the user by first name). The prompt forbids HR facts in a chat
   reply, so names, numbers and policy text always come from a tool.

   **Data changes** (`add_attendance`): the model only extracts employee, date and times; the backend reads the date
   from the user's own words, validates everything with the same rules as `POST /api/attendance` and returns a
   confirmation card. Nothing is saved until the user clicks Confirm; the card expires after 15 minutes. HR staff only;
   every save writes an `ATTENDANCE_MANUAL_ENTRY` audit row (`via AI Assistant`). Changing existing records is not supported yet.

   **Stop**: the page aborts the request; the API cancels the Ollama call and stores "You stopped this response."
   in the history.

`AIWarmUpService` loads both models and fills their prompt caches when the API starts and after midnight. The planner
and writer are different models on purpose: each loaded model keeps its own prompt cache, so neither pushes the
other's instructions out.
Ollama settings (`appsettings.json` → `Ollama`): `Model` (planner), `WriterModel` (empty = template answers only,
fastest), `WriterMaxTokens`, `FactsMaxChars`, `KeepAlive` (`-1` = keep the models loaded), `ContextSize` (keep it
constant, or Ollama reloads the model), `RouterMaxTokens`, `WarmUpOnStartup`, `TimeoutSeconds`.

Measured on this PC (Intel i5-7500, 4 cores, no GPU, 20 GB RAM): planning 4–10 s, writing 3–15 s, so a written answer
takes about 10–30 s and its first words appear after about 9–20 s; "give me all …" and chat replies about 10 s.
`qwen2.5:3b` writes about 2.5× faster than `llama3.1:8b` (13 s vs 44 s for the same answer). Ollama answers one
question at a time on a CPU, so concurrent users queue. Changing a prompt invalidates its cache once.
