# FujiOS Deployment Guide

## Quick Start (Option 1: Installer EXE)

### On Windows Build Machine:
1. Install Visual Studio 2022 + .NET 8 SDK + Windows App SDK 1.6+
2. Clone repo: `git clone https://github.com/your-org/fuji_os.git`
3. Build: `cd fuji_os/installer && .\build-installer.ps1 -Version "1.0.0"`
4. Output: `installer/output/FujiOS-Installer-v1.0.0.exe`

### On Target Device (Q506/ME):
1. Copy `FujiOS-Installer-v1.0.0.exe` to USB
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
  -FujiOSInstallerPath "C:\path\FujiOS-Installer-v1.0.0.exe" `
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
