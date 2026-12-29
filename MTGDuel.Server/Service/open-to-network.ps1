<#
.SYNOPSIS
    Opens the installed MTGDuel service to the local network, or closes it again (see README.md). Run it once, from an
    elevated PowerShell; no password needed.

.DESCRIPTION
    The service listens on every network interface instead of localhost only, and a firewall rule lets in devices on the
    local subnet, on its port only (as ChessTrainer's does). The assistant, playtest runs and /mcp still answer this
    computer only (HereOnly.cs). The service is restarted; matches in progress resume.

.PARAMETER AllowOnPublicNetwork
    Also open the port while Windows calls the network Public (still only to the local subnet). Windows calls a network
    Public until told otherwise, so a home network often is.

.PARAMETER Close
    Back to localhost only, the firewall rule removed.

.EXAMPLE
    .\MTGDuel.Server\Service\open-to-network.ps1 -AllowOnPublicNetwork
#>
param(
    [switch]$AllowOnPublicNetwork,
    [switch]$Close
)

$ErrorActionPreference = 'Stop'

$serviceName = 'MTGDuel'
$ruleName = 'MTG Duel (local network)'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Run this from an elevated PowerShell.' }

$service = Get-CimInstance Win32_Service -Filter "Name='$serviceName'"
if (-not $service) { throw "There's no $serviceName service. Run install-service.ps1 first." }
if ($service.PathName -notmatch '--urls http://(?:localhost|\*):(\d+)') { throw "Don't know the port of the $serviceName service: $($service.PathName)" }
$port = [int]$Matches[1]
$at = if ($Close) { 'localhost' } else { '*' }
$path = $service.PathName -replace '--urls http://(?:localhost|\*):\d+', "--urls http://${at}:$port"

Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue | Remove-NetFirewallRule
if ($path -ne $service.PathName) {
    # (Through CIM: only the path changes, not the account or its password.)
    $changed = Invoke-CimMethod -InputObject $service -MethodName Change -Arguments @{ PathName = $path }
    if ($changed.ReturnValue -ne 0) { throw "Couldn't change the $serviceName service (Win32_Service.Change $($changed.ReturnValue))." }
    if ($service.State -eq 'Running') {
        Stop-Service $serviceName
        (Get-Service $serviceName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(60))
        # The process outlives the moment the service reports Stopped by a second or two, and holds the port.
        Wait-Process -Id $service.ProcessId -Timeout 30 -ErrorAction SilentlyContinue
        Start-Service $serviceName
        (Get-Service $serviceName).WaitForStatus('Running', [TimeSpan]::FromSeconds(60))
    }
}

if ($Close) {
    Write-Host "$serviceName serves http://localhost:$port only."
    return
}

$profiles = if ($AllowOnPublicNetwork) { 'Domain', 'Private', 'Public' } else { 'Domain', 'Private' }
New-NetFirewallRule -DisplayName $ruleName -Description 'The duel server (MTGDuel.Server\Service\README.md)' -Direction Inbound -Action Allow `
    -Protocol TCP -LocalPort $port -RemoteAddress LocalSubnet -Profile $profiles | Out-Null

Write-Host "$serviceName is open to the local network. From another machine:"
Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } | ForEach-Object {
    Write-Host "    http://$($_.IPv4Address.IPAddress):$port"
}
Write-Host "    http://${env:COMPUTERNAME}:$port (if the network resolves names)"
$public = @(Get-NetConnectionProfile | Where-Object { $_.NetworkCategory -eq 'Public' })
if ($public.Count -gt 0 -and -not $AllowOnPublicNetwork) {
    Write-Warning ("Windows calls $(($public | ForEach-Object { "'$($_.InterfaceAlias)'" }) -join ', ') a Public network, where the firewall rule doesn't " +
        "apply, so other machines can't reach the server yet. If this is your home network, run this again with -AllowOnPublicNetwork, or make the network Private: " +
        "Set-NetConnectionProfile -InterfaceAlias '$($public[0].InterfaceAlias)' -NetworkCategory Private (elevated).")
}
