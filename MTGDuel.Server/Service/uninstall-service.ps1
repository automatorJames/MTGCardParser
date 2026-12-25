<#
.SYNOPSIS
    Stops and removes the MTGDuel service and its firewall rule. Leaves its files (C:\MTGDuel) and your data (%LOCALAPPDATA%\MTGDuel) alone.
#>
$ErrorActionPreference = 'Stop'

$serviceName = 'MTGDuel'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Run this from an elevated PowerShell.' }

Get-NetFirewallRule -DisplayName 'MTG Duel (local network)' -ErrorAction SilentlyContinue | Remove-NetFirewallRule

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
