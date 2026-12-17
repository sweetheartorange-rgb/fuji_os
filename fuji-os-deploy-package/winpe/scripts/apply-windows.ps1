<#
.SYNOPSIS
    Apply Windows image from install.wim to target partition
    Run in WinPE after partition-disk.ps1
#>

param(
    [string]$WimPath = "T:\sources\install.wim",
    [int]$ImageIndex = 1,
    [string]$TargetDrive = "T:"
)

Write-Host "=== FujiOS Windows Image Apply ===" -ForegroundColor Cyan

# Verify WIM exists
if (-not (Test-Path $WimPath)) {
    throw "install.wim not found at $WimPath"
}

# Get image info
Write-Host "Reading WIM info..."
$wimInfo = dism /Get-WimInfo /WimFile:$WimPath /English
Write-Host $wimInfo

# Apply image
Write-Host "Applying Windows Image Index $ImageIndex to $TargetDrive..." -ForegroundColor Yellow
$applyResult = dism /Apply-Image /ImageFile:$WimPath /Index:$ImageIndex /ApplyDir:$TargetDrive /CheckIntegrity /English
Write-Host $applyResult

if ($LASTEXITCODE -ne 0) {
    throw "DISM Apply-Image failed with exit code $LASTEXITCODE"
}

# Add boot files
Write-Host "Adding boot files..." -ForegroundColor Cyan
$bcdResult = bcdboot "$TargetDrive\Windows" /s S: /f UEFI /l en-us
Write-Host $bcdResult

if ($LASTEXITCODE -ne 0) {
    throw "BCDBOOT failed with exit code $LASTEXITCODE"
}

# Copy autounattend.xml to Windows partition for OOBE
if (Test-Path "S:\autounattend.xml") {
    Copy-Item "S:\autounattend.xml" "$TargetDrive\" -Force
    Write-Host "Copied autounattend.xml to $TargetDrive"
}

# Copy FujiOS folder to Windows partition for FirstLogonCommands
if (Test-Path "S:\FujiOS") {
    Write-Host "Copying FujiOS installer to Windows partition..."
    Copy-Item "S:\FujiOS" "$TargetDrive\" -Recurse -Force
    Write-Host "FujiOS copied to $TargetDrive\FujiOS"
}

Write-Host ""
Write-Host "=== Windows Applied Successfully ===" -ForegroundColor Green
Write-Host "Target: $TargetDrive"
Write-Host "EFI: S:"
Write-Host "Next: Run install-fuji-os.ps1 or reboot for OOBE"
exit 0