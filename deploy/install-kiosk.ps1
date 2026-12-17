<#
.SYNOPSIS
    FujiOS Kiosk Installation Script for Fujitsu ARROWS Tab Q506/ME
    Run as Administrator on target device

.DESCRIPTION
    Configures Windows for kiosk mode:
    - Sets FujiOS.Shell as Custom Shell (replaces explorer.exe)
    - Configures AutoLogon for kiosk user
    - Disables Fast Startup, Windows Update, Cortana, etc.
    - Sets High Performance power plan
    - Configures Firewall for local IPC only
    - Installs Windows Services (CAN, GPS, Power, Network, Update)
    - Creates desktop shortcuts and scheduled tasks

.PARAMETER AppPath
    Path to FujiOS.Shell.exe (default: C:\Program Files\FujiOS\FujiOS.Shell.exe)

.PARAMETER KioskUser
    Username for auto-logon (default: kioskuser)

.PARAMETER KioskPassword
    Password for kiosk user (default: auto-generated)

.EXAMPLE
    .\install-kiosk.ps1 -AppPath "C:\FujiOS\FujiOS.Shell.exe"

.NOTES
    Requires Windows 10/11 Pro, Enterprise, or IoT Enterprise
    Run from elevated PowerShell
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory=$false)]
    [string]$AppPath = "C:\Program Files\FujiOS\FujiOS.Shell.exe",

    [Parameter(Mandatory=$false)]
    [string]$KioskUser = "kioskuser",

    [Parameter(Mandatory=$false)]
    [string]$KioskPassword = "",

    [Parameter(Mandatory=$false)]
    [switch]$SkipShell,

    [Parameter(Mandatory=$false)]
    [switch]$SkipServices,

    [Parameter(Mandatory=$false)]
    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# ============================================================
# Helper Functions
# ============================================================
function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    Write-Host "[$timestamp] [$Level] $Message"
}

function Test-Admin {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Set-Registry {
    param([string]$Path, [string]$Name, $Value, [string]$Type = "String")
    if (-not (Test-Path $Path)) { New-Item -Path $Path -Force | Out-Null }
    Set-ItemProperty -Path $Path -Name $Name -Value $Value -Type $Type -Force
    Write-Log "Registry: $Path\$Name = $Value"
}

# ============================================================
# Main Installation
# ============================================================
Write-Log "=== FujiOS Kiosk Installation Started ==="

if (-not (Test-Admin)) {
    Write-Log "ERROR: This script must be run as Administrator" "ERROR"
    exit 1
}

if (-not (Test-Path $AppPath)) {
    Write-Log "ERROR: App not found at $AppPath" "ERROR"
    exit 1
}

$appDir = Split-Path $AppPath
$version = (Get-Item $AppPath).VersionInfo.FileVersion

Write-Log "Installing FujiOS v$version from $AppPath"

# ----------------------------------------------------------
# 1. Create Kiosk User
# ----------------------------------------------------------
Write-Log "Creating kiosk user: $KioskUser"

if (-not $KioskPassword) {
    $KioskPassword = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 16 | ForEach-Object { [char]$_ })
    Write-Log "Generated password for $KioskUser (save this!): $KioskPassword" "WARN"
}

$existingUser = Get-LocalUser -Name $KioskUser -ErrorAction SilentlyContinue
if ($existingUser) {
    Write-Log "User $KioskUser exists, updating password"
    Set-LocalUser -Name $KioskUser -Password (ConvertTo-SecureString $KioskPassword -AsPlainText -Force)
}
else {
    New-LocalUser -Name $KioskUser -Password (ConvertTo-SecureString $KioskPassword -AsPlainText -Force) -Description "FujiOS Kiosk User" -PasswordNeverExpires:$true -UserMayNotChangePassword:$true
    Add-LocalGroupMember -Group "Administrators" -Member $KioskUser
    Write-Log "Created user $KioskUser and added to Administrators"
}

# ----------------------------------------------------------
# 2. Configure AutoLogon
# ----------------------------------------------------------
Write-Log "Configuring AutoLogon"
$regPath = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
Set-Registry $regPath "AutoAdminLogon" "1"
Set-Registry $regPath "DefaultUserName" $KioskUser
Set-Registry $regPath "DefaultPassword" $KioskPassword
Set-Registry $regPath "ForceAutoLogon" "1"

# ----------------------------------------------------------
# 3. Set Custom Shell (if not skipped)
# ----------------------------------------------------------
if (-not $SkipShell) {
    Write-Log "Setting Custom Shell to FujiOS.Shell.exe"
    Set-Registry $regPath "Shell" $AppPath
}

# ----------------------------------------------------------
# 4. Disable Fast Startup (critical for kiosk)
# ----------------------------------------------------------
Write-Log "Disabling Fast Startup"
powercfg /h off
Set-Registry "HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power" "HiberbootEnabled" 0 "DWord"

# ----------------------------------------------------------
# 5. Power Plan: High Performance, Never Sleep
# ----------------------------------------------------------
Write-Log "Configuring Power Plan"
powercfg /setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  # High Performance
powercfg /change monitor-timeout-ac 0
powercfg /change standby-timeout-ac 0
powercfg /change hibernate-timeout-ac 0
powercfg /change disk-timeout-ac 0

# ----------------------------------------------------------
# 6. Disable Windows Update (via GPO/Registry)
# ----------------------------------------------------------
Write-Log "Disabling Windows Update"
$wuPath = "HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"
Set-Registry $wuPath "NoAutoUpdate" 1 "DWord"
Set-Registry $wuPath "AUOptions" 1 "DWord"  # 1 = Never check
Set-Registry "HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings" "FlightSettingsMaxPauseDays" 3650 "DWord"

# Disable Update Orchestrator Service
Set-Service -Name "UsoSvc" -StartupType Disabled -ErrorAction SilentlyContinue
Set-Service -Name "wuauserv" -StartupType Disabled -ErrorAction SilentlyContinue
Set-Service -Name "WaaSMedicSvc" -StartupType Disabled -ErrorAction SilentlyContinue

# ----------------------------------------------------------
# 7. Disable Unwanted Windows Features
# ----------------------------------------------------------
Write-Log "Disabling Cortana, Edge, Tips, GameBar, etc."

# Cortana
Set-Registry "HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search" "AllowCortana" 0 "DWord"

# Edge
Set-Registry "HKLM:\SOFTWARE\Policies\Microsoft\Edge" "AutoLaunchProtocolsAtStartup" 0 "DWord"
Set-Registry "HKLM:\SOFTWARE\Policies\Microsoft\Edge" "RestoreOnStartup" 0 "DWord"

# Tips
Set-Registry "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" "SubscribedContent-310093Enabled" 0 "DWord"
Set-Registry "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" "SoftLandingEnabled" 0 "DWord"

# Game Bar
Set-Registry "HKCU:\SOFTWARE\Microsoft\GameBar" "AllowAutoGameMode" 0 "DWord"
Set-Registry "HKCU:\SOFTWARE\Microsoft\GameBar" "ShowStartupPanel" 0 "DWord"

# Lock Screen
Set-Registry "HKLM:\SOFTWARE\Policies\Microsoft\Windows\Personalization" "NoLockScreen" 1 "DWord"

# Action Center
Set-Registry "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Action Center" "Enabled" 0 "DWord"

# ----------------------------------------------------------
# 8. Firewall: Allow Local IPC Only
# ----------------------------------------------------------
Write-Log "Configuring Firewall"
netsh advfirewall set allprofiles state on
netsh advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound

# Allow Named Pipes for local IPC (FujiOS services)
netsh advfirewall firewall add rule name="FujiOS IPC Local" dir=in action=allow protocol=any localip=127.0.0.1 remoteip=127.0.0.1 enable=yes profile=any

# Allow RDP if needed (optional)
# netsh advfirewall firewall add rule name="RDP" dir=in action=allow protocol=TCP localport=3389

# ----------------------------------------------------------
# 9. Install Windows Services (if not skipped)
# ----------------------------------------------------------
if (-not $SkipServices) {
    Write-Log "Installing Windows Services via NSSM"

    $nssmPath = "$appDir\nssm.exe"
    if (-not (Test-Path $nssmPath)) {
        Write-Log "Downloading NSSM..."
        try {
            Invoke-WebRequest -Uri "https://nssm.cc/release/nssm-2.24.zip" -OutFile "$env:TEMP\nssm.zip"
            Expand-Archive -Path "$env:TEMP\nssm.zip" -DestinationPath "$env:TEMP\nssm" -Force
            Copy-Item "$env:TEMP\nssm\nssm-2.24\win64\nssm.exe" $nssmPath
        } catch {
            Write-Log "Failed to download NSSM: $_" "WARN"
        }
    }

    if (Test-Path $nssmPath) {
        $services = @(
            @{ Name = "FujiOS-CanBus"; Exe = $AppPath; Args = "--service CanBus" },
            @{ Name = "FujiOS-Gps"; Exe = $AppPath; Args = "--service Gps" },
            @{ Name = "FujiOS-Power"; Exe = $AppPath; Args = "--service Power" },
            @{ Name = "FujiOS-Network"; Exe = $AppPath; Args = "--service Network" },
            @{ Name = "FujiOS-Update"; Exe = $AppPath; Args = "--service Update" }
        )

        foreach ($svc in $services) {
            Write-Log "Installing service: $($svc.Name)"
            & $nssmPath install $svc.Name $svc.Exe $svc.Args
            & $nssmPath set $svc.Name Start SERVICE_AUTO_START
            & $nssmPath set $svc.Name AppDirectory $appDir
            & $nssmPath set $svc.Name AppStdout "$appDir\logs\$($svc.Name).log"
            & $nssmPath set $svc.Name AppStderr "$appDir\logs\$($svc.Name).err"
            & $nssmPath set $svc.Name AppRestartDelay 5000
            & $nssmPath start $svc.Name
        }
    }
}

# ----------------------------------------------------------
# 10. Create Scheduled Task for Auto-Start (backup)
# ----------------------------------------------------------
Write-Log "Creating Scheduled Task for Auto-Start"
$taskName = "FujiOS-AutoStart"
$action = New-ScheduledTaskAction -Execute $AppPath -WorkingDirectory $appDir
$trigger = New-ScheduledTaskTrigger -AtStartup
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -RunOnlyIfNetworkAvailable
Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -User $KioskUser -Password $KioskPassword -Force

# ----------------------------------------------------------
# 11. Set App as Default for Protocols (optional)
# ----------------------------------------------------------
Write-Log "Setting Default Apps"
# Make FujiOS default for custom URI schemes if needed

# ----------------------------------------------------------
# 12. Save Installation Info
# ----------------------------------------------------------
$installInfo = @{
    Version = $version
    InstallDate = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    AppPath = $AppPath
    KioskUser = $KioskUser
    KioskPassword = $KioskPassword
    CustomShell = -not $SkipShell
    ServicesInstalled = -not $SkipServices
} | ConvertTo-Json -Depth 3

$installInfo | Out-File -FilePath "$appDir\install-info.json" -Encoding UTF8

# ----------------------------------------------------------
# Complete
# ----------------------------------------------------------
Write-Log "=== FujiOS Kiosk Installation Complete ==="
Write-Log ""
Write-Log "IMPORTANT: Save these credentials:"
Write-Log "  User: $KioskUser"
Write-Log "  Password: $KioskPassword"
Write-Log ""
Write-Log "Next steps:"
Write-Log "  1. Reboot to test: shutdown /r /t 0"
Write-Log "  2. Verify FujiOS launches automatically"
Write-Log "  3. Check services: Get-Service FujiOS-*"
Write-Log "  4. View logs: $appDir\logs\"
Write-Log ""
Write-Log "To uninstall: .\uninstall.ps1"

# Save password to file for reference
$KioskPassword | Out-File -FilePath "$appDir\kiosk-password.txt" -Encoding UTF8
Write-Log "Password saved to $appDir\kiosk-password.txt" "WARN"