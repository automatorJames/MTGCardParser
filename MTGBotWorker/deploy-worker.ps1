<#
.SYNOPSIS
    Packages the MTG bot worker for a machine's first install, or pushes a new worker build to an installed one.

.DESCRIPTION
    -Package (first time only): publishes into MTGBotWorker\bin\Publish\<computer>, with a settings.json holding the
    machine's API key (made the first time, and kept on this PC in %LocalAppData%\MTGBotWorker\keys.json, which is also
    where the arena finds its workers). Copy that folder to the machine and run install-service.ps1 from it there,
    elevated.

    Without -Package: publishes and pushes the new worker build to the installed service over HTTP, using that key, then
    waits for it to restart on the new build. Only the worker itself needs this: bot code goes with each job.

.EXAMPLE
    .\MTGBotWorker\deploy-worker.ps1 -ComputerName OMEN -Package
    .\MTGBotWorker\deploy-worker.ps1 -ComputerName OMEN
#>
param(
    [Parameter(Mandatory)][string]$ComputerName,
    [int]$Port = 8677,
    [switch]$Package,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$keysFile = Join-Path $env:LOCALAPPDATA 'MTGBotWorker\keys.json'
$keys = [ordered]@{}
if (Test-Path $keysFile) { (Get-Content $keysFile -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $keys[$_.Name] = $_.Value } }

$output = Join-Path $project "bin\Publish\$ComputerName"
& (Join-Path $project 'publish-worker.ps1') -Output $output | Out-Host
$exe = Join-Path $output 'MTGBotWorker.exe'
$version = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant().Substring(0, 12)

if ($Package) {
    if (-not $keys[$ComputerName]) {
        $bytes = New-Object byte[] 24
        [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
        $keys[$ComputerName] = [Convert]::ToBase64String($bytes).Replace('+', '-').Replace('/', '_')
        New-Item -ItemType Directory -Force (Split-Path $keysFile) | Out-Null
        $keys | ConvertTo-Json | Set-Content -Encoding utf8 $keysFile
    }
    @{ Urls = "http://0.0.0.0:$Port"; Worker = @{ ApiKey = $keys[$ComputerName] } } | ConvertTo-Json -Depth 3 | Set-Content -Encoding utf8 (Join-Path $output 'settings.json')
    Write-Host ""
    Write-Host "Packaged for $ComputerName in $output"
    Write-Host "Copy that folder to $ComputerName and run install-service.ps1 from it there, in an elevated PowerShell."
    Write-Host "Its key is the $ComputerName entry in $keysFile; the arena (workers=1) uses every machine listed there."
    return
}

if (-not $keys[$ComputerName]) { throw "No API key for $ComputerName in $keysFile. Package and install it first (-Package)." }
$base = "http://${ComputerName}:$Port"
Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromMinutes(10)
$http.DefaultRequestHeaders.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $keys[$ComputerName])

function Get-WorkerVersion {
    try { ($http.GetStringAsync("$base/api/health").GetAwaiter().GetResult() | ConvertFrom-Json).version } catch { $null }
}

$running = Get-WorkerVersion
if ($running -eq $version -and -not $Force) { Write-Host "$ComputerName already runs this build ($version)."; return }
Write-Host "Pushing $version to $ComputerName (running $(if ($running) { $running } else { 'nothing that answers' }))..."
$stream = [IO.File]::OpenRead($exe)
try {
    $content = New-Object System.Net.Http.StreamContent($stream)
    $response = $http.PostAsync("$base/api/admin/update", $content).GetAwaiter().GetResult()
    $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    if (-not $response.IsSuccessStatusCode) { throw "$ComputerName turned the update down ($([int]$response.StatusCode)): $body" }
}
finally { $stream.Dispose() }

Write-Host 'Waiting for it to restart...'
if ($Force) { for ($i = 0; $i -lt 15 -and (Get-WorkerVersion); $i++) { Start-Sleep -Milliseconds 500 } }
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Seconds 2
    if ((Get-WorkerVersion) -eq $version) { Write-Host "$ComputerName now runs $version."; return }
}
throw "$ComputerName didn't come back on $version within a minute. On $ComputerName, Event Viewer > Application (MTGBotWorker) shows why; the .exe.old in its install folder is the previous build."
