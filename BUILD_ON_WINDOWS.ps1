<#
.SYNOPSIS
    FujiOS Complete Build Script for Windows
    Run this on a Windows machine with Visual Studio 2022 + .NET 8 SDK

.DESCRIPTION
    1. Builds FujiOS.Shell (self-contained)
    2. Builds One-Click Installer EXE
    3. Creates Deployment Package
    4. Optionally copies to USB

.PREREQUISITES
    - Visual Studio 2022 17.8+ with Windows App SDK 1.6+ workload
    - .NET 8 SDK
    - Git

.USAGE
    PowerShell (Admin): .\BUILD_ON_WINDOWS.ps1 -Version "1.0.0" -UsbDrive "E:"
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory=$false)]
    [string]$Version = "1.0.0",

    [Parameter(Mandatory=$false)]
    [string]$UsbDrive = "",

    [Parameter(Mandatory=$false)]
    [string]$FujiOSRoot = "C:\fuji_os",

    [Parameter(Mandatory=$false)]
    [switch]$SkipShellBuild,

    [Parameter(Mandatory=$false)]
    [switch]$SignCert
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $ts = Get-Date -Format "HH:mm:ss"
    $color = @{INFO='Cyan'; WARN='Yellow'; ERROR='Red'; SUCCESS='Green'}[$Level]
    Write-Host "[$ts] [$Level] $Message" -ForegroundColor $color
}

function Check-Prerequisites {
    Write-Log "Checking prerequisites..."

    # .NET 8 SDK
    $dotnet = Get-Command dotnet -ea 0
    if (-not $dotnet) { throw ".NET 8 SDK not found. Run: winget install Microsoft.DotNet.SDK.8" }
    $ver = dotnet --version
    if (-not $ver.StartsWith("8.")) { throw "Need .NET 8 SDK, found $ver" }
    Write-Log ".NET SDK: $ver"

    # MSBuild / Visual Studio
    $msbuild = Get-Command msbuild -ea 0
    if (-not $msbuild) { throw "MSBuild not found. Install VS 2022 with Windows App SDK workload." }
    Write-Log "MSBuild: $($msbuild.Source)"

    # FujiOS Source
    $sln = Join-Path $FujiOSRoot "FujiOS.sln"
    if (-not (Test-Path $sln)) { throw "FujiOS.sln not found at $sln" }
    Write-Log "FujiOS source: $FujiOSRoot"

    # USB (optional)
    if ($UsbDrive) {
        $usb = Get-Volume -DriveLetter $UsbDrive.TrimEnd(':') -ea 0
        if (-not $usb) { throw "USB $UsbDrive not found" }
        Write-Log "USB: $UsbDrive ($([math]::Round($usb.SizeRemaining/1GB,1)) GB free)"
    }
}

function Build-Shell {
    Write-Log "Building FujiOS.Shell..."
    cd (Join-Path $FujiOSRoot "src\FujiOS.Shell")
    dotnet publish FujiOS.Shell.csproj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=false -p:PublishTrimmed=false `
        -o (Join-Path $FujiOSRoot "publish\FujiOS")

    $exe = Join-Path $FujiOSRoot "publish\FujiOS\FujiOS.Shell.exe"
    if (-not (Test-Path $exe)) { throw "FujiOS.Shell.exe not found!" }
    Write-Log "FujiOS.Shell.exe built: $exe" -Level SUCCESS
}

function Build-Installer {
    Write-Log "Building One-Click Installer..."
    cd (Join-Path $FujiOSRoot "installer")

    # Update version
    $csproj = "Installer.csproj"
    $xml = [xml](Get-Content $csproj -Raw)
    $xml.Project.PropertyGroup.Version = $Version
    $xml.Project.PropertyGroup.FileVersion = "$Version.0"
    $xml.Save($csproj)

    dotnet publish Installer.csproj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -o (Join-Path $FujiOSRoot "installer-output")

    $src = Join-Path $FujiOSRoot "installer-output\FujiOS-Installer.exe"
    $dst = Join-Path $FujiOSRoot "installer-output\FujiOS-Installer-v$Version.exe"
    if (-not (Test-Path $src)) { throw "Installer EXE not found!" }
    Move-Item $src $dst -Force
    Write-Log "Installer built: $dst ($([math]::Round((Get-Item $dst).Length/1MB,1)) MB)" -Level SUCCESS
    return $dst
}

function Sign-Installer {
    param([string]$ExePath)
    if (-not $SignCert) { return $ExePath }

    Write-Log "Signing installer..."
    $signTool = Get-Command signtool.exe -ea 0
    if (-not $signTool) { $signTool = "C:\Program Files (x86)\Windows Kits\10\bin\10.0.22621.0\x64\signtool.exe" }
    if (-not (Test-Path $signTool)) { throw "signtool.exe not found" }

    & $signTool sign /fd sha256 /tr http://timestamp.digicert.com /sha1 $SignCert $ExePath
    if ($LASTEXITCODE -eq 0) { Write-Log "Signed successfully" -Level SUCCESS }
    else { Write-Log "Signing failed" -Level WARN }
    return $ExePath
}

function Create-DeployPackage {
    Write-Log "Creating deployment package..."
    cd $FujiOSRoot

    # Use the bash script via WSL or just copy files
    $pkgDir = Join-Path $FujiOSRoot "fuji-os-deploy-package"
    if (Test-Path $pkgDir) { Remove-Item $pkgDir -Recurse -Force }
    New-Item -ItemType Directory -Path $pkgDir -Force | Out-Null

    # Copy all deploy files
    Copy-Item deploy $pkgDir -Recurse -Force
    Copy-Item winpe $pkgDir -Recurse -Force
    Copy-Item installer $pkgDir -Recurse -Force
    Copy-Item config $pkgDir -Recurse -Force -ErrorAction SilentlyContinue
    Copy-Item README.md, PROJECT_PLAN.md $pkgDir -Force

    # Create README for USB
    $usbDir = Join-Path $pkgDir "usb-template\FujiOS_Installer"
    New-Item -ItemType Directory -Path $usbDir -Force | Out-Null
    $buildDate = Get-Date -Format "yyyy-MM-dd HH:mm:ss UTC"
    @"
FujiOS One-Click Installer v$Version
=================================

USAGE:
1. Double-click FujiOS-Installer-v$Version.exe
2. Click [Install] → Wait 2-3 minutes
3. Click [Reboot Now] → Done!

SILENT MODE:
  FujiOS-Installer-v$Version.exe /silent

REQUIREMENTS:
- Fujitsu ARROWS Tab Q506/ME
- Windows 10/11 Pro/Enterprise
- AC Power connected
- Run as Administrator

BUILD DATE: $(Get-Date -Format "yyyy-MM-dd HH:mm:ss UTC")
SOURCE: https://github.com/your-org/fuji_os
"@ | Set-Content (Join-Path $pkgDir "usb-template\FujiOS_Installer\README.txt") -Encoding UTF8

    # ZIP it
    Compress-Archive -Path $pkgDir -DestinationPath (Join-Path $FujiOSRoot "FujiOS-Deploy-Package-v$Version.zip") -Force
    Write-Log "Deploy package: FujiOS-Deploy-Package-v$Version.zip" -Level SUCCESS
}

function Copy-ToUSB {
    param([string]$ExePath)
    if (-not $UsbDrive) { return }

    Write-Log "Copying to USB $UsbDrive..."
    $destDir = "$UsbDrive\FujiOS_Installer"
    New-Item -ItemType Directory -Path $destDir -Force | Out-Null
    Copy-Item $ExePath $destDir -Force

    $buildDate = Get-Date -Format "yyyy-MM-dd HH:mm:ss UTC"
    @"
FujiOS One-Click Installer v$Version
=================================
1. Double-click FujiOS-Installer-v$Version.exe
2. Click [Install] → Wait 2-3 min
3. Click [Reboot Now]

SILENT: FujiOS-Installer-v$Version.exe /silent
BUILD: $(Get-Date -Format "yyyy-MM-dd HH:mm:ss UTC")
"@ | Set-Content "$destDir\README.txt" -Encoding UTF8

    $sh = New-Object -ComObject WScript.Shell
    $sc = $sh.CreateShortcut("$UsbDrive\Install FujiOS.lnk")
    $sc.TargetPath = "$destDir\FujiOS-Installer-v$Version.exe"
    $sc.Save()

    Write-Log "USB ready: $destDir\FujiOS-Installer-v$Version.exe" -Level SUCCESS
}

# ============================================================
# MAIN
# ============================================================
Write-Log "=== FujiOS Windows Build ==="
Write-Log "Version: $Version | USB: $([string]::IsNullOrEmpty($UsbDrive) ? 'None' : $UsbDrive)"

try {
    Check-Prerequisites

    if (-not $SkipShellBuild) { Build-Shell }
    $installerExe = Build-Installer
    $installerExe = Sign-Installer $installerExe
    Create-DeployPackage
    if ($UsbDrive) { Copy-ToUSB $installerExe }

    Write-Log ""
    Write-Log "=== BUILD COMPLETE ===" -Level SUCCESS
    Write-Log "Installer: $installerExe" -Level SUCCESS
    Write-Log "Deploy Package: FujiOS-Deploy-Package-v$Version.zip" -Level SUCCESS
    if ($UsbDrive) { Write-Log "USB: Ready to deploy!" -Level SUCCESS }
} catch {
    Write-Log "ERROR: $_" -Level ERROR
    exit 1
}