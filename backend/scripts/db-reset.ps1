<#
.SYNOPSIS
    DEVELOPMENT ONLY: drops the database, recreates it from the migrations and re-seeds the sample data.
.DESCRIPTION
    All data in the database is permanently deleted. PowerShell asks for confirmation unless -Confirm:$false is given.
.EXAMPLE
    .\db-reset.ps1
#>
[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param([string]$Environment = 'Development')

. (Join-Path $PSScriptRoot '_common.ps1')

if ($Environment -ne 'Development') { throw 'db-reset.ps1 may only be used with the Development environment.' }

if ($PSCmdlet.ShouldProcess("database configured for '$Environment'", 'DROP and recreate with sample data')) {
    Push-Location $BackendRoot
    try {
        $env:ASPNETCORE_ENVIRONMENT = $Environment
        Invoke-Native dotnet @('tool', 'restore')
        Invoke-Native dotnet @('dotnet-ef', 'database', 'drop', '--force', '--project', 'HRManagement.API')
    }
    finally { Pop-Location }
    & (Join-Path $PSScriptRoot 'db-seed.ps1') -Environment $Environment
}
