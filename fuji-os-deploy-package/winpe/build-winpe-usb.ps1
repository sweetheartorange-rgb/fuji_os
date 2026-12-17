<#
.SYNOPSIS
    Build FujiOS Bootable USB (WinPE-based)
    Creates a USB that boots into WinPE, partitions disk, installs Windows + FujiOS automatically

.REQUIREMENTS
    - Windows ADK + WinPE Add-on installed
    - Run from "Deployment and Imaging Tools Environment" (as Admin)
    - Windows 10/11 ISO mounted (for install.wim)
    - FujiOS-Installer.exe built from Option 1

.PARAMETER UsbDriveLetter
    Target USB drive letter (e.g., E:). WARNING: ALL DATA WILL BE ERASED.

.PARAMETER WindowsIsoPath
    Path to mounted Windows ISO (e.g., D:) or folder containing install.wim

.PARAMETER FujiOSInstallerPath
    Path to FujiOS-Installer-vX.Y.Z.exe (from Option 1 build)

.PARAMETER DriversPath
    Path to Q506/ME drivers folder (with .inf files)

.PARAMETER OutputIso
    Output ISO path (optional, for virtual media/ventoy)

.EXAMPLE
    .\build-winpe-usb.ps1 -UsbDriveLetter E: -WindowsIsoPath D: -FujiOSInstallerPath "C:\fuji_os\installer\output\FujiOS-Installer-v1.0.0.exe" -DriversPath "C:\Drivers\Q506ME"

.EXAMPLE
    .\build-winpe-usb.ps1 -WindowsIsoPath D: -FujiOSInstallerPath "C:\fuji_os\installer\output\FujiOS-Installer-v1.0.0.exe" -OutputIso "C:\FujiOS-WinPE.iso"
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory=$false)]
    [string]$UsbDriveLetter = "",

    [Parameter(Mandatory=$true)]
    [string]$WindowsIsoPath,

    [Parameter(Mandatory=$true)]
    [string]$FujiOSInstallerPath,

    [Parameter(Mandatory=$false)]
    [string]$DriversPath = "",

    [Parameter(Mandatory=$false)]
    [string]$OutputIso = "",

    [Parameter(Mandatory=$false)]
    [string]$Architecture = "amd64",

    [Parameter(Mandatory=$false)]
    [string]$WinPEVersion = "10.0.22621.1"  # ADK version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $timestamp = Get-Date -Format "HH:mm:ss"
    Write-Host "[$timestamp] [$Level] $Message"
}

function Check-Admin {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "Must run as Administrator"
    }
}

function Find-ADKTools {
    $adkPaths = @(
        "C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\$Architecture\Oscdimg",
        "C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Windows Preinstallation Environment\$Architecture"
    )

    foreach ($path in $adkPaths) {
        if (-not (Test-Path $path)) {
            throw "ADK/WinPE tools not found at $path. Install Windows ADK + WinPE Add-on."
        }
    }

    return @{
        Oscdimg = Join-Path "C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\$Architecture\Oscdimg" "oscdimg.exe"
        WinPE = "C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Windows Preinstallation Environment\$Architecture"
        Dism = "C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\$Architecture\DISM\dism.exe"
    }
}

# ============================================================
# Main
# ============================================================
Check-Admin
$tools = Find-ADKTools

Write-Log "=== FujiOS WinPE USB Builder ==="
Write-Log "Architecture: $Architecture"
Write-Log "Windows ISO: $WindowsIsoPath"
Write-Log "FujiOS Installer: $FujiOSInstallerPath"
if ($DriversPath) { Write-Log "Drivers: $DriversPath" }
if ($OutputIso) { Write-Log "Output ISO: $OutputIso" }
if ($UsbDriveLetter) { Write-Log "Target USB: $UsbDriveLetter" }

$scriptDir = Split-Path $MyInvocation.MyCommand.Path -Parent
$workDir = Join-Path $env:TEMP "FujiOS_WinPE_$(Get-Date -Format 'yyyyMMdd_HHmmss')"
$mountDir = Join-Path $workDir "mount"
$winpeDir = Join-Path $workDir "winpe"
$isoDir = Join-Path $workDir "iso"

Write-Log "Working directory: $workDir"

try {
    # ----------------------------------------------------------
    # 1. Create WinPE working files
    # ----------------------------------------------------------
    Write-Log "Creating WinPE workspace..."
    $copypeArgs = @("copype.cmd", $Architecture, $winpeDir)
    & "$($tools.WinPE)\copype.cmd" $Architecture $winpeDir

    # ----------------------------------------------------------
    # 2. Mount WinPE image
    # ----------------------------------------------------------
    Write-Log "Mounting WinPE image..."
    New-Item -ItemType Directory -Path $mountDir -Force | Out-Null
    $wimFile = Join-Path $winpeDir "media\sources\boot.wim"
    & $tools.Dism /Mount-Image /ImageFile:$wimFile /Index:1 /MountDir:$mountDir

    # ----------------------------------------------------------
    # 3. Add Drivers (if provided)
    # ----------------------------------------------------------
    if ($DriversPath -and (Test-Path $DriversPath)) {
        Write-Log "Adding drivers from $DriversPath..."
        & $tools.Dism /Image:$mountDir /Add-Driver /Driver:$DriversPath /Recurse /ForceUnsigned
    }

    # ----------------------------------------------------------
    # 4. Add FujiOS Files to WinPE
    # ----------------------------------------------------------
    Write-Log "Adding FujiOS installer and scripts..."

    # Create directory structure in WinPE
    $fujiDir = Join-Path $mountDir "FujiOS"
    New-Item -ItemType Directory -Path $fujiDir -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $fujiDir "scripts") -Force | Out-Null

    # Copy FujiOS Installer
    Copy-Item $FujiOSInstallerPath (Join-Path $fujiDir "FujiOS-Installer.exe") -Force

    # Copy scripts
    $scriptsSource = Join-Path $scriptDir "winpe-files\scripts"
    if (Test-Path $scriptsSource) {
        Copy-Item $scriptsSource\* (Join-Path $fujiDir "scripts\") -Recurse -Force
    } else {
        # Create inline scripts if not exist
        Create-InlineScripts -TargetDir (Join-Path $fujiDir "scripts")
    }

    # Copy autounattend.xml to root of WinPE (for Windows Setup)
    $unattendSource = Join-Path $scriptDir "winpe-files\autounattend.xml"
    if (Test-Path $unattendSource) {
        Copy-Item $unattendSource (Join-Path $mountDir "autounattend.xml") -Force
    } else {
        Create-AutounattendXml -TargetPath (Join-Path $mountDir "autounattend.xml")
    }

    # Create startup.cmd (runs when WinPE boots)
    Create-StartupCmd -TargetPath (Join-Path $mountDir "Windows\System32\startup.cmd")

    # ----------------------------------------------------------
    # 5. Commit WinPE image
    # ----------------------------------------------------------
    Write-Log "Committing WinPE image..."
    & $tools.Dism /Unmount-Image /MountDir:$mountDir /Commit

    # ----------------------------------------------------------
    # 6. Prepare ISO/USB content
    # ----------------------------------------------------------
    Write-Log "Preparing boot media..."

    # Find Windows install.wim
    $installWim = Find-InstallWim $WindowsIsoPath
    if (-not $installWim) {
        throw "install.wim not found in $WindowsIsoPath"
    }
    Write-Log "Found Windows image: $installWim"

    # Copy Windows install.wim to WinPE media sources
    $mediaSources = Join-Path $winpeDir "media\sources"
    Copy-Item $installWim (Join-Path $mediaSources "install.wim") -Force

    # Also copy autounattend.xml to media root (for USB boot)
    Copy-Item (Join-Path $mountDir "autounattend.xml") (Join-Path $winpeDir "media\autounattend.xml") -Force

    # ----------------------------------------------------------
    # 7. Create ISO or Write to USB
    # ----------------------------------------------------------
    if ($OutputIso) {
        Write-Log "Creating ISO: $OutputIso"
        $isoArgs = @(
            "-bootdata:2#p0,e,b$($winpeDir)\media\boot\etfsboot.com#pEF,e,b$($winpeDir)\media\efi\microsoft\boot\efisys.bin",
            "-u2", "-udfver102", "-lFujiOS_WinPE",
            "$($winpeDir)\media", $OutputIso
        )
        & $tools.Oscdimg @isoArgs
        Write-Log "ISO created: $OutputIso"
    }

    if ($UsbDriveLetter) {
        Write-Log "Writing to USB: $UsbDriveLetter"
        Write-WinPEToUsb -WinPEMediaDir (Join-Path $winpeDir "media") -UsbDriveLetter $UsbDriveLetter
        Write-Log "USB ready: $UsbDriveLetter"
    }

    Write-Log "=== Build Complete ==="
}
finally {
    # Cleanup
    if (Test-Path $mountDir) {
        & $tools.Dism /Unmount-Image /MountDir:$mountDir /Discard 2>$null
    }
    if (Test-Path $workDir) {
        Remove-Item $workDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# ============================================================
# Helper Functions
# ============================================================
function Find-InstallWim {
    param([string]$Path)

    # Check common locations
    $candidates = @(
        Join-Path $Path "sources\install.wim",
        Join-Path $Path "sources\install.esd",
        Join-Path $Path "install.wim",
        Join-Path $Path "install.esd"
    )

    foreach ($c in $candidates) {
        if (Test-Path $c) { return $c }
    }

    # Search recursively
    $found = Get-ChildItem -Path $Path -Recurse -Filter "install.wim" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { return $found.FullName }

    $found = Get-ChildItem -Path $Path -Recurse -Filter "install.esd" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { return $found.FullName }

    return $null
}

function Write-WinPEToUsb {
    param([string]$WinPEMediaDir, [string]$UsbDriveLetter)

    $drive = $UsbDriveLetter.TrimEnd(':')
    $diskNumber = (Get-Partition -DriveLetter $drive -ErrorAction SilentlyContinue).DiskNumber

    if ($null -eq $diskNumber) {
        throw "Drive $UsbDriveLetter not found"
    }

    Write-Log "Cleaning disk $diskNumber..."
    $script = @"
select disk $diskNumber
clean
convert gpt
create partition efi size=100
format quick fs=fat32 label="EFIBOOT"
assign letter=S
create partition primary
format quick fs=ntfs label="FUJIOS"
assign letter=T
exit
"@

    $script | diskpart

    Write-Log "Copying files to USB..."
    # Copy EFI boot files to EFI partition
    Copy-Item (Join-Path $WinPEMediaDir "\*") "S:\" -Recurse -Force

    # Copy Windows install.wim + FujiOS to NTFS partition
    Copy-Item (Join-Path $WinPEMediaDir "sources\install.wim") "T:\sources\" -Force
    Copy-Item (Join-Path $WinPEMediaDir "autounattend.xml") "T:\" -Force
    Copy-Item (Join-Path $WinPEMediaDir "FujiOS") "T:\" -Recurse -Force

    # Make USB bootable (bcdboot)
    & bcdboot "T:\Windows" /s S: /f UEFI /l en-us
}

function Create-InlineScripts {
    param([string]$TargetDir)

    # partition-disk.ps1
    @"
# Partition disk for UEFI/GPT
\$disk = Get-Disk | Where-Object { \$_.BootFromDisk -eq \$true -or \$_.Number -eq 0 } | Select-Object -First 1
if (-not \$disk) { throw "No suitable disk found" }

Write-Host "Selected disk: \$(\$disk.Number) - \$(\$disk.Size/1GB) GB"
\$disk | Clear-Disk -RemoveData -RemoveOEM -Confirm:\$false

# UEFI System Partition (100 MB)
\$esp = \$disk | New-Partition -Size 100MB -IsSystem -GptType "{C12A7328-F81F-11D2-BA4B-00A0C93EC93B}"
\$esp | Format-Volume -FileSystem FAT32 -NewFileSystemLabel "EFIBOOT" -Confirm:\$false
\$esp | Set-Partition -AccessPath "S:"

# Windows Partition (rest of disk)
\$win = \$disk | New-Partition -UseMaximumSize -GptType "{EBD0A0A2-B9E5-4433-87C0-68B6B72699C7}"
\$win | Format-Volume -FileSystem NTFS -NewFileSystemLabel "WINDOWS" -Confirm:\$false
\$win | Set-Partition -AccessPath "T:"

Write-Host "Partitioning complete. EFI=S:, Windows=T:"
"@ | Set-Content (Join-Path $TargetDir "partition-disk.ps1") -Encoding UTF8

    # apply-windows.ps1
    @"
param([string]\$WimPath = "T:\sources\install.wim")

Write-Host "Applying Windows from \$WimPath..."

# Apply Windows image (index 1 = Pro, adjust as needed)
dism /Apply-Image /ImageFile:\$WimPath /Index:1 /ApplyDir:T:\ /CheckIntegrity

# Add boot files
bcdboot T:\Windows /s S: /f UEFI /l en-us

Write-Host "Windows applied. Boot files added."
"@ | Set-Content (Join-Path $TargetDir "apply-windows.ps1") -Encoding UTF8

    # install-fuji-os.ps1
    @"
param(
    [string]\$InstallerPath = "T:\FujiOS\FujiOS-Installer.exe",
    [string]\$TargetPath = "T:\Program Files\FujiOS"
)

Write-Host "Installing FujiOS..."

# Run FujiOS Installer in silent mode
\$result = Start-Process -FilePath \$InstallerPath -ArgumentList "/silent", "/targetpath", \$TargetPath, "/noreboot" -Wait -PassThru

if (\$result.ExitCode -ne 0) {
    throw "FujiOS installation failed with exit code \$(\$result.ExitCode)"
}

Write-Host "FujiOS installed successfully."
"@ | Set-Content (Join-Path $TargetDir "install-fuji-os.ps1") -Encoding UTF8
}

function Create-AutounattendXml {
    param([string]$TargetPath)

    @"
<?xml version="1.0" encoding="utf-8"?>
<unattend xmlns="urn:schemas-microsoft-com:unattend">
  <settings pass="windowsPE">
    <component name="Microsoft-Windows-International-Core-WinPE" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
      <SetupUILanguage><UILanguage>en-US</UILanguage></SetupUILanguage>
      <InputLocale>en-US</InputLocale>
      <SystemLocale>en-US</SystemLocale>
      <UILanguage>en-US</UILanguage>
      <UserLocale>en-US</UserLocale>
    </component>
    <component name="Microsoft-Windows-Setup" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
      <DiskConfiguration>
        <Disk wcm:action="add">
          <DiskID>0</DiskID>
          <WillWipeDisk>true</WillWipeDisk>
          <CreatePartitions>
            <CreatePartition wcm:action="add">
              <Order>1</Order>
              <Size>100</Size>
              <Type>EFI</Type>
            </CreatePartition>
            <CreatePartition wcm:action="add">
              <Order>2</Order>
              <Extend>true</Extend>
              <Type>Primary</Type>
            </CreatePartition>
          </CreatePartitions>
          <ModifyPartitions>
            <ModifyPartition wcm:action="add">
              <Order>1</Order>
              <PartitionID>1</PartitionID>
              <Label>EFIBOOT</Label>
              <Format>FAT32</Format>
              <Active>true</Active>
            </ModifyPartition>
            <ModifyPartition wcm:action="add">
              <Order>2</Order>
              <PartitionID>2</PartitionID>
              <Label>WINDOWS</Label>
              <Format>NTFS</Format>
              <Letter>C</Letter>
            </ModifyPartition>
          </ModifyPartitions>
        </Disk>
      </DiskConfiguration>
      <ImageInstall>
        <OSImage>
          <InstallFrom>
            <Path>sources\install.wim</Path>
            <MetaData wcm:action="add">
              <Key>/IMAGE/INDEX</Key>
              <Value>1</Value>
            </MetaData>
          </InstallFrom>
          <InstallTo>
            <DiskID>0</DiskID>
            <PartitionID>2</PartitionID>
          </InstallTo>
          <WillShowUI>OnError</WillShowUI>
        </OSImage>
      </ImageInstall>
      <UserData>
        <AcceptEula>true</AcceptEula>
        <ProductKey><Key></Key></ProductKey>
      </UserData>
    </component>
  </settings>
  <settings pass="specialize">
    <component name="Microsoft-Windows-Shell-Setup" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
      <ComputerName>FUJIOS</ComputerName>
      <TimeZone>SE Asia Standard Time</TimeZone>
      <RegisteredOrganization>FujiOS</RegisteredOrganization>
      <RegisteredOwner>FujiOS</RegisteredOwner>
    </component>
  </settings>
  <settings pass="oobeSystem">
    <component name="Microsoft-Windows-Shell-Setup" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
      <AutoLogon>
        <Password><Value></Value><PlainText>true</PlainText></Password>
        <Enabled>true</Enabled>
        <Username>kioskuser</Username>
      </AutoLogon>
      <OOBE>
        <HideEULAPage>true</HideEULAPage>
        <HideOEMRegistrationScreen>true</HideOEMRegistrationScreen>
        <HideOnlineAccountScreens>true</HideOnlineAccountScreens>
        <HideWirelessSetupInOOBE>true</HideWirelessSetupInOOBE>
        <ProtectYourPC>3</ProtectYourPC>
      </OOBE>
      <UserAccounts>
        <AdministratorPassword><Value></Value><PlainText>true</PlainText></AdministratorPassword>
        <LocalAccounts>
          <LocalAccount wcm:action="add">
            <Password><Value></Value><PlainText>true</PlainText></Password>
            <Name>kioskuser</Name>
            <Group>Administrators</Group>
            <DisplayName>Kiosk User</DisplayName>
            <Description>FujiOS Kiosk AutoLogon User</Description>
          </LocalAccount>
        </LocalAccounts>
      </UserAccounts>
      <FirstLogonCommands>
        <SynchronousCommand wcm:action="add">
          <Order>1</Order>
          <CommandLine>cmd /c "T:\FujiOS\FujiOS-Installer.exe /silent /targetpath \"C:\Program Files\FujiOS\" /noreboot"</CommandLine>
          <Description>Install FujiOS</Description>
          <RequiresUserInput>false</RequiresUserInput>
        </SynchronousCommand>
      </FirstLogonCommands>
    </component>
  </settings>
</unattend>
"@ | Set-Content $TargetPath -Encoding UTF8
}

function Create-StartupCmd {
    param([string]$TargetPath)

    $dir = Split-Path $TargetPath
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

    @"
@echo off
title FujiOS WinPE - Auto Installation
color 0A

echo ==========================================
echo  FujiOS Bare Metal Installer
echo  Fujitsu ARROWS Tab Q506/ME
echo ==========================================
echo.

REM Wait for drives to settle
timeout /t 5 >nul

REM Run partitioning
echo [1/4] Partitioning disk...
powershell -ExecutionPolicy Bypass -File "X:\FujiOS\scripts\partition-disk.ps1"
if errorlevel 1 goto :error

REM Apply Windows
echo [2/4] Applying Windows...
powershell -ExecutionPolicy Bypass -File "X:\FujiOS\scripts\apply-windows.ps1"
if errorlevel 1 goto :error

REM Install FujiOS
echo [3/4] Installing FujiOS...
powershell -ExecutionPolicy Bypass -File "X:\FujiOS\scripts\install-fuji-os.ps1"
if errorlevel 1 goto :error

REM Finalize
echo [4/4] Finalizing...
echo FujiOS installation complete!
echo Rebooting in 10 seconds...
timeout /t 10 >nul
wpeutil reboot
goto :eof

:error
echo.
echo ERROR: Installation failed!
echo Check X:\Windows\Logs\ for details.
echo System will reboot in 30 seconds...
timeout /t 30 >nul
wpeutil reboot
"@ | Set-Content $TargetPath -Encoding ASCII
}