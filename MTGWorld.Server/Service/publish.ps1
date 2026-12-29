<#
.SYNOPSIS
    Publishes the overworld game as the MTGWorld service (see README.md): one program serves all of it, page included. It builds the client
    and a Release publish to <Root>\stage while the old one still serves, then stops the service if it's running, copies the build into
    <Root>\app, and starts the service again if it was running. An open page keeps its game and loads itself anew once the new one answers;
    duels in progress are taken up again. A stopped service stays stopped. No elevation needed once install-service.ps1 has run.

.PARAMETER Root
    Where the published game lives (default C:\MTGWorld).

.PARAMETER Port
    Where it is served to this computer, which needs no signing in (default 5395).

.PARAMETER TunnelPort
    Where cloudflared connects to it (default 5393): whoever comes in there must have been let in by Cloudflare Access.

.PARAMETER NoStart
    Leave it stopped afterwards, even if it was running.

.EXAMPLE
    .\MTGWorld.Server\Service\publish.ps1
#>
param(
    [string]$Root = 'C:\MTGWorld',
    [ValidateRange(1024, 65535)][int]$Port = 5395,
    [ValidateRange(1024, 65535)][int]$TunnelPort = 5393,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

foreach ($taken in $Port, $TunnelPort) { if ($taken -in 5380, 5385, 5391, 5392) { throw "Port $taken is another server's." } }
if ($Port -eq $TunnelPort) { throw 'The tunnel needs a port of its own: by it the game tells visitors from you.' }
$serviceName = 'MTGWorld'
$project = Resolve-Path (Join-Path $PSScriptRoot '..')
$repo = Resolve-Path (Join-Path $project '..')
$client = Join-Path $repo 'MTGWorld.Client'
$app = Join-Path $Root 'app'
$exe = Join-Path $app 'MTGWorld.Server.exe'
$stage = Join-Path $Root 'stage'
$own = Join-Path $Root 'settings.json'

New-Item -ItemType Directory -Force -Path $Root, $stage | Out-Null

# Everything is built while the old one still serves: a build that fails leaves it running.
Write-Host 'Building the client...'
$page = Join-Path $Root 'page'
Push-Location $client
try {
    if (-not (Test-Path 'node_modules')) { npm ci --silent }
    # With the types checked, as in "npm run build", but not into the repository.
    npx tsc -b
    if ($LASTEXITCODE -ne 0) { throw "The client's types don't hold ($LASTEXITCODE)." }
    npx vite build --outDir $page --emptyOutDir --logLevel warn
    if ($LASTEXITCODE -ne 0) { throw "Building the client failed ($LASTEXITCODE)." }
}
finally {
    Pop-Location
}

# Built under <Root>\build rather than the projects' bin\, which Visual Studio or a server of the repository's may hold.
Write-Host "Publishing to $stage..."
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
dotnet publish (Join-Path $project 'MTGWorld.Server.csproj') -c Release -o $stage "-p:BaseOutputPath=$(Join-Path $Root 'build')\" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publish failed ($LASTEXITCODE)." }
# The duel server's own page may come along with its code, and what lies in the project's bin does: neither is wanted, and the
# game's page takes the place of the one.
$www = Join-Path $stage 'wwwroot'
foreach ($folder in $www, (Join-Path $stage 'bin')) { if (Test-Path $folder) { Remove-Item -Recurse -Force $folder } }
Copy-Item -Recurse $page $www

# What it can't work out for itself away from the repository: the commit that game logs record, and its ports. Its duels in progress are
# kept apart from a development server's (OVERWORLD_FOLDER does the same for that), so that each takes up only its own; the players, their
# cards and coins are in the one database and the same for both. It runs as Production, so this file lies over the others.
$commit = (git -C $repo rev-parse HEAD).Trim()
if (git -C $repo status --porcelain --untracked-files=no) { $commit += '+dirty' }
$data = Join-Path $env:LOCALAPPDATA 'MTGDuel\world-published'
$production = [ordered]@{
    Urls = "http://localhost:$Port;http://127.0.0.1:$TunnelPort"
    SettingsFile = $own
    Access = [ordered]@{ Port = $TunnelPort }
    Duel = [ordered]@{
        DecksFolder   = (Join-Path $repo 'decks')
        SourceRoot    = "$repo"
        EngineCommit  = $commit
        MatchesFolder = (Join-Path $data 'matches')
        LogsFolder    = (Join-Path $data 'games')
    }
}
$production | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $stage 'appsettings.Production.json') -Encoding utf8
# Who is let in from outside is this computer's own business: made once, never overwritten, and read again whenever it changes.
if (-not (Test-Path $own)) {
    [ordered]@{ Access = [ordered]@{ Team = ''; Audience = ''; Owner = '' } } | ConvertTo-Json | Set-Content -Path $own -Encoding utf8
    Write-Host "Made $own, in which nobody is let in from outside yet (see README.md)."
}

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
# The service's process, by id: a non-elevated shell can't read a service process's path, and the process outlives
# the moment the service reports Stopped by a second or two (it would lock the files being replaced).
$servicePid = (Get-CimInstance Win32_Service -Filter "Name='$serviceName'" -ErrorAction SilentlyContinue).ProcessId
$running = @(Get-CimInstance Win32_Process -Filter "Name='MTGWorld.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe })
$wasRunning = ($service -and $service.Status -ne 'Stopped') -or $running.Count -gt 0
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
# Anything else running the published exe (by path, so no other copy of the server is touched) would lock its files.
Get-CimInstance Win32_Process -Filter "Name='MTGWorld.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe } | ForEach-Object {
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
    Write-Host "There's no $serviceName service yet: run MTGWorld.Server\Service\install-service.ps1 (elevated) next (see README.md)."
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
# Until it answers (the rules load before it serves): an open page loads itself anew then.
$serving = $false
while (-not $serving -and $startwatch.Elapsed.TotalSeconds -lt 90) {
    try { Invoke-RestMethod "http://localhost:$Port/api/build" -TimeoutSec 2 | Out-Null; $serving = $true }
    catch { Start-Sleep -Milliseconds 250 }
}
if ($serving) { Write-Host ("Serving $commit on http://localhost:$Port, and to the tunnel on $TunnelPort, after {0:0.0} s." -f $startwatch.Elapsed.TotalSeconds) }
else { Write-Warning "$serviceName isn't answering on port $Port after 90 s (the Application event log, source MTGWorld.Server, may say why)." }
