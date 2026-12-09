<#
.SYNOPSIS
    Applies migrations and inserts the fictional sample data (idempotent: re-running adds nothing new).
.DESCRIPTION
    Runs `dotnet run -- --seed` in HRManagement.API. Sample user accounts are only created when
    Seed:SampleUserPassword is configured (appsettings.Development.json, or env var Seed__SampleUserPassword).
.EXAMPLE
    .\db-seed.ps1
#>
param([string]$Environment = 'Development')

. (Join-Path $PSScriptRoot '_common.ps1')

Push-Location $ApiProject
try {
    $env:ASPNETCORE_ENVIRONMENT = $Environment
    Invoke-Native dotnet @('run', '--no-launch-profile', '--', '--seed')
}
finally { Pop-Location }
