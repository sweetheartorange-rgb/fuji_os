<#
.SYNOPSIS
    Build FujiOS One-Click Installer
    Creates a single self-contained EXE with all FujiOS files embedded

.DESCRIPTION
    1. Builds FujiOS.Shell (Release, self-contained)
    2. Copies all files to installer/Resources/
    3. Builds Installer project as single-file EXE
    4. Outputs to installer/output/FujiOS-Installer-v{version}.exe

.REQUIREMENTS
    - .NET 8 SDK
    - Visual Studio 2022 with Windows App SDK workload (for FujiOS.Shell)
    - Run from Developer Command Prompt for VS 2022

.EXAMPLE
    .\build-installer.ps1
    .\build-installer.ps1 -Version "1.2.0" -SignCert "thumbprint"
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory=$false)]
    [string]$Version = "1.0.0",

    [Parameter(Mandatory=$false)]
    [string]$FujiOSPath = "C:\Program Files\FujiOS",  # Pre-built FujiOS (optional)

    [Parameter(Mandatory=$false)]
    [string]$SignCert = "",  # Code signing certificate thumbprint

    [Parameter(Mandatory=$false)]
    [switch]$SkipFujiOSBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $timestamp = Get-Date -Format "HH:mm:ss"
    Write-Host "[$timestamp] [$Level] $Message"
}

# ============================================================
# Paths
# ============================================================
$scriptDir = Split-Path $MyInvocation.MyCommand.Path -Parent
$installerDir = Join-Path $scriptDir "installer"
$resourcesDir = Join-Path $installerDir "Resources"
$fujiOSResourcesDir = Join-Path $resourcesDir "FujiOS"
$deployResourcesDir = Join-Path $resourcesDir "deploy"
$outputDir = Join-Path $installerDir "output"
$fujiOSProject = Join-Path $scriptDir "src" "FujiOS.Shell" "FujiOS.Shell.csproj"
$installerProject = Join-Path $installerDir "Installer.csproj"

Write-Log "=== FujiOS Installer Build Started ==="
Write-Log "Version: $Version"
Write-Log "Script Dir: $scriptDir"

# ============================================================
# 1. Build FujiOS.Shell (if not skipping)
# ============================================================
if (-not $SkipFujiOSBuild) {
    Write-Log "Building FujiOS.Shell..."
    if (-not (Test-Path $fujiOSProject)) {
        Write-Log "FujiOS.Shell project not found at $fujiOSProject" "ERROR"
        exit 1
    }

    dotnet publish $fujiOSProject -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=false -p:PublishTrimmed=false -o $fujiOSResourcesDir

    if (-not (Test-Path (Join-Path $fujiOSResourcesDir "FujiOS.Shell.exe"))) {
        Write-Log "FujiOS.Shell.exe not found after publish" "ERROR"
        exit 1
    }
    Write-Log "FujiOS.Shell built successfully"
} else {
    Write-Log "Skipping FujiOS.Shell build (using pre-built at $FujiOSPath)"
    if (Test-Path $FujiOSPath) {
        # Clean and copy
        if (Test-Path $fujiOSResourcesDir) { Remove-Item $fujiOSResourcesDir -Recurse -Force }
        Copy-Item $FujiOSPath $fujiOSResourcesDir -Recurse -Force
    } else {
        Write-Log "Pre-built FujiOS not found at $FujiOSPath" "ERROR"
        exit 1
    }
}

# ============================================================
# 2. Copy Deploy Scripts
# ============================================================
Write-Log "Copying deploy scripts..."
$deploySource = Join-Path $scriptDir "deploy"
if (Test-Path $deployResourcesDir) { Remove-Item $deployResourcesDir -Recurse -Force }
Copy-Item $deploySource $deployResourcesDir -Recurse -Force

# Update version in install-kiosk.ps1
$installScript = Join-Path $deployResourcesDir "install-kiosk.ps1"
if (Test-Path $installScript) {
    $content = Get-Content $installScript -Raw
    $content = $content -replace 'param\(\s*\$Version\s*=\s*"[^"]*"', "param(\$Version = `"$Version`""
    Set-Content $installScript $content -Encoding UTF8
}

# ============================================================
# 3. Download NSSM (embed in installer)
# ============================================================
Write-Log "Downloading NSSM..."
$nssmDir = Join-Path $fujiOSResourcesDir "nssm"
if (-not (Test-Path $nssmDir)) { New-Item -ItemType Directory -Path $nssmDir | Out-Null }
$nssmExe = Join-Path $nssmDir "nssm.exe"

try {
    Invoke-WebRequest -Uri "https://nssm.cc/release/nssm-2.24.zip" -OutFile "$env:TEMP\nssm.zip" -UseBasicParsing
    Expand-Archive -Path "$env:TEMP\nssm.zip" -DestinationPath "$env:TEMP\nssm" -Force
    Copy-Item "$env:TEMP\nssm\nssm-2.24\win64\nssm.exe" $nssmExe -Force
    Remove-Item "$env:TEMP\nssm.zip", "$env:TEMP\nssm" -Force -ErrorAction SilentlyContinue
    Write-Log "NSSM downloaded to $nssmExe"
} catch {
    Write-Log "Failed to download NSSM: $_" "WARN"
}

# ============================================================
# 4. Build Installer Project
# ============================================================
Write-Log "Building Installer project..."

# Update version in Installer.csproj
$csprojContent = Get-Content $installerProject -Raw
$csprojContent = $csprojContent -replace '<Version>.*</Version>', "<Version>$Version</Version>"
$csprojContent = $csprojContent -replace '<FileVersion>.*</FileVersion>', "<FileVersion>$Version.0</FileVersion>"
Set-Content $installerProject $csprojContent -Encoding UTF8

# Build
$buildArgs = @(
    "publish", $installerProject,
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:EnableCompressionInSingleFile=true",
    "-o", $outputDir
)

Write-Log "Running: dotnet $($buildArgs -join ' ')"
dotnet @buildArgs

if ($LASTEXITCODE -ne 0) {
    Write-Log "Build failed with exit code $LASTEXITCODE" "ERROR"
    exit 1
}

# ============================================================
# 5. Sign (optional)
# ============================================================
$installerExe = Join-Path $outputDir "FujiOS-Installer.exe"
$finalExe = Join-Path $outputDir "FujiOS-Installer-v$Version.exe"

if (Test-Path $installerExe) {
    Rename-Item $installerExe $finalExe -Force
    Write-Log "Installer created: $finalExe"

    if ($SignCert) {
        Write-Log "Signing installer with certificate: $SignCert"
        $signTool = "C:\Program Files (x86)\Windows Kits\10\bin\10.0.22621.0\x64\signtool.exe"
        if (-not (Test-Path $signTool)) {
            $signTool = Get-Command signtool.exe -ErrorAction SilentlyContinue
        }
        if ($signTool) {
            & $signTool sign /fd sha256 /tr http://timestamp.digicert.com /sha1 $SignCert $finalExe
            if ($LASTEXITCODE -eq 0) {
                Write-Log "Installer signed successfully"
            } else {
                Write-Log "Signing failed" "WARN"
            }
        } else {
            Write-Log "signtool.exe not found" "WARN"
        }
    }
} else {
    Write-Log "Installer.exe not found at $installerExe" "ERROR"
    exit 1
}

# ============================================================
# 6. Verify
# ============================================================
$fileInfo = Get-Item $finalExe
Write-Log "=== Build Complete ==="
Write-Log "Output: $finalExe"
Write-Log "Size: $([math]::Round($fileInfo.Length / 1MB, 1)) MB"
Write-Log "Version: $Version"
Write-Log ""
Write-Log "Usage:"
Write-Log "  1. Copy $finalExe to USB drive"
Write-Log "  2. Plug USB into target Q506/ME"
Write-Log "  3. Double-click FujiOS-Installer-v$Version.exe"
Write-Log "  4. Click 'Install' -> Wait -> Reboot -> Done"
Write-Log ""
Write-Log "Silent mode (for automation):"
Write-Log "  FujiOS-Installer-v$Version.exe /silent"