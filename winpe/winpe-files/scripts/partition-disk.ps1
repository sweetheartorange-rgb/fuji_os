<#
.SYNOPSIS
    Partition disk for UEFI/GPT Windows + FujiOS installation
    Run in WinPE (X:\FujiOS\scripts\partition-disk.ps1)
#>

param(
    [int]$DiskNumber = 0,
    [int]$EspSizeMB = 100
)

Write-Host "=== FujiOS Disk Partitioning ===" -ForegroundColor Cyan

# Find target disk
$disk = Get-Disk -Number $DiskNumber -ErrorAction SilentlyContinue
if (-not $disk) {
    # Fallback: first non-USB disk
    $disk = Get-Disk | Where-Object { $_.BusType -ne 'USB' -and $_.Number -ne $null } | Sort-Object Number | Select-Object -First 1
}

if (-not $disk) {
    throw "No suitable disk found for installation"
}

Write-Host "Selected Disk: Number=$($disk.Number), Size=$([math]::Round($disk.Size/1GB,1)) GB, BusType=$($disk.BusType), PartitionStyle=$($disk.PartitionStyle)" -ForegroundColor Yellow

# Confirm not system disk (in WinPE, usually safe)
if ($disk.IsSystem -or $disk.IsBoot) {
    Write-Warning "Disk appears to be system/boot disk. Continuing anyway in WinPE..."
}

# Clear disk
Write-Host "Clearing disk..." -ForegroundColor Cyan
$disk | Clear-Disk -RemoveData -RemoveOEM -Confirm:$false

# Convert to GPT
if ($disk.PartitionStyle -ne 'GPT') {
    Write-Host "Converting to GPT..."
    $disk | Set-Disk -PartitionStyle GPT
}

# Create EFI System Partition (ESP)
Write-Host "Creating EFI System Partition ($EspSizeMB MB)..."
$esp = $disk | New-Partition -Size "${EspSizeMB}MB" -GptType "{C12A7328-F81F-11D2-BA4B-00A0C93EC93B}" -IsSystem
$esp | Format-Volume -FileSystem FAT32 -NewFileSystemLabel "EFIBOOT" -Confirm:$false -Force
$esp | Set-Partition -AccessPath "S:" -Confirm:$false
Write-Host "ESP created: S: ($EspSizeMB MB)" -ForegroundColor Green

# Create Windows Partition (remaining space)
Write-Host "Creating Windows Partition (remaining)..."
$win = $disk | New-Partition -UseMaximumSize -GptType "{EBD0A0A2-B9E5-4433-87C0-68B6B72699C7}"
$win | Format-Volume -FileSystem NTFS -NewFileSystemLabel "WINDOWS" -Confirm:$false -Force
$win | Set-Partition -AccessPath "T:" -Confirm:$false
Write-Host "Windows partition created: T:" -ForegroundColor Green

# Verify
Write-Host ""
Write-Host "=== Partition Layout ===" -ForegroundColor Cyan
Get-Partition -DiskNumber $disk.Number | Format-Table Number, Type, Size, Offset, DriveLetter, IsSystem, IsBoot -AutoSize

Write-Host "Partitioning complete!" -ForegroundColor Green
exit 0