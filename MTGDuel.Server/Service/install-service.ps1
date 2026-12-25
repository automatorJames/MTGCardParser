<#
.SYNOPSIS
    Installs the published duel server as a Windows service, MTGDuel (see README.md), and starts it. Run publish.ps1
    first, then this once, from an elevated PowerShell.

.DESCRIPTION
    The service runs as you (it asks for your Windows password): the server keeps its games, decks, reports and art in
    your %LOCALAPPDATA%\MTGDuel, reads the rules from your forge-study folder and the decks from this repository, and
    its debug assistant drives Claude Code with your Claude sign-in (%USERPROFILE%\.claude). That account is given the
    right to log on as a service, and may then start and stop MTGDuel without elevation (so publish.ps1 can, after
    every change). It serves http://localhost:<Port> only, until open-to-network.ps1 opens it to the local network.

.PARAMETER Root
    Where the published server lives (default C:\MTGDuel).

.PARAMETER Port
    The port it serves on, on localhost only (default 5385; a debugging session in Visual Studio uses 5380, so both can run).

.PARAMETER Manual
    Start the service only by hand rather than with Windows.

.PARAMETER NoStart
    Install it without starting it.
#>
param(
    [string]$Root = 'C:\MTGDuel',
    [int]$Port = 5385,
    [switch]$Manual,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

$serviceName = 'MTGDuel'
$exe = Join-Path $Root 'app\MTGDuel.Server.exe'
$account = "$env:USERDOMAIN\$env:USERNAME"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Run this from an elevated PowerShell.' }
if (-not (Test-Path $exe)) { throw "There's no $exe yet. Run MTGDuel.Server\Service\publish.ps1 first." }
if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) { throw "The $serviceName service already exists. To reinstall it, run uninstall-service.ps1 first." }

$credential = Get-Credential -UserName $account -Message "The $serviceName service runs as you: your Windows password"

# Anything already running the published exe by hand.
Get-CimInstance Win32_Process -Filter "Name='MTGDuel.Server.exe'" | Where-Object { $_.ExecutablePath -eq $exe } | ForEach-Object {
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

# Settings on the command line, laid over the published appsettings.json and appsettings.Production.json (which
# publish.ps1 writes): the port, on loopback only.
$binPath = "`"$exe`" --urls http://localhost:$Port"
New-Service -Name $serviceName -BinaryPathName $binPath -Credential $credential -StartupType ($(if ($Manual) { 'Manual' } else { 'Automatic' })) `
    -DisplayName 'MTG Duel server' -Description "The duel server, published (MTGDuel.Server\Service\README.md): http://localhost:$Port" | Out-Null
# Restart after a crash: twice a minute apart, then leave it; the count resets after a day.
sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000// | Out-Null

# The service logs to the Application event log under the app's name; only an admin can register that source.
if (-not [System.Diagnostics.EventLog]::SourceExists('MTGDuel.Server')) {
    New-EventLog -LogName Application -Source 'MTGDuel.Server'
}

# You may start and stop it without elevation (CC query config, LC query status, SW enumerate dependents, RP start,
# WP stop, LO interrogate, CR user control, RC read permissions).
$sid = (New-Object Security.Principal.NTAccount $account).Translate([Security.Principal.SecurityIdentifier]).Value
$sddl = (sc.exe sdshow $serviceName | Where-Object { $_ -match '\S' }) -join ''
$ace = "(A;;CCLCSWRPWPLOCRRC;;;$sid)"
$at = $sddl.IndexOf('S:')
sc.exe sdset $serviceName ($(if ($at -ge 0) { $sddl.Insert($at, $ace) } else { $sddl + $ace })) | Out-Null

Write-Host ""
if ($NoStart) {
    Write-Host "Installed $serviceName, running as ${account}, on http://localhost:$Port. It isn't started: start it"
    Write-Host "with Services, or Start-Service $serviceName (no elevation needed)."
}
else {
    Start-Service $serviceName
    (Get-Service $serviceName).WaitForStatus('Running', [TimeSpan]::FromSeconds(60))
    Write-Host "Installed and started $serviceName (as $account): http://localhost:$Port"
    Write-Host "Start / stop it with Start-Service / Stop-Service $serviceName (no elevation needed)."
}
