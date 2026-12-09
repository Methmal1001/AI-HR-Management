<#
.SYNOPSIS
    Applies pending EF Core migrations to the database configured for the given environment.
.EXAMPLE
    .\db-update.ps1
#>
param([string]$Environment = 'Development')

. (Join-Path $PSScriptRoot '_common.ps1')

Push-Location $BackendRoot
try {
    $env:ASPNETCORE_ENVIRONMENT = $Environment
    Invoke-Native dotnet @('tool', 'restore')
    Invoke-Native dotnet @('dotnet-ef', 'database', 'update', '--project', 'HRManagement.API')
}
finally { Pop-Location }
