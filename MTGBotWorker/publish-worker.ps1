<#
.SYNOPSIS
    Publishes the MTG bot worker as one self-contained exe (no .NET install needed to run the service itself), with its
    install scripts, ready to copy to a machine.

.EXAMPLE
    .\MTGBotWorker\publish-worker.ps1                 # into MTGBotWorker\bin\Publish\win-x64
#>
param(
    [string]$Output = ''
)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
if (-not $Output) { $Output = Join-Path $project 'bin\Publish\win-x64' }

# Without the git commit in its version, the exe is the same bytes until its code changes: its hash is its version.
dotnet publish (Join-Path $project 'MTGBotWorker.csproj') -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeSourceRevisionInInformationalVersion=false -o $Output
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }
Copy-Item (Join-Path $project 'Install\*.ps1') $Output -Force
Get-ChildItem $Output -Include *.pdb, web.config, *.staticwebassets.endpoints.json -Recurse | Remove-Item -Force
Write-Host "Published to $Output"
