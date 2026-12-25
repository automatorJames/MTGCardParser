<#
.SYNOPSIS
    Publishes the duel server as the MTGDuel service (see README.md): builds the client and a Release publish to
    <Root>\stage while the old server still serves, then stops the service if it's running, copies the build into
    <Root>\app, and starts the service again if it was running. The server is down only for the copy and its own start;
    an open page reloads itself once the new one answers. A stopped service stays stopped. No elevation needed once
    install-service.ps1 has run.

.PARAMETER Root
    Where the published server lives (default C:\MTGDuel).

.PARAMETER NoStart
    Leave it stopped afterwards, even if it was running.

.EXAMPLE
    .\MTGDuel.Server\Service\publish.ps1
#>
param(
    [string]$Root = 'C:\MTGDuel',
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

$serviceName = 'MTGDuel'
$project = Resolve-Path (Join-Path $PSScriptRoot '..')
$repo = Resolve-Path (Join-Path $project '..')
$client = Join-Path $repo 'MTGDuel.Client'
$app = Join-Path $Root 'app'
$exe = Join-Path $app 'MTGDuel.Server.exe'
$stage = Join-Path $Root 'stage'

New-Item -ItemType Directory -Force -Path $Root, $stage | Out-Null

# Everything is built while the old server still serves: a build that fails leaves it running.
# The client first: it builds into the server's wwwroot, which the publish then carries.
Write-Host 'Building the client...'
Push-Location $client
try {
    npm run build --silent
    if ($LASTEXITCODE -ne 0) { throw "Building the client failed ($LASTEXITCODE)." }
}
finally {
    Pop-Location
}

# Built under <Root>\build rather than the projects' bin\, which Visual Studio may hold while debugging.
Write-Host "Publishing to $stage..."
dotnet publish (Join-Path $project 'MTGDuel.Server.csproj') -c Release -o $stage "-p:BaseOutputPath=$(Join-Path $Root 'build')\" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publish failed ($LASTEXITCODE)." }

# What the published server can't work out for itself away from the repository: the net decks and the source the
# assistant reads are the repository's, and the engine build game logs record is the commit published (+dirty when
# tracked files had changes). Its matches in progress are saved apart from a debugging session's (which shares the
# rest of %LOCALAPPDATA%\MTGDuel), so each resumes only its own. The service runs as Production, so this file lies
# over appsettings.json.
$commit = (git -C $repo rev-parse HEAD).Trim()
if (git -C $repo status --porcelain --untracked-files=no) { $commit += '+dirty' }
$production = [ordered]@{
    Duel = [ordered]@{
        DecksFolder  = (Join-Path $repo 'decks')
        SourceRoot   = "$repo"
        EngineCommit = $commit
        MatchesFolder = (Join-Path $env:LOCALAPPDATA 'MTGDuel\matches-service')
    }
}
$production | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $stage 'appsettings.Production.json') -Encoding utf8

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
# The service's process, by id: a non-elevated shell can't read a service process's path, and the process outlives
# the moment the service reports Stopped by a second or two (it would lock the files being replaced).
$servicePid = (Get-CimInstance Win32_Service -Filter "Name='$serviceName'" -ErrorAction SilentlyContinue).ProcessId
$running = @(Get-CimInstance Win32_Process -Filter "Name='MTGDuel.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe })
$wasRunning = ($service -and $service.Status -ne 'Stopped') -or $running.Count -gt 0
$live = 0
if ($service -and $service.Status -eq 'Running') {
    $port = if ((Get-CimInstance Win32_Service -Filter "Name='$serviceName'").PathName -match '--urls http://(?:localhost|\*):(\d+)') { [int]$Matches[1] }
    if ($port) {
        try { $live = @((Invoke-RestMethod "http://localhost:$port/api/matches" -TimeoutSec 5) | Where-Object { $_.here -and $_.phase -in 'playing', 'sideboarding' }).Count } catch { }
    }
}
# While the account the service signs in with is locked out (Windows does that for ten minutes after ten wrong passwords), the
# service couldn't start again: the page was down until the lock ended. So what runs is left running until then.
function Test-Lockout {
    $account = (Get-CimInstance Win32_Service -Filter "Name='$serviceName'" -ErrorAction SilentlyContinue).StartName
    if ($account -notmatch '^(\.|[^\\@]+)\\(.+)$' -or $Matches[1] -notin '.', $env:COMPUTERNAME) { return $false }
    try { return [bool]([ADSI]"WinNT://$env:COMPUTERNAME/$($Matches[2]),user").InvokeGet('IsAccountLocked') } catch { return $false }
}
if ($service -and $service.Status -ne 'Stopped' -and (Test-Lockout)) {
    Write-Host "The Windows account $serviceName signs in with is locked out: waiting for that to end before stopping anything (12 minutes at most)..."
    $locked = [Diagnostics.Stopwatch]::StartNew()
    while ((Test-Lockout) -and $locked.Elapsed.TotalMinutes -lt 12) { Start-Sleep -Seconds 10 }
    if (Test-Lockout) { throw "The account is still locked out. $serviceName runs on, on the old build; run the publish again later." }
}
if ($service -and $service.Status -ne 'Stopped') {
    Write-Host "Stopping $serviceName..."
    try {
        $service.Stop()
    }
    catch {
        throw "Couldn't stop $serviceName ($($_.Exception.GetBaseException().Message)). Run this elevated, or reinstall with install-service.ps1, which lets your account."
    }
    $stopwatch = [Diagnostics.Stopwatch]::StartNew()
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(60))
    # Until the process has gone (it outlives Stopped by a moment, holding its files): Wait-Process can't always open a
    # service's process, so ask until it's no longer there.
    if ($servicePid) {
        $gone = [Diagnostics.Stopwatch]::StartNew()
        while ((Get-Process -Id $servicePid -ErrorAction SilentlyContinue) -and $gone.Elapsed.TotalSeconds -lt 30) { Start-Sleep -Milliseconds 200 }
    }
    Write-Host ("Stopped in {0:0.0} s." -f $stopwatch.Elapsed.TotalSeconds)
}
# Anything else running the published exe (by path, so a debugging session isn't touched) would lock its files.
Get-CimInstance Win32_Process -Filter "Name='MTGDuel.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe } | ForEach-Object {
    Stop-Process -Id $_.ProcessId -Force
    Wait-Process -Id $_.ProcessId -Timeout 30 -ErrorAction SilentlyContinue
}

New-Item -ItemType Directory -Force -Path $app | Out-Null
Write-Host "Copying the build to $app..."
# A mirror: the client's old hashed bundles go. robocopy: 0-7 is success, 8+ failure.
robocopy $stage $app /MIR /R:20 /W:1 /NJH /NJS /NP /NFL /NDL | Out-Null
if ($LASTEXITCODE -ge 8) {
    $failed = $LASTEXITCODE
    # Never leave the server down for a failed copy: it starts again on what's there, and the publish can be run again.
    if ($service -and $wasRunning -and -not $NoStart) {
        try { $service.Start() } catch { }
    }
    throw "Copying the build to $app failed (robocopy $failed); $serviceName was started again on what's there. Run the publish again."
}
$global:LASTEXITCODE = 0

if (-not $service) {
    Write-Host "There's no $serviceName service yet: run MTGDuel.Server\Service\install-service.ps1 (elevated) next (see README.md)."
    return
}
if (-not $wasRunning -or $NoStart) {
    Write-Host "Leaving $serviceName stopped."
    return
}
Write-Host "Starting $serviceName again..."
$startwatch = [Diagnostics.Stopwatch]::StartNew()
# Windows gives a service 30 seconds to say it started, which a busy computer can use up: tried again, for it would
# otherwise stay stopped (its matches are saved and wait for the next start).
for ($try = 1; $try -le 4; $try++) {
    try {
        Start-Service -Name $serviceName -ErrorAction Stop
        break
    }
    catch {
        if ($try -eq 4) { throw "$serviceName didn't start ($($_.Exception.GetBaseException().Message)): start it again when the computer is less busy (Start-Service $serviceName)." }
        Write-Host "$serviceName didn't start in time; trying again..."
        Start-Sleep -Seconds 5
        $service.Refresh()
    }
}
$service.WaitForStatus('Running', [TimeSpan]::FromSeconds(60))
# Until it answers (the rules load before it serves): an open page reloads then.
$port = if ((Get-CimInstance Win32_Service -Filter "Name='$serviceName'").PathName -match '--urls http://(?:localhost|\*):(\d+)') { [int]$Matches[1] }
if ($port) {
    $serving = $false
    while (-not $serving -and $startwatch.Elapsed.TotalSeconds -lt 90) {
        try {
            Invoke-RestMethod "http://localhost:$port/api/build" -TimeoutSec 2 | Out-Null
            $serving = $true
        }
        catch {
            Start-Sleep -Milliseconds 250
        }
    }
    if ($serving) {
        Write-Host ("Serving $commit on http://localhost:$port after {0:0.0} s." -f $startwatch.Elapsed.TotalSeconds)
    }
    else {
        Write-Warning "$serviceName isn't answering on port $port after 90 s (the Application event log, source MTGDuel.Server, may say why)."
    }
}
if ($live -gt 0) {
    Write-Host "$live match(es) in progress were saved and resumed (from their game logs)."
}
