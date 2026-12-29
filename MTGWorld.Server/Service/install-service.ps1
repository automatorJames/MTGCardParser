<#
.SYNOPSIS
    Installs the published overworld game as a Windows service, MTGWorld (see README.md), and starts it. Run publish.ps1 first, then
    this once, from an elevated PowerShell.

.DESCRIPTION
    The service runs as you (it asks for your Windows password): the players and their cards are in your SQL Server, its matches and
    logs in your %LOCALAPPDATA%\MTGDuel, and it reads the rules from your forge-study folder. That account is given the right to log on
    as a service, and may then start and stop MTGWorld without elevation (so publish.ps1 can, after every change). It listens on this
    computer only: on one port for you, and on another for the Cloudflare tunnel, where Cloudflare Access must have let a visitor in.

.PARAMETER Root
    Where the published game lives (default C:\MTGWorld).

.PARAMETER Manual
    Start the service only by hand rather than with Windows.

.PARAMETER NoStart
    Install it without starting it.
#>
param(
    [string]$Root = 'C:\MTGWorld',
    [switch]$Manual,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

$serviceName = 'MTGWorld'
$exe = Join-Path $Root 'app\MTGWorld.Server.exe'
$account = "$env:USERDOMAIN\$env:USERNAME"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Run this from an elevated PowerShell.' }
if (-not (Test-Path $exe)) { throw "There's no $exe yet. Run MTGWorld.Server\Service\publish.ps1 first." }
if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) { throw "The $serviceName service already exists. To reinstall it, run uninstall-service.ps1 first." }

$credential = Get-Credential -UserName $account -Message "The $serviceName service runs as you: your Windows password"

# Anything already running the published exe by hand.
Get-CimInstance Win32_Process -Filter "Name='MTGWorld.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe } | ForEach-Object {
    Stop-Process -Id $_.ProcessId -Force
    Wait-Process -Id $_.ProcessId -Timeout 30 -ErrorAction SilentlyContinue
}

# The right to log on as a service, which an account doesn't have by default.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
public static class LogonRight
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct LSA_UNICODE_STRING { public ushort Length; public ushort MaximumLength; public string Buffer; }
    [StructLayout(LayoutKind.Sequential)]
    struct LSA_OBJECT_ATTRIBUTES { public int Length; public IntPtr RootDirectory; public IntPtr ObjectName; public uint Attributes; public IntPtr SecurityDescriptor; public IntPtr SecurityQualityOfService; }
    [DllImport("advapi32.dll")] static extern uint LsaOpenPolicy(IntPtr system, ref LSA_OBJECT_ATTRIBUTES attributes, uint access, out IntPtr policy);
    [DllImport("advapi32.dll")] static extern uint LsaAddAccountRights(IntPtr policy, byte[] sid, LSA_UNICODE_STRING[] rights, uint count);
    [DllImport("advapi32.dll")] static extern uint LsaClose(IntPtr policy);
    [DllImport("advapi32.dll")] static extern int LsaNtStatusToWinError(uint status);
    public static void Grant(string account, string right)
    {
        var sid = (SecurityIdentifier)new NTAccount(account).Translate(typeof(SecurityIdentifier));
        var bytes = new byte[sid.BinaryLength];
        sid.GetBinaryForm(bytes, 0);
        var attributes = new LSA_OBJECT_ATTRIBUTES();
        IntPtr policy;
        uint status = LsaOpenPolicy(IntPtr.Zero, ref attributes, 0x00000800 | 0x00000010, out policy);
        if (status != 0) throw new System.ComponentModel.Win32Exception(LsaNtStatusToWinError(status));
        try
        {
            var name = new LSA_UNICODE_STRING { Buffer = right, Length = (ushort)(right.Length * 2), MaximumLength = (ushort)((right.Length + 1) * 2) };
            status = LsaAddAccountRights(policy, bytes, new[] { name }, 1);
            if (status != 0) throw new System.ComponentModel.Win32Exception(LsaNtStatusToWinError(status));
        }
        finally { LsaClose(policy); }
    }
}
'@
[LogonRight]::Grant($account, 'SeServiceLogonRight')

# Its ports and the rest are in appsettings.Production.json, which publish.ps1 writes beside it.
$binPath = "`"$exe`""
New-Service -Name $serviceName -BinaryPathName $binPath -Credential $credential -StartupType ($(if ($Manual) { 'Manual' } else { 'Automatic' })) `
    -DisplayName 'MTG Overworld' -Description 'The overworld game, published (MTGWorld.Server\Service\README.md)' | Out-Null
# Restart after a crash: twice a minute apart, then leave it; the count resets after a day.
sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000// | Out-Null

# The service logs to the Application event log under the app's name; only an admin can register that source.
if (-not [System.Diagnostics.EventLog]::SourceExists('MTGWorld.Server')) {
    New-EventLog -LogName Application -Source 'MTGWorld.Server'
}

# You may start and stop it without elevation (CC query config, LC query status, SW enumerate dependents, RP start,
# WP stop, LO interrogate, CR user control, RC read permissions).
$sid = (New-Object Security.Principal.NTAccount $account).Translate([Security.Principal.SecurityIdentifier]).Value
$sddl = (sc.exe sdshow $serviceName | Where-Object { $_ -match '\S' }) -join ''
$ace = "(A;;CCLCSWRPWPLOCRRC;;;$sid)"
$at = $sddl.IndexOf('S:')
sc.exe sdset $serviceName ($(if ($at -ge 0) { $sddl.Insert($at, $ace) } else { $sddl + $ace })) | Out-Null

Write-Host ""
$url = ((Get-Content (Join-Path $Root 'app\appsettings.Production.json') -Raw | ConvertFrom-Json).Urls -split ';')[0]
if ($NoStart) {
    Write-Host "Installed $serviceName, running as ${account}. It isn't started: Start-Service $serviceName (no elevation needed)."
}
else {
    Start-Service $serviceName
    (Get-Service $serviceName).WaitForStatus('Running', [TimeSpan]::FromSeconds(60))
    Write-Host "Installed and started $serviceName (as $account): $url"
    Write-Host "Start / stop it with Start-Service / Stop-Service $serviceName (no elevation needed)."
}
