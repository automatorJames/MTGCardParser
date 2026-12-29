<#
.SYNOPSIS
    Stops and removes the MTGWorld service. Leaves its files (C:\MTGWorld), the saved games (the World tables of the Magic database) and its
    matches and logs (%LOCALAPPDATA%\MTGDuel\world-published) alone. The tunnel's public hostname is taken away at Cloudflare.
#>
$ErrorActionPreference = 'Stop'

$serviceName = 'MTGWorld'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Run this from an elevated PowerShell.' }

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if (-not $service) {
    Write-Host "There's no $serviceName service."
    return
}
if ($service.Status -ne 'Stopped') {
    Stop-Service -Name $serviceName
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(60))
}
sc.exe delete $serviceName | Out-Host
Write-Host "Removed $serviceName."
