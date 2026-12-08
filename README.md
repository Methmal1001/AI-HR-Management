# AI-Powered HR Management System

Secure HR management system with automated attendance analysis and a local AI agent (planned).
Development target: Windows, later a private company office network.

```
E:\2026\AI-HR-Management
├── frontend\hr-portal          Nuxt 3 + Vue 3 + Tailwind CSS + TypeScript   (Node.js 22.17.0)
├── backend\HRManagement.API    ASP.NET Core 8 Web API + EF Core 8
├── database                    SQL scripts and database notes
│   ├── scripts
│   └── seed-data
└── README.md
```

## Status

| Component | State |
|---|---|
| SQL Server database `AI_HR_Management_DB` on `ISDU02\SQLEXPRESS` | ✅ created via EF Core migration, 21 tables, fictional sample data seeded |
| Backend (`net8.0`, EF Core 8.0.34, Swagger) | ✅ read-only endpoints: health, dashboard, employees, departments |
| Frontend (Nuxt 3.21.11) | ✅ dashboard, employee list/detail, departments; other modules shown as planned |
| Authentication / authorization (JWT, roles) | ⏳ next phase — run locally only until then |
| Attendance Excel export (ClosedXML), Python analysis, Ollama AI agent, RAG | ⏳ later phases |

## Quick start (PowerShell)

```powershell
# 1. Database + sample data (idempotent)
cd E:\2026\AI-HR-Management\backend\HRManagement.API
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile -- --seed

# 2. API  → https://localhost:7180/swagger
dotnet run --launch-profile https

# 3. Frontend (new terminal) → http://localhost:3000
cd E:\2026\AI-HR-Management\frontend\hr-portal
nvm use 22.17.0
npm install
npm run dev
```

See [backend/README.md](backend/README.md), [frontend/hr-portal/README.md](frontend/hr-portal/README.md)
and [database/README.md](database/README.md) for details.

## Data notice

All employees, attendance, payroll and other records are **fictional**. HR policies are clearly marked
**SAMPLE POLICY** and are not company-approved policies or legal requirements. Holiday dates are samples.
