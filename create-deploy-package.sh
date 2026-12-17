#!/bin/bash
# create-deploy-package.sh
# Creates a complete deployment package for FujiOS
# Run on macOS/Linux to package all scripts, configs, and documentation

set -euo pipefail

PROJECT_ROOT="${PROJECT_ROOT:-$(pwd)}"
PACKAGE_DIR="$PROJECT_ROOT/fuji-os-deploy-package"
VERSION="${VERSION:-1.1.0}"
DATE=$(date +"%Y%m%d-%H%M%S")
PACKAGE_NAME="FujiOS-Deploy-Package-v${VERSION}-${DATE}"
BUILD_DATE=$(date -u +"%Y-%m-%d %H:%M:%S UTC")

echo "=== Creating FujiOS Deployment Package ==="
echo "Version: $VERSION"
echo "Build Date: $BUILD_DATE"
echo "Package: $PACKAGE_NAME"

# Clean previous
rm -rf "$PACKAGE_DIR"
mkdir -p "$PACKAGE_DIR"

# Copy deployment scripts
echo "Copying deploy scripts..."
mkdir -p "$PACKAGE_DIR/deploy"
cp "$PROJECT_ROOT/deploy/install-kiosk.ps1" "$PACKAGE_DIR/deploy/"
cp "$PROJECT_ROOT/deploy/uninstall.ps1" "$PACKAGE_DIR/deploy/"
cp "$PROJECT_ROOT/deploy/kiosk.reg" "$PACKAGE_DIR/deploy/"

# Copy WinPE scripts
echo "Copying WinPE scripts..."
mkdir -p "$PACKAGE_DIR/winpe/scripts"
cp "$PROJECT_ROOT/winpe/build-winpe-usb.ps1" "$PACKAGE_DIR/winpe/"
cp "$PROJECT_ROOT/winpe/winpe-files/autounattend.xml" "$PACKAGE_DIR/winpe/"
cp "$PROJECT_ROOT/winpe/winpe-files/startup.cmd" "$PACKAGE_DIR/winpe/"
cp "$PROJECT_ROOT/winpe/winpe-files/scripts/"*.ps1 "$PACKAGE_DIR/winpe/scripts/"

# Copy installer project (for building on Windows)
echo "Copying installer project..."
mkdir -p "$PACKAGE_DIR/installer"
cp -r "$PROJECT_ROOT/installer/"* "$PACKAGE_DIR/installer/" 2>/dev/null || true

# Copy configuration templates
echo "Copying configurations..."
mkdir -p "$PACKAGE_DIR/config"
cp "$PROJECT_ROOT/src/FujiOS.Shell/appsettings.json" "$PACKAGE_DIR/config/" 2>/dev/null || true

# Copy documentation
echo "Copying documentation..."
mkdir -p "$PACKAGE_DIR/docs"
cp "$PROJECT_ROOT/README.md" "$PACKAGE_DIR/docs/"
cp "$PROJECT_ROOT/PROJECT_PLAN.md" "$PACKAGE_DIR/docs/"
cp "$PROJECT_ROOT/installer/README.md" "$PACKAGE_DIR/docs/INSTALLER_README.md"
cp "$PROJECT_ROOT/winpe/README.md" "$PACKAGE_DIR/docs/WINPE_README.md"

# Create USB structure template
echo "Creating USB structure template..."
mkdir -p "$PACKAGE_DIR/usb-template/FujiOS_Installer"
cat > "$PACKAGE_DIR/usb-template/FujiOS_Installer/README.txt" << EOF
FujiOS One-Click Installer v1.1.0
=================================

USAGE:
1. Double-click FujiOS-Installer-v1.1.0.exe
2. Click [Install] → Wait 2-3 minutes
3. Click [Reboot Now] → Done!

SILENT MODE (Automation):
  FujiOS-Installer-v1.1.0.exe /silent

REQUIREMENTS:
- Fujitsu ARROWS Tab Q506/ME
- Windows 10/11 Pro or Enterprise
- AC Power connected (no battery)
- Run as Administrator

BUILD DATE: $BUILD_DATE
SOURCE: https://github.com/your-org/fuji_os
EOF

# Create main deployment guide
cat > "$PACKAGE_DIR/DEPLOYMENT_GUIDE.md" << 'EOF'
# FujiOS Deployment Guide

## Quick Start (Option 1: Installer EXE)

### On Windows Build Machine:
1. Install Visual Studio 2022 + .NET 8 SDK + Windows App SDK 1.6+
2. Clone repo: `git clone https://github.com/your-org/fuji_os.git`
3. Build: `cd fuji_os/installer && .\build-installer.ps1 -Version "1.1.0"`
4. Output: `installer/output/FujiOS-Installer-v1.1.0.exe`

### On Target Device (Q506/ME):
1. Copy `FujiOS-Installer-v1.1.0.exe` to USB
2. Plug USB into Q506/ME
3. Double-click → Install → Reboot → Done!

---

## Option 2: WinPE Bootable USB (Bare Metal)

### Prerequisites:
- Windows ADK + WinPE Add-on
- Windows 10/11 ISO
- Q506/ME Drivers
- FujiOS Installer EXE (from Option 1)

### Build:
```powershell
# Run in "Deployment and Imaging Tools Environment" as Admin
cd fuji_os/winpe
.\build-winpe-usb.ps1 `
  -UsbDriveLetter E: `
  -WindowsIsoPath D: `
  -FujiOSInstallerPath "C:\path\FujiOS-Installer-v1.1.0.exe" `
  -DriversPath "C:\Drivers\Q506ME"
```

---

## Manual Deployment (No Installer EXE)

If you cannot build the EXE, use the manual scripts:

### 1. Prepare Target Device:
- Windows 10/11 Pro/Enterprise installed
- AC power connected
- Admin access

### 2. Run Deployment:
```powershell
# As Administrator on target device
cd C:\path\to\fuji_os\deploy
.\install-kiosk.ps1 -AppPath "C:\Program Files\FujiOS\FujiOS.Shell.exe"
```

### 3. Files Needed on Target:
- Copy entire `src/FujiOS.Shell` publish output to `C:\Program Files\FujiOS\`
- Or build: `dotnet publish src/FujiOS.Shell/FujiOS.Shell.csproj -c Release -r win-x64 --self-contained true -o C:\Program Files\FujiOS`

---

## Post-Install Verification

After reboot, verify:
- [ ] No login screen → Direct to FujiOS Shell
- [ ] Status Bar: Time, GPS, BT, WiFi, Battery, Ignition
- [ ] Bottom Dock: 7 buttons (Home, Map, Media, Excavator, Camera, Settings, Voice)
- [ ] Excavator App shows CAN data (after BLE pairing)
- [ ] Settings → Update → Check works

---

## BLE CAN Setup (Bobcat E37)

1. Pair BLE E37 Monitor in Windows Bluetooth settings
2. Settings → CAN Bus → Device Name: "E37" → Scan
3. Verify CAN indicator turns green in Status Bar
4. Open Excavator App → Gauges should show live data

---

## Troubleshooting

| Issue | Solution |
|-------|----------|
| No auto-boot | BIOS: AC Power Recovery = Power On |
| CAN not connecting | Check Device Name in Settings; nRF Connect log |
| Services not starting | Run `uninstall.ps1` then `install-kiosk.ps1` |
| Touch not working | Verify Windows touch calibration |
| No audio | Install Q506/ME audio drivers |

---

## Support

- Logs: `C:\Program Files\FujiOS\logs\`
- Config: `C:\Program Files\FujiOS\appsettings.json`
- Password: `C:\Program Files\FujiOS\kiosk-password.txt` (backup this!)
EOF

# Create quick reference card
cat > "$PACKAGE_DIR/QUICK_REFERENCE.md" << 'EOF'
# FujiOS Quick Reference

## Key Paths
- App: `C:\Program Files\FujiOS\FujiOS.Shell.exe`
- Config: `C:\Program Files\FujiOS\appsettings.json`
- Logs: `C:\Program Files\FujiOS\logs\`
- Password: `C:\Program Files\FujiOS\kiosk-password.txt`
- Deploy Scripts: `C:\Program Files\FujiOS\deploy\`

## Key Commands
```powershell
# Install
.\install-kiosk.ps1 -AppPath "C:\Program Files\FujiOS\FujiOS.Shell.exe"

# Uninstall
.\uninstall.ps1

# Check Services
Get-Service FujiOS-*

# View Logs
Get-Content "C:\Program Files\FujiOS\logs\*.log" -Tail 50
```

## BIOS Settings (Q506/ME)
- F2 at boot → Advanced → Power Management
- AC Power Recovery → Power On
- Wake on USB → Enabled
- Fast Boot → Disabled

## BLE CAN Device Names to Try
- "E37"
- "CAN"
- "Bobcat"
- "ELM327"
- Scan for any BLE device with UART service (6E400001-B5A3-F393-E0A9-E50E24DCCA9E)

## USB Boot Priority
1. Plug USB → Power on → F2 repeatedly
2. Boot tab → USB (ESD-USB) as 1st
3. F10 Save & Exit

## Emergency Recovery
1. Boot Windows Recovery (Shift+Restart)
2. Command Prompt → Run uninstall.ps1 from USB
3. Or: `reg add HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon /v Shell /d explorer.exe /f`
EOF

# Create ZIP
echo "Creating ZIP package..."
cd "$PROJECT_ROOT"
zip -r "${PACKAGE_NAME}.zip" "$(basename "$PACKAGE_DIR")" -x "*/bin/*" "*/obj/*" "*/.git/*" "*/.vs/*" "*.DS_Store" > /dev/null

echo ""
echo "=== Package Created ==="
echo "Location: $PROJECT_ROOT/${PACKAGE_NAME}.zip"
echo "Size: $(du -h "$PROJECT_ROOT/${PACKAGE_NAME}.zip" | cut -f1)"
echo ""
echo "Contents:"
unzip -l "$PROJECT_ROOT/${PACKAGE_NAME}.zip" | head -50