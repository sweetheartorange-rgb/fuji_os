# FujiOS — Car/Excavator Infotainment OS for Fujitsu ARROWS Tab Q506/ME

> **Boot-to-App Kiosk OS** — Touch-first, automotive-style UI with BLE CAN Bus monitoring for Bobcat E37 excavator

[![Build Installer](https://github.com/sweetheartorange-rgb/fuji_os/actions/workflows/build-installer.yml/badge.svg)](https://github.com/sweetheartorange-rgb/fuji_os/actions/workflows/build-installer.yml)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)]()
[![WinUI 3](https://img.shields.io/badge/WinUI%203-1.6-blue)]()
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

---

## 🎯 Overview

FujiOS transforms a **Fujitsu ARROWS Tab Q506/ME** (Windows 10/11, 10.1" touchscreen, no battery) into a dedicated **car/excavator infotainment system**:

- **Boot → App in < 30s** — Custom Shell replaces explorer.exe, AutoLogon, no Windows UI
- **Automotive UI** — Dark mode, large touch targets (≥48dp), split-screen, persistent dock
- **BLE CAN Bus** — Reads Bobcat E37 Monitor (J1939) via Bluetooth LE, real-time gauges
- **Kiosk Hardened** — Disables Windows Update, Cortana, Edge, Fast Startup; UWF-ready
- **Modular Apps** — Navigator (offline maps), Media, Camera, Excavator Monitor, Settings

---

## 🏗 Architecture

The solution contains 9 projects under `src/`, built on .NET 8 + WinUI 3 (Windows App SDK 1.6):

```
FujiOS.sln
├── FujiOS.Core           # Shared: Models, Interfaces, Events, Converters
├── FujiOS.Hardware       # BLE, Serial, GPIO, Video, CAN (J1939 parser)
├── FujiOS.Services       # Background Services (Windows Services via Generic Host)
│   ├── CanBus            # BLE CAN → IPC (NamedPipe)
│   ├── Gps               # NMEA Serial → IPC
│   ├── Obd2              # OBD-II parsing
│   ├── Power             # Ignition sense, shutdown delay, battery
│   ├── Network           # WiFi/BT/Ethernet/Hotspot
│   └── Update            # OTA MSIX updates
├── FujiOS.Shell          # WinUI 3 Kiosk Shell (Main UI)
│   ├── Views             # Home, StatusBar, BottomDock, QuickSettings pages
│   ├── ViewModels        # MVVM (CommunityToolkit.Mvvm)
│   ├── Controls          # Reusable touch controls
│   ├── Converters        # Value converters
│   ├── Behaviors         # XAML behaviors
│   └── Services          # Shell-level services
├── FujiOS.Apps.Excavator # Bobcat E37 Monitor (Gauges, Hydraulic Circuit, Alerts)
├── FujiOS.Apps.Navigator # MapLibre GL + Offline MBTiles, GPS follow
├── FujiOS.Apps.Media     # MPV.NET backend, USB/SD library
├── FujiOS.Apps.Camera    # USB UVC WebView2, Guide lines, Night vision
└── FujiOS.Apps.Settings  # System config (Display, Network, CAN, Power)
```

Deployment, installer, and WinPE tooling live alongside the solution (see [Project Structure](#-project-structure)).

---

## 🚀 Quick Start (Windows Development Machine)

### Prerequisites
- Windows 10/11 Pro or Enterprise (19041+)
- Visual Studio 2022 17.8+ with **Windows App SDK 1.6+** workload
- .NET 8.0 SDK
- Git

### Build & Run
```powershell
# Clone
git clone https://github.com/sweetheartorange-rgb/fuji_os.git
cd fuji_os

# Restore & Build
dotnet restore
dotnet build -c Release

# Run (Debug)
cd src/FujiOS.Shell
dotnet run -c Debug

# Or open in Visual Studio: FujiOS.sln → Set FujiOS.Shell as Startup → F5
```

### Build the One-Click Installer
```powershell
cd installer
.\build-installer.ps1 -Version "1.1.0"
# Output: installer/output/FujiOS-Installer-v1.1.0.exe
```

### Full Build (Shell + Installer + Deploy Package + optional USB copy)
```powershell
.\BUILD_ON_WINDOWS.ps1 -Version "1.1.0" -UsbDrive "E:"
```

---

## 📦 Deployment

Three deployment paths are supported:

### Option 1 — One-Click Installer EXE
Build `FujiOS-Installer-v{version}.exe` (see above), copy to the Q506/ME, double-click → Install → Reboot. Supports `/silent` mode for automation. See [`installer/README.md`](installer/README.md).

### Option 2 — Manual Kiosk Install (`deploy/install-kiosk.ps1`)
```powershell
# Publish self-contained, copy to Q506/ME, then run as Administrator:
dotnet publish src/FujiOS.Shell/FujiOS.Shell.csproj -c Release -r win-x64 --self-contained true -o C:\Deploy\FujiOS
.\deploy\install-kiosk.ps1 -AppPath "C:\Program Files\FujiOS\FujiOS.Shell.exe"
```

**What it does:**
1. Creates `kioskuser` with a random password (saved to `kiosk-password.txt`)
2. Sets AutoLogon + Custom Shell (`HKLM\Winlogon\Shell`)
3. Disables Fast Startup, Windows Update, Cortana, Edge auto-start, Lock Screen
4. Configures Firewall for local IPC only
5. Installs background Windows Services via NSSM (CAN, GPS, Power, Network, Update)
6. Saves install info to `install-info.json`

### Option 3 — WinPE Bootable USB (Bare Metal)
For bare-metal provisioning. Requires Windows ADK + WinPE Add-on. See [`winpe/README.md`](winpe/README.md).
```powershell
cd winpe
.\build-winpe-usb.ps1 -UsbDriveLetter E: -WindowsIsoPath D: `
  -FujiOSInstallerPath "C:\fuji_os\installer\output\FujiOS-Installer-v1.1.0.exe" `
  -DriversPath "C:\Drivers\Q506ME"
```

### Uninstall
```powershell
.\deploy\uninstall.ps1
```

---

## 📱 Target Hardware: Fujitsu ARROWS Tab Q506/ME

| Spec | Detail |
|------|--------|
| CPU | Intel Core m3-6Y30 / Atom x5-Z8350 |
| RAM | 4GB / 8GB LPDDR3 |
| Storage | 64GB / 128GB eMMC |
| Display | 10.1" 1920×1200 IPS, 10-point touch |
| OS | Windows 10 Pro / 11 Pro (upgradable) |
| Ports | USB 3.0×1, USB-C (data only), microHDMI, microSD, 3.5mm |
| Wireless | WiFi 5, BT 4.2, LTE (optional) |
| Battery | **Removed** — AC only |

### BIOS Settings (F2 at boot)
```
Advanced → Power Management → AC Power Recovery → Power On
Advanced → Power Management → Wake on USB → Enabled
Boot → Fast Boot → Disabled
```

---

## 🔧 BLE CAN Bus: Bobcat E37 Monitor

### Hardware
- **BLE E37 Monitor** — CAN-to-BLE adapter plugged into Bobcat E37 diagnostic port
- **Protocol** — Nordic UART Service (NUS) or Custom GATT
- **Data** — Raw CAN frames (29-bit J1939) over BLE Notify

### Reverse Engineering (First Time)
```bash
# 1. Install nRF Connect on Android/iOS
# 2. Scan → Connect to E37 Monitor
# 3. Enable Notifications on TX characteristic
# 4. Capture 30s log: Engine idle → Rev → Operate boom/arm/bucket
# 5. Export log → Analyze byte patterns
```

### Expected CAN Signals (J1939)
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

### Configuration (`src/FujiOS.Shell/appsettings.json`)
```json
"BleCan": {
  "DeviceName": "E37",
  "DeviceNamePrefix": "CAN",
  "FrameFormat": "AutoDetect",
  "InitCommand": "AT\r\n"
}
```

---

## 🛠 Kiosk Hardening Checklist

| Feature | Method | Status |
|---------|--------|--------|
| Custom Shell | `HKLM\Winlogon\Shell = FujiOS.Shell.exe` | ✅ |
| AutoLogon | `AutoAdminLogon=1, DefaultUserName/Password` | ✅ |
| Fast Startup Off | `powercfg /h off` + Registry | ✅ |
| Windows Update Off | GPO `NoAutoUpdate=1` + Disable Services | ✅ |
| Cortana/Edge Off | Registry Policies | ✅ |
| Lock Screen Off | `NoLockScreen=1` | ✅ |
| Firewall | Local-only IPC (NamedPipe) | ✅ |
| Power Plan | High Performance, No Sleep | ✅ |
| USB Suspend Off | Registry `DisableSelectiveSuspend=1` | ✅ |
| UWF (Optional) | `uwfmgr.exe` for production | 📋 |

Registry lockdown template: [`deploy/kiosk.reg`](deploy/kiosk.reg)

---

## 🗂 Project Structure

```
fuji_os/
├── FujiOS.sln               # Solution (9 projects)
├── Directory.Build.props    # Common MSBuild props & package versions
├── NuGet.config             # NuGet sources
├── README.md
├── CLAUDE.md                # Guidance for Claude Code
├── PROJECT_PLAN.md          # Project plan
├── BUILD_ON_WINDOWS.ps1     # Full Windows build script
├── create-deploy-package.sh # macOS/Linux deploy package builder
├── LICENSE                  # MIT
├── .github/workflows/       # CI: build-installer.yml
├── src/                     # Source (9 projects, see Architecture)
├── tests/                   # Test projects (placeholder)
├── deploy/                  # Kiosk install/uninstall scripts + kiosk.reg
├── installer/               # One-Click Installer EXE project (WinUI 3)
├── winpe/                   # WinPE bootable USB builder
└── docs/                    # Documentation (placeholder)
```

---

## ⚙️ CI/CD (GitHub Actions)

Workflow: [`.github/workflows/build-installer.yml`](.github/workflows/build-installer.yml)

- **Triggers:** Push of `v*` tags, push to main/master, `workflow_dispatch`
- **`build-installer`** (Windows) — Builds the installer EXE, uploads artifact, creates a GitHub Release on tag push
- **`build-deploy-package`** (Ubuntu) — Runs `create-deploy-package.sh`
- **`test-build`** (Windows) — Fast debug build + test

Releases: https://github.com/sweetheartorange-rgb/fuji_os/releases

---

## 📝 Development Notes

### Adding a New App
1. Create `FujiOS.Apps.NewApp` class library (net8.0-windows)
2. Implement `IApp` interface with `InitializeAsync`, `GetViewAsync`
3. Add Views/ViewModels following MVVM (CommunityToolkit.Mvvm)
4. Register in `App.xaml.cs` DI container
5. Add to Shell dock in `ShellPage.xaml`

### Custom Gauge Styles
Gauges use **LiveChartsCore.SkiaSharpView.WinUI** — customize in `ExcavatorPage.xaml`.

### Offline Maps
Place `.mbtiles` in `Assets/Maps/` — MapLibre GL reads via custom protocol handler.

---

## 🐛 Troubleshooting

| Issue | Solution |
|-------|----------|
| Shell doesn't launch | Check `HKLM\Winlogon\Shell` path, verify .NET 8 Runtime |
| BLE not connecting | Verify device name in `appsettings.json`, check Windows Bluetooth |
| CAN data not parsing | Verify PGN/SPN mapping against a captured BLE log |
| Touch targets too small | Verify DPI scaling, `FujiMinTouchTarget=48` in theme |
| Slow boot | Enable HORM, check `powercfg /a`, disable unused services |
| GPS no fix | Check COM port in `appsettings.json`, verify NMEA output |

---

## 📄 License

MIT License — See [LICENSE](LICENSE) for details.

---

## 🤝 Contributing

1. Fork → Feature branch → PR
2. Follow `.editorconfig` and `Directory.Build.props`
3. Add tests for new CAN signal parsers
4. Update `PROJECT_PLAN.md` and `docs/`

---

## 📞 Support

- **Issues:** [GitHub Issues](https://github.com/sweetheartorange-rgb/fuji_os/issues)
- **Releases:** [GitHub Releases](https://github.com/sweetheartorange-rgb/fuji_os/releases)

---

**Built for rugged environments — where Windows meets heavy machinery** 🚜💻
