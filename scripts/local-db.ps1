#Requires -Version 7
<#
Sets up the local PostgreSQL and points the API at it. Safe to run again, and
needed again after pulling a new migration.

It never connects to Supabase's database, and it prints no password.
#>
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$envFile = Join-Path $root '.env'
$apiProject = Join-Path $root 'backend/src/PayCore.Api'
$infrastructure = Join-Path $root 'backend/src/PayCore.Infrastructure'

# PowerShell does not stop when a program fails, so each one is checked.
function Assert-Succeeded([string]$step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed (exit code $LASTEXITCODE)." }
}

function New-Password {
    [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
}

# Returns the password from .env, adding a random one the first time.
function Get-Password([string]$name) {
    if (Test-Path $envFile) {
        $line = Get-Content $envFile | Where-Object { $_ -match "^$name=(.+)$" } | Select-Object -First 1
        if ($line) { return $line.Substring($name.Length + 1) }
    }
    $password = New-Password
    Add-Content $envFile "$name=$password"
    return $password
}

$ownerPassword = Get-Password 'PAYCORE_DB_OWNER_PASSWORD'
$appPassword = Get-Password 'PAYCORE_DB_APP_PASSWORD'
# 127.0.0.1, not localhost: Windows tries IPv6 first, where nothing listens, and waits.
$server = 'Host=127.0.0.1;Port=5433;Database=paycore'

Push-Location $root
try {
    Write-Host '1/5 Starting PostgreSQL...'
    docker compose up --detach --wait db
    Assert-Succeeded 'Starting the database (is Docker running?)'

    Write-Host '2/5 Applying migrations...'
    Push-Location (Join-Path $root 'backend')
    $env:PAYCORE_MIGRATIONS_CONNECTION = "$server;Username=postgres;Password=$ownerPassword"
    try {
        dotnet tool restore
        Assert-Succeeded 'Restoring dotnet-ef'
        dotnet ef database update --project $infrastructure --startup-project $infrastructure
        Assert-Succeeded 'Applying migrations'
    }
    finally {
        Remove-Item Env:PAYCORE_MIGRATIONS_CONNECTION
        Pop-Location
    }

    Write-Host '3/5 Creating the API role...'
    $psql = 'compose', 'exec', '-T', 'db', 'psql', '-U', 'postgres', '-d', 'paycore', '-q', '-v', 'ON_ERROR_STOP=1'
    $exists = "SELECT 1 FROM pg_roles WHERE rolname = 'paycore_app'" | docker @psql -tA
    Assert-Succeeded 'Looking for the role'
    if (-not $exists) {
        $script = Get-Content (Join-Path $root 'docs/database/app-role.sql') -Raw
        $script.Replace('CHANGE_ME', $appPassword) | docker @psql
        Assert-Succeeded 'Creating the role'
    }
    # Keeps the role's password in step with .env.
    "ALTER ROLE paycore_app PASSWORD '$appPassword'" | docker @psql
    Assert-Succeeded "Setting the role's password"

    Write-Host '4/5 Applying permissions...'
    docker @psql -f /scripts/app-grants.sql
    Assert-Succeeded 'Applying permissions'

    Write-Host '5/5 Pointing the API at the local database...'
    $secrets = @{}
    foreach ($line in (dotnet user-secrets list --project $apiProject)) {
        if ($line -match '^(.+?) = (.*)$') { $secrets[$Matches[1]] = $Matches[2] }
    }
    Assert-Succeeded 'Reading user secrets'

    $new = @{ 'ConnectionStrings:PayCore' = "$server;Username=paycore_app;Password=$appPassword" }
    $current = $secrets['ConnectionStrings:PayCore']
    # Keep a remote connection string (Supabase) under another name before replacing it.
    if ($current -and $current -notmatch 'Host=(localhost|127\.0\.0\.1)\b' -and -not $secrets['ConnectionStrings:PayCoreSupabase']) {
        $new['ConnectionStrings:PayCoreSupabase'] = $current
        Write-Host '    Your previous connection string is kept as ConnectionStrings:PayCoreSupabase.'
    }
    # Sent on standard input, so no password appears in the process list.
    $new | ConvertTo-Json | dotnet user-secrets set --project $apiProject | Out-Null
    Assert-Succeeded 'Saving user secrets'
}
finally {
    Pop-Location
}

Write-Host 'Done. The API now uses the local database on port 5433.'
