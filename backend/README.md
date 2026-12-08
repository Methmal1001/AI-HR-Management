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
├── Authorization/      (JWT / policies – next phase)
├── Configuration/      options classes, Sri Lanka time helper
├── Controllers/        Health, Dashboard, Employees, Departments
├── Data/               HRDbContext
│   └── Seed/           idempotent sample-data seeder (fictional data)
├── DTOs/
├── Entities/           21 tables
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
cd E:\2026\AI-HR-Management\backend\HRManagement.API
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile -- --seed
```

Run the API:

```powershell
cd E:\2026\AI-HR-Management\backend\HRManagement.API
dotnet run --launch-profile https
# Swagger: https://localhost:7180/swagger
```

Add a new migration (working directory `E:\2026\AI-HR-Management\backend`):

```powershell
dotnet dotnet-ef migrations add <Name> --project HRManagement.API --output-dir Migrations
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

> ⚠️ **Authentication is not implemented yet** (JWT + role/resource authorization is the next step).
> Run this API only on the local development machine until then.
