# Shared settings for the backend maintenance scripts. Dot-sourced by the other scripts; not run directly.
# Works in Windows PowerShell 5.1 and PowerShell 7.

$ErrorActionPreference = 'Stop'

$BackendRoot = Split-Path -Parent $PSScriptRoot
$ApiProject  = Join-Path $BackendRoot 'HRManagement.API'
$SqlFolder   = Join-Path $PSScriptRoot 'sql'

$DefaultServer   = 'ISDU02\SQLEXPRESS'
$DefaultDatabase = 'AI_HR_Management_DB'

function Invoke-Native {
    param([Parameter(Mandatory)][string]$Exe, [string[]]$Arguments = @())
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Exe exited with code $LASTEXITCODE" }
}

function New-HrSqlConnection {
    param([string]$Server = $DefaultServer, [string]$Database = $DefaultDatabase)
    $cs = "Server=$Server;Database=$Database;Integrated Security=True;TrustServerCertificate=True;"
    $conn = New-Object System.Data.SqlClient.SqlConnection $cs
    $conn.Open()
    return $conn
}
