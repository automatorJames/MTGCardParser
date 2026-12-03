<#
.SYNOPSIS
    Removes the MTG bot worker service and its firewall rule. The install folder (bundles and job output in data\) is
    left, to delete by hand.
#>
$ErrorActionPreference = 'Stop'
$name = 'MTGBotWorker'
$service = Get-Service $name -ErrorAction SilentlyContinue
if ($service) {
    if ($service.Status -ne 'Stopped') { Stop-Service $name -Force; $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30)) }
    sc.exe delete $name | Out-Null
}
Get-NetFirewallRule -DisplayName 'MTG bot worker' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
Write-Host "Removed $name."
