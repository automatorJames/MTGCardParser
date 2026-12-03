<#
.SYNOPSIS
    Installs the MTG bot worker as a Windows service. Needed once: after that, deploy-worker.ps1 pushes new worker builds,
    and bot code goes with each job.

.DESCRIPTION
    Run from the folder deploy-worker.ps1 -Package made, in an elevated PowerShell on the machine. It:
    - installs the .NET 10 runtime with winget if the machine hasn't got it (jobs run framework-dependent builds of
      ConsoleUtility; the worker itself is self-contained);
    - copies the worker to -InstallDir with its settings.json (its API key included);
    - registers the MTGBotWorker service (automatic start, restarted if it stops unexpectedly, which is also how updates
      restart it), running as LocalService;
    - opens the worker's port to the local subnet only, starts it and checks it answers.

    Jobs run at normal priority (below normal, Windows treats them as background work and gives them a fraction of the
    cores); -LowPriority runs them below normal anyway. -Jobs is how many jobs
    run at once (2 by default: an arena runs two on each machine, each playing half its games).

.EXAMPLE
    .\install-service.ps1
    .\install-service.ps1 -InstallDir D:\MTGBotWorker -LowPriority
#>
param(
    [string]$InstallDir = 'C:\MTGBotWorker',
    [int]$Jobs = 2,
    [switch]$LowPriority
)
$ErrorActionPreference = 'Stop'
$name = 'MTGBotWorker'
$displayName = 'MTG bot worker'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this from an elevated PowerShell (Run as administrator).'
}
$source = $PSScriptRoot
if (-not (Test-Path (Join-Path $source "$name.exe"))) {
    throw "$name.exe isn't beside this script. Run it from the folder deploy-worker.ps1 -Package made."
}

# The jobs' runtime: machine-wide, where a LocalService process finds it.
$runtimes = & "$env:ProgramFiles\dotnet\dotnet.exe" --list-runtimes 2>$null
if (-not ($runtimes | Where-Object { $_ -match '^Microsoft\.NETCore\.App 10\.' })) {
    Write-Host 'Installing the .NET 10 runtime (winget)...'
    winget install --id Microsoft.DotNet.Runtime.10 --exact --scope machine --accept-source-agreements --accept-package-agreements --silent
    $runtimes = & "$env:ProgramFiles\dotnet\dotnet.exe" --list-runtimes 2>$null
    if (-not ($runtimes | Where-Object { $_ -match '^Microsoft\.NETCore\.App 10\.' })) {
        throw 'The .NET 10 runtime still isn''t installed. Install it for all users (https://dotnet.microsoft.com/download/dotnet/10.0) and run this again.'
    }
}

$service = Get-Service $name -ErrorAction SilentlyContinue
if ($service -and $service.Status -ne 'Stopped') {
    Write-Host "Stopping $name..."
    Stop-Service $name -Force
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

New-Item -ItemType Directory -Force $InstallDir | Out-Null
$settings = Join-Path $InstallDir 'settings.json'
if ((Resolve-Path $source).Path.TrimEnd('\') -ine (Resolve-Path $InstallDir).Path.TrimEnd('\')) {
    Write-Host "Copying to $InstallDir..."
    # Settings already there win over the package's.
    Get-ChildItem $source -File | Where-Object { $_.Name -ne 'settings.json' -or -not (Test-Path $settings) } | Copy-Item -Destination $InstallDir -Force
}
if (-not (Test-Path $settings)) { throw "No settings.json in the package. Make it with deploy-worker.ps1 -Package." }
$config = Get-Content $settings -Raw | ConvertFrom-Json
if (-not $config.Worker) { $config | Add-Member Worker ([pscustomobject]@{}) }
$config.Worker | Add-Member Jobs $Jobs -Force
$config.Worker | Add-Member LowPriority ([bool]$LowPriority) -Force
$config | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 $settings
$port = ([Uri]($config.Urls -replace '0\.0\.0\.0', 'localhost')).Port
# The service replaces its own exe when updated, and keeps bundles and job output in data\.
icacls $InstallDir /grant 'NT AUTHORITY\LocalService:(OI)(CI)M' /T /Q | Out-Null

if (-not [Diagnostics.EventLog]::SourceExists($name)) { New-EventLog -LogName Application -Source $name }

$binPath = "`"$(Join-Path $InstallDir "$name.exe")`""
if (-not $service) {
    Write-Host "Registering the $name service..."
    New-Service -Name $name -BinaryPathName $binPath -DisplayName $displayName `
        -Description 'Plays bot-training games (MTGCardParser arenas) for a coordinating machine.' -StartupType Automatic | Out-Null
}
else {
    sc.exe config $name binPath= $binPath start= auto | Out-Null
}
sc.exe config $name obj= 'NT AUTHORITY\LocalService' password= '' | Out-Null
# Start it again 5 s after it stops unexpectedly (a crash, or an update), then 30 s, then every minute.
sc.exe failure $name reset= 86400 actions= restart/5000/restart/30000/restart/60000 | Out-Null
sc.exe failureflag $name 1 | Out-Null

Get-NetFirewallRule -DisplayName $displayName -ErrorAction SilentlyContinue | Remove-NetFirewallRule
Write-Host "Opening TCP $port in the firewall to the local subnet..."
New-NetFirewallRule -DisplayName $displayName -Direction Inbound -Protocol TCP -LocalPort $port -Profile Any -RemoteAddress LocalSubnet -Action Allow | Out-Null

Write-Host "Starting $name..."
Start-Service $name
Start-Sleep -Seconds 3
try {
    $health = Invoke-RestMethod "http://localhost:$port/api/health" -Headers @{ Authorization = "Bearer $($config.Worker.ApiKey)" } -TimeoutSec 20
    Write-Host "Done. Worker $($health.version) on $($health.machine), $($health.cores) cores."
}
catch {
    Write-Host "Done, but it isn't answering yet ($($_.Exception.Message)). Event Viewer > Application ($name) says why."
}
