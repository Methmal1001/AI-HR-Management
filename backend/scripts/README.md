# Backend scripts

Maintenance scripts for `AI_HR_Management_DB`. Run them from any folder in PowerShell (Windows PowerShell 5.1 or 7).
If script execution is blocked, use `powershell -ExecutionPolicy Bypass -File .\<script>.ps1`.

```
backend/scripts
├── _common.ps1                    shared paths and defaults (dot-sourced, not run directly)
├── db-update.ps1                  apply pending EF Core migrations
├── db-seed.ps1                    migrations + fictional sample data (idempotent)
├── db-reset.ps1                   DEV ONLY: drop, recreate, re-seed (asks for confirmation)
├── db-generate-schema-script.ps1  regenerate sql/001_Schema_idempotent.sql from the migrations
├── db-export-sample-data.ps1      regenerate sql/002_SampleData.sql from the current database
└── sql
    ├── 001_Schema_idempotent.sql  all tables (idempotent, generated from the migrations)
    ├── 002_SampleData.sql         all sample rows of all 23 tables (runs only on empty tables)
    └── check-row-counts.sql       row count per table
```

## Common tasks

| Task | Command |
|---|---|
| Create / update the database and seed sample data | `.\db-seed.ps1` |
| Start again from an empty database | `.\db-reset.ps1` |
| After adding a migration | `.\db-update.ps1` then `.\db-generate-schema-script.ps1` |
| After changing the seeder | `.\db-reset.ps1` then `.\db-export-sample-data.ps1` |
| Check row counts | `sqlcmd -S "ISDU02\SQLEXPRESS" -E -d AI_HR_Management_DB -i sql\check-row-counts.sql` |

> **Stop the API first** (`HRManagement.API.exe`) before `db-update`, `db-reset` or `db-generate-schema-script`: they rebuild the project, and a running API locks the build output.

The `.ps1` scripts default to `ISDU02\SQLEXPRESS` / `AI_HR_Management_DB` (the EF-based ones read the connection
string from `appsettings.Development.json`). `db-export-sample-data.ps1` takes `-Server` and `-Database`.

## Building the database without the .NET SDK

```powershell
sqlcmd -S "<server>" -E -Q "CREATE DATABASE AI_HR_Management_DB"
sqlcmd -S "<server>" -E -b -d AI_HR_Management_DB -i sql\001_Schema_idempotent.sql
sqlcmd -S "<server>" -E -b -d AI_HR_Management_DB -i sql\002_SampleData.sql
```

Both scripts set `QUOTED_IDENTIFIER ON` themselves, because sqlcmd defaults to OFF and the filtered unique
index on `Users.EmployeeId` needs it. `002_SampleData.sql` keeps the original identity values, switches off
foreign keys during the load and then re-checks them (`WITH CHECK`). It does nothing if any table already
has rows. Both scripts were tested by loading a scratch database and comparing its row counts with the source.

## Sample user accounts

The seeder creates one login per employee (`emp0001` … `emp0050`), plus `sysadmin` and a disabled `hr.temp`.
All of them use the password in `Seed:SampleUserPassword` (`appsettings.Development.json`, or the environment
variable `Seed__SampleUserPassword`), stored as an ASP.NET Core Identity PBKDF2 hash. If that setting is
missing, no users are seeded. **These accounts are for local development only.** Never seed them into a
shared or production database. `002_SampleData.sql` contains the hashes too.

| Role | Accounts |
|---|---|
| System Administrator | `sysadmin`, IT Manager, Systems Administrators |
| HR Manager | HR Manager (`emp0002`) |
| HR Officer | Senior HR Executive / HR Executives, `hr.temp` (disabled) |
| HR Portal Operating Officer | HR Portal Operating Officer |
| Employee | every employee account |

`emp0045` has 5 failed logins and an expired 30-minute lockout (2026-12-07), so lockout handling can be tested.
