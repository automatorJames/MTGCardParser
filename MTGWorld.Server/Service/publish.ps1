<#
.SYNOPSIS
    Publishes the overworld game to one folder, from which one program serves all of it, page included, at one address, without
    vite and without the repository's bin folders. It builds the client and a Release publish to <Root>\stage while whatever runs
    still serves, stops the published copy if it is running (and nothing else), copies the build into <Root>\app, and starts it
    again if it was running or -Start is given. It installs nothing: there is no service, and it asks for no rights.

.PARAMETER Root
    Where the published game lives (default C:\MTGWorld).

.PARAMETER Port
    Where it is served (default 5395). 5391 and 5392 are the development page's and server's, 5380 and 5385 the duel server's.

.PARAMETER Start
    Start it afterwards, even if it wasn't running. It runs in a window of its own, minimized, until that is closed or Windows is.

.PARAMETER NoStart
    Leave it stopped afterwards, even if it was running.

.EXAMPLE
    .\MTGWorld.Server\Service\publish.ps1 -Start        # then http://localhost:5395
#>
param(
    [string]$Root = 'C:\MTGWorld',
    [ValidateRange(1024, 65535)][int]$Port = 5395,
    [switch]$Start,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

if ($Port -in 5380, 5385, 5391, 5392) { throw "Port $Port is another server's." }
$project = Resolve-Path (Join-Path $PSScriptRoot '..')
$repo = Resolve-Path (Join-Path $project '..')
$client = Join-Path $repo 'MTGWorld.Client'
$app = Join-Path $Root 'app'
$exe = Join-Path $app 'MTGWorld.Server.exe'
$stage = Join-Path $Root 'stage'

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

# What it can't work out for itself away from the repository: the commit that game logs record. Its duels in progress are kept
# apart from a development server's (OVERWORLD_FOLDER does the same for that), so that each takes up only its own; the players,
# their cards and coins are in the one database and the same for both. It runs as Production, so this file lies over the others.
$commit = (git -C $repo rev-parse HEAD).Trim()
if (git -C $repo status --porcelain --untracked-files=no) { $commit += '+dirty' }
$data = Join-Path $env:LOCALAPPDATA 'MTGDuel\world-published'
$production = [ordered]@{
    Urls = "http://localhost:$Port"
    Duel = [ordered]@{
        DecksFolder   = (Join-Path $repo 'decks')
        SourceRoot    = "$repo"
        EngineCommit  = $commit
        MatchesFolder = (Join-Path $data 'matches')
        LogsFolder    = (Join-Path $data 'games')
    }
}
$production | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $stage 'appsettings.Production.json') -Encoding utf8

# By its path, so that no other copy of the server is touched.
$running = @(Get-CimInstance Win32_Process -Filter "Name='MTGWorld.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe })
foreach ($process in $running) {
    Write-Host "Stopping the published game (process $($process.ProcessId))..."
    Stop-Process -Id $process.ProcessId -Force
    Wait-Process -Id $process.ProcessId -Timeout 30 -ErrorAction SilentlyContinue
}

New-Item -ItemType Directory -Force -Path $app | Out-Null
Write-Host "Copying the build to $app..."
# A mirror: the client's old bundles go. robocopy: 0-7 is success, 8+ failure.
robocopy $stage $app /MIR /R:20 /W:1 /NJH /NJS /NP /NFL /NDL | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Copying the build to $app failed (robocopy $LASTEXITCODE). Run the publish again." }
$global:LASTEXITCODE = 0

if ($NoStart -or -not ($Start -or $running.Count -gt 0)) {
    Write-Host "Published $commit. To play: start $exe and open http://localhost:$Port"
    return
}
$startwatch = [Diagnostics.Stopwatch]::StartNew()
# Its folder is where it looks for its page and its settings; and whoever publishes may be set up for development.
$was = $env:ASPNETCORE_ENVIRONMENT
$env:ASPNETCORE_ENVIRONMENT = 'Production'
try { $started = Start-Process -FilePath $exe -WorkingDirectory $app -WindowStyle Minimized -PassThru }
finally { $env:ASPNETCORE_ENVIRONMENT = $was }
$serving = $false
while (-not $serving -and -not $started.HasExited -and $startwatch.Elapsed.TotalSeconds -lt 90) {
    try { Invoke-RestMethod "http://localhost:$Port/api/world/players" -TimeoutSec 5 | Out-Null; $serving = $true }
    catch { Start-Sleep -Milliseconds 250 }
}
if ($serving) { Write-Host ("Serving $commit on http://localhost:$Port after {0:0.0} s (process $($started.Id))." -f $startwatch.Elapsed.TotalSeconds) }
elseif ($started.HasExited) { throw "The published game stopped as it started ($($started.ExitCode)). Start $exe in a console to see why." }
else { Write-Warning "The published game isn't answering on port $Port after 90 s." }
