<#
.SYNOPSIS
    Install FujiOS Kiosk OS on target Windows partition
    Run after apply-windows.ps1 (or during OOBE FirstLogonCommands)
#>

param(
    [string]$InstallerPath = "T:\FujiOS\FujiOS-Installer.exe",
    [string]$TargetPath = "T:\Program Files\FujiOS",
    [switch]$NoReboot
)

Write-Host "=== FujiOS Kiosk Installation ===" -ForegroundColor Cyan

# Verify installer exists
if (-not (Test-Path $InstallerPath)) {
    throw "FujiOS Installer not found at $InstallerPath"
}

Write-Host "Installer: $InstallerPath" -ForegroundColor Yellow
Write-Host "Target: $TargetPath" -ForegroundColor Yellow

# Ensure target directory exists
New-Item -ItemType Directory -Path $TargetPath -Force | Out-Null

# Run FujiOS Installer in silent mode
Write-Host "Running FujiOS Installer (silent mode)..." -ForegroundColor Yellow
$process = Start-Process -FilePath $InstallerPath -ArgumentList "/silent", "/targetpath", "`"$TargetPath`"", "/noreboot" -Wait -PassThru

Write-Host "Installer exit code: $($process.ExitCode)"

if ($process.ExitCode -ne 0) {
    throw "FujiOS Installer failed with exit code $($process.ExitCode)"
}

Write-Host ""
Write-Host "=== FujiOS Installation Complete ===" -ForegroundColor Green
Write-Host "Installed to: $TargetPath"
Write-Host ""
Write-Host "Post-install notes:"
Write-Host "  - AutoLogon configured for user 'kioskuser'"
Write-Host "  - Custom Shell set to FujiOS.Shell.exe"
Write-Host "  - 5 Windows Services installed (CAN, GPS, Power, Network, Update)"
Write-Host "  - Kiosk registry settings applied"
Write-Host ""
Write-Host "Next steps:"
Write-Host "  1. Reboot to start FujiOS"
Write-Host "  2. Verify Status Bar shows CAN/GPS/BT/WiFi status"
Write-Host "  3. Open Settings -> CAN Bus -> Scan for BLE E37 Monitor"
Write-Host ""

if (-not $NoReboot) {
    Write-Host "Rebooting in 10 seconds..." -ForegroundColor Yellow
    Start-Sleep -Seconds 10
    wpeutil reboot
} else {
    Write-Host "NoReboot specified. Manual reboot required." -ForegroundColor Yellow
}

exit 0