# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**FujiOS** — Car/Excavator Infotainment OS for Fujitsu ARROWS Tab Q506/ME. A boot-to-app kiosk OS with automotive-style touch UI, BLE CAN bus monitoring for Bobcat E37 excavator, and hardened Windows kiosk deployment.

**Target Hardware:** Fujitsu ARROWS Tab Q506/ME (Windows 10/11, 10.1" touchscreen, no battery, Intel Core m3/Atom)

---

## Architecture

```
FujiOS.sln
├── FujiOS.Core           # Shared: Models, Interfaces, Events, Converters
├── FujiOS.Hardware       # BLE, Serial, GPIO, Video, CAN (J1939 parser)
├── FujiOS.Services       # Background Services (Windows Services via Generic Host)
│   ├── CanBus            # BLE CAN → IPC (NamedPipe)
│   ├── Gps               # NMEA Serial → IPC
│   ├── Power             # Ignition sense, shutdown delay, battery
│   ├── Network           # WiFi/BT/Ethernet/Hotspot
│   └── Update            # OTA MSIX updates
├── FujiOS.Shell          # WinUI 3 Kiosk Shell (Main UI)
│   ├── Home              # Widget grid dashboard
│   ├── StatusBar         # Time, GPS, BT, WiFi, Battery, Ignition
│   ├── BottomDock        # Home, Map, Media, Excavator, Camera, Settings, Voice
│   └── QuickSettings     # Swipe-down panel
├── FujiOS.Apps.Excavator # Bobcat E37 Monitor (Gauges, Hydraulic Circuit, Alerts)
├── FujiOS.Apps.Navigator # MapLibre GL + Offline MBTiles, GPS follow
├── FujiOS.Apps.Media     # MPV.NET backend, USB/SD library
├── FujiOS.Apps.Camera    # USB UVC WebView2, Guide lines, Night vision
└── FujiOS.Apps.Settings  # System config (Display, Network, CAN, Power)
```

---

## Common Development Commands

### Prerequisites
- Windows 10/11 Pro or Enterprise (19041+)
- Visual Studio 2022 17.8+ with **Windows App SDK 1.6+** workload
- .NET 8.0 SDK
- Git

### Build & Run (Local Development)
```powershell
# Restore & Build
dotnet restore
dotnet build -c Release

# Run Shell (Debug)
cd src/FujiOS.Shell
dotnet run -c Debug

# Or open in Visual Studio: FujiOS.sln → Set FujiOS.Shell as Startup → F5
```

### Build Installer EXE (One-Click Deployment)
```powershell
cd installer
.\build-installer.ps1 -Version "1.1.0"
# Output: installer/output/FujiOS-Installer-v1.1.0.exe
```

### Create Deployment Package (macOS/Linux)
```bash
chmod +x create-deploy-package.sh
./create-deploy-package.sh
# Creates FujiOS-Deploy-Package-v1.1.0-YYYYMMDD-HHMMSS.zip
```

### WinPE Bootable USB (Bare Metal Deploy)
```powershell
# Run from "Deployment and Imaging Tools Environment" as Administrator
cd winpe
.\build-winpe-usb.ps1 `
  -UsbDriveLetter E: `
  -WindowsIsoPath D: `
  -FujiOSInstallerPath "C:\fuji_os\installer\output\FujiOS-Installer-v1.1.0.exe" `
  -DriversPath "C:\Drivers\Q506ME"
```

### CI/CD (GitHub Actions)
- **Triggers:** Push to main/master, tags (v*), workflow_dispatch
- **Jobs:** 
  - `build-installer` (Windows) — Builds installer EXE, uploads artifact, creates release on tag
  - `build-deploy-package` (Ubuntu) — Runs create-deploy-package.sh
  - `test-build` (Windows) — Fast debug build + test

---

## Key Files & Configuration

| File | Purpose |
|------|---------|
| `FujiOS.sln` | Solution with 9 projects |
| `Directory.Build.props` | Common MSBuild props (versions, package refs) |
| `src/FujiOS.Shell/appsettings.json` | Runtime config (BLE CAN, GPS, Network, etc.) |
| `deploy/install-kiosk.ps1` | Main kiosk hardening script (run as Admin on target) |
| `deploy/uninstall.ps1` | Restores Windows defaults |
| `deploy/kiosk.reg` | Registry lockdown settings |
| `installer/Installer.csproj` | Self-extracting EXE builder (WinUI 3) |
| `winpe/build-winpe-usb.ps1` | WinPE USB builder (requires Windows ADK) |

---

## BLE CAN Bus (Bobcat E37)

### Hardware
- BLE E37 Monitor — CAN-to-BLE adapter plugged into Bobcat E37 diagnostic port
- Protocol: Nordic UART Service (NUS) or Custom GATT
- Data: Raw CAN frames (29-bit J1939) over BLE Notify

### Configuration (`appsettings.json`)
```json
"BleCan": {
  "DeviceName": "E37",
  "DeviceNamePrefix": "CAN",
  "FrameFormat": "AutoDetect",
  "InitCommand": "AT\r\n"
}
```

### Key J1939 Signals
| PGN | SPN | Signal | Formula | Unit |
|-----|-----|--------|---------|------|
| 65266 | 190 | Engine Speed | `bytes[3,2] * 0.125` | RPM |
| 65265 | 110 | Coolant Temp | `bytes[1] - 40` | °C |
| 65263 | 96 | Fuel Level | `bytes[1] * 0.4` | % |
| 65253 | 247 | Engine Hours | `bytes[3..0] * 0.05` | hr |
| 61184* | 520200 | Pump Pressure | `bytes[1,0] * 0.5` | kPa |
| 61184* | 520201 | Boom Pressure | `bytes[3,2] * 0.5` | kPa |
| 61184* | 520202 | Arm Pressure | `bytes[5,4] * 0.5` | kPa |
| 61184* | 520203 | Bucket Pressure | `bytes[7,6] * 0.5` | kPa |

*Proprietary PGNs — confirm from BLE log

### Reverse Engineering (First Time)
1. Install nRF Connect on Android/iOS
2. Scan → Connect to E37 Monitor
3. Enable Notifications on TX characteristic
4. Capture 30s log: Engine idle → Rev → Operate boom/arm/bucket
5. Export log → Analyze byte patterns

---

## Kiosk Hardening (Deploy Script: `deploy/install-kiosk.ps1`)

| Feature | Method |
|---------|--------|
| Custom Shell | `HKLM\Winlogon\Shell = FujiOS.Shell.exe` |
| AutoLogon | `AutoAdminLogon=1, DefaultUserName/Password` |
| Fast Startup Off | `powercfg /h off` + Registry |
| Windows Update Off | GPO `NoAutoUpdate=1` + Disable Services |
| Cortana/Edge Off | Registry Policies |
| Lock Screen Off | `NoLockScreen=1` |
| Firewall | Local-only IPC (NamedPipe) |
| Power Plan | High Performance, No Sleep |
| USB Suspend Off | Registry `DisableSelectiveSuspend=1` |
| UWF (Optional) | `uwfmgr.exe` for production |

### Install on Target Device
```powershell
# As Administrator on Q506/ME
.\install-kiosk.ps1 -AppPath "C:\Program Files\FujiOS\FujiOS.Shell.exe"
```

---

## Adding a New App

1. Create `FujiOS.Apps.NewApp` class library (net8.0-windows)
2. Implement `IApp` interface with `InitializeAsync`, `GetViewAsync`
3. Add Views/ViewModels following MVVM (CommunityToolkit.Mvvm)
4. Register in `App.xaml.cs` DI container
5. Add to Shell dock in `ShellPage.xaml`

---

## Key NuGet Packages (from Directory.Build.props)

- `CommunityToolkit.Mvvm` 8.3.2
- `CommunityToolkit.WinUI` 8.1.241009
- `Serilog` 4.2.0 + File/Console sinks
- `Microsoft.Extensions.Hosting/Configuration/DI/Logging` 9.0.0
- `System.Device.Gpio` 3.1.0
- `System.IO.Ports` 9.0.0
- `Grpc` 2.67.0
- `MessagePack` 2.5.180
- `SQLite` 9.0.0 / `Dapper` 2.1.35
- `MapLibre` 1.0.0 / `MpvNet` 1.0.0

---

## BIOS Settings (Q506/ME, F2 at boot)

```
Advanced → Power Management → AC Power Recovery → Power On
Advanced → Power Management → Wake on USB → Enabled
Boot → Fast Boot → Disabled
```

---

## Troubleshooting Quick Reference

| Issue | Solution |
|-------|----------|
| Shell doesn't launch | Check `HKLM\Winlogon\Shell` path, verify .NET 8 Runtime |
| BLE not connecting | Verify device name in `appsettings.json`, check Windows Bluetooth |
| CAN data not parsing | Check `docs/ble-protocol.md`, verify PGN/SPN mapping |
| Touch targets too small | Verify DPI scaling, `FujiMinTouchTarget=48` in theme |
| Slow boot | Enable HORM, check `powercfg /a`, disable unused services |
| GPS no fix | Check COM port in `appsettings.json`, verify NMEA output |

---

## Important Paths on Target Device

| Component | Path |
|-----------|------|
| App | `C:\Program Files\FujiOS\FujiOS.Shell.exe` |
| Config | `C:\Program Files\FujiOS\appsettings.json` |
| Logs | `C:\Program Files\FujiOS\logs\` |
| Kiosk Password | `C:\Program Files\FujiOS\kiosk-password.txt` |
| Deploy Scripts | `C:\Program Files\FujiOS\deploy\` |

> ⚠️ **Backup `kiosk-password.txt` and `install-info.json`** — needed for uninstall/troubleshooting

---

## License

MIT License