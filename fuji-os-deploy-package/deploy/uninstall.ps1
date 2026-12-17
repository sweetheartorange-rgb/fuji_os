<#
.SYNOPSIS
    FujiOS Kiosk Uninstallation Script
    Restores Windows to default state
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory=$false)]
    [string]$AppPath = "C:\Program Files\FujiOS\FujiOS.Shell.exe",

    [Parameter(Mandatory=$false)]
    [string]$KioskUser = "kioskuser"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Continue"

function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    Write-Host "[$timestamp] [$Level] $Message"
}

function Test-Admin {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

Write-Log "=== FujiOS Kiosk Uninstallation Started ==="

if (-not (Test-Admin)) {
    Write-Log "ERROR: This script must be run as Administrator" "ERROR"
    exit 1
}

$appDir = Split-Path $AppPath

# ----------------------------------------------------------
# 1. Stop and Remove Services
# ----------------------------------------------------------
Write-Log "Removing FujiOS Services"
$nssmPath = "$appDir\nssm.exe"
if (Test-Path $nssmPath) {
    $services = @("FujiOS-CanBus", "FujiOS-Gps", "FujiOS-Power", "FujiOS-Network", "FujiOS-Update")
    foreach ($svc in $services) {
        Write-Log "Removing service: $svc"
        & $nssmPath stop $svc -ErrorAction SilentlyContinue
        & $nssmPath remove $svc confirm -ErrorAction SilentlyContinue
    }
}

# ----------------------------------------------------------
# 2. Restore Shell to explorer.exe
# ----------------------------------------------------------
Write-Log "Restoring Shell to explorer.exe"
$regPath = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
Set-ItemProperty -Path $regPath -Name "Shell" -Value "explorer.exe" -Force
Set-ItemProperty -Path $regPath -Name "AutoAdminLogon" -Value "0" -Force
Remove-ItemProperty -Path $regPath -Name "DefaultUserName" -ErrorAction SilentlyContinue
Remove-ItemProperty -Path $regPath -Name "DefaultPassword" -ErrorAction SilentlyContinue
Remove-ItemProperty -Path $regPath -Name "ForceAutoLogon" -ErrorAction SilentlyContinue

# ----------------------------------------------------------
# 3. Re-enable Fast Startup
# ----------------------------------------------------------
Write-Log "Re-enabling Fast Startup"
powercfg /h on
Set-ItemProperty -Path "HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power" -Name "HiberbootEnabled" -Value 1 -Type DWord -Force

# ----------------------------------------------------------
# 4. Re-enable Windows Update
# ----------------------------------------------------------
Write-Log "Re-enabling Windows Update"
Remove-ItemProperty -Path "HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU" -Name "NoAutoUpdate" -ErrorAction SilentlyContinue
Remove-ItemProperty -Path "HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU" -Name "AUOptions" -ErrorAction SilentlyContinue
Set-Service -Name "UsoSvc" -StartupType Automatic -ErrorAction SilentlyContinue
Set-Service -Name "wuauserv" -StartupType Automatic -ErrorAction SilentlyContinue
Set-Service -Name "WaaSMedicSvc" -StartupType Automatic -ErrorAction SilentlyContinue

# ----------------------------------------------------------
# 5. Restore Windows Features
# ----------------------------------------------------------
Write-Log "Restoring Windows Features (Cortana, Edge, Tips, GameBar)"

# Cortana
Remove-ItemProperty -Path "HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search" -Name "AllowCortana" -ErrorAction SilentlyContinue

# Tips
Set-ItemProperty -Path "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" -Name "SubscribedContent-310093Enabled" -Value 1 -Force
Set-ItemProperty -Path "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" -Name "SoftLandingEnabled" -Value 1 -Force

# Game Bar
Set-ItemProperty -Path "HKCU:\SOFTWARE\Microsoft\GameBar" -Name "AllowAutoGameMode" -Value 1 -Force
Set-ItemProperty -Path "HKCU:\SOFTWARE\Microsoft\GameBar" -Name "ShowStartupPanel" -Value 1 -Force

# Lock Screen
Remove-ItemProperty -Path "HKLM:\SOFTWARE\Policies\Microsoft\Windows\Personalization" -Name "NoLockScreen" -ErrorAction SilentlyContinue

# Action Center
Set-ItemProperty -Path "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Action Center" -Name "Enabled" -Value 1 -Force

# ----------------------------------------------------------
# 6. Remove Firewall Rules
# ----------------------------------------------------------
Write-Log "Removing FujiOS Firewall Rules"
netsh advfirewall firewall delete rule name="FujiOS IPC Local" -ErrorAction SilentlyContinue

# ----------------------------------------------------------
# 7. Remove Scheduled Task
# ----------------------------------------------------------
Write-Log "Removing Scheduled Task"
Unregister-ScheduledTask -TaskName "FujiOS-AutoStart" -Confirm:$false -ErrorAction SilentlyContinue

# ----------------------------------------------------------
# 8. Remove Kiosk User (optional)
# ----------------------------------------------------------
Write-Log "Removing Kiosk User: $KioskUser"
Remove-LocalUser -Name $KioskUser -ErrorAction SilentlyContinue

# ----------------------------------------------------------
# 9. Restore Power Plan
# ----------------------------------------------------------
Write-Log "Restoring Balanced Power Plan"
powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e  # Balanced
powercfg /change monitor-timeout-ac 10
powercfg /change standby-timeout-ac 30

# ----------------------------------------------------------
# Complete
# ----------------------------------------------------------
Write-Log "=== FujiOS Kiosk Uninstallation Complete ==="
Write-Log "Please reboot to apply all changes: shutdown /r /t 0"