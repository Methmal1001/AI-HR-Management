<#
.SYNOPSIS
    Regenerates sql\001_Schema_idempotent.sql from the EF Core migrations.
.DESCRIPTION
    Run after adding a migration. The output is idempotent: it can be run against an empty database
    or one that already has some of the migrations applied (for DBAs / servers without the .NET SDK).
.EXAMPLE
    .\db-generate-schema-script.ps1
#>
. (Join-Path $PSScriptRoot '_common.ps1')

$output = Join-Path $SqlFolder '001_Schema_idempotent.sql'
Push-Location $BackendRoot
try {
    Invoke-Native dotnet @('tool', 'restore')
    Invoke-Native dotnet @('dotnet-ef', 'migrations', 'script', '--idempotent', '--project', 'HRManagement.API', '--output', $output)
}
finally { Pop-Location }

# sqlcmd starts sessions with QUOTED_IDENTIFIER OFF, which makes the filtered unique index on
# Users.EmployeeId fail. Prepend the required SET options so the script works in sqlcmd and SSMS alike.
$header = "SET QUOTED_IDENTIFIER ON;`r`nSET ANSI_NULLS ON;`r`nGO`r`n`r`n"
$body = [System.IO.File]::ReadAllText($output)
[System.IO.File]::WriteAllText($output, $header + $body, (New-Object System.Text.UTF8Encoding $true))
Write-Host "Written $output"
