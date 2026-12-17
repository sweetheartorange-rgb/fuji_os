# FujiOS — Car/Excavator Infotainment OS for Fujitsu ARROWS Tab Q506/ME

> **Boot-to-App Kiosk OS** — Touch-first, automotive-style UI with BLE CAN Bus monitoring for Bobcat E37 excavator

[![Build](https://img.shields.io/badge/build-passing-brightgreen)]()
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)]()
[![WinUI 3](https://img.shields.io/badge/WinUI%203-1.6-blue)]()
[![License](https://img.shields.io/badge/license-MIT-green)]()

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

## 🚀 Quick Start (Windows Development Machine)

### Prerequisites
- Windows 10/11 Pro or Enterprise (19041+)
- Visual Studio 2022 17.8+ with **Windows App SDK 1.6+** workload
- .NET 8.0 SDK
- Git

### Build & Run
```powershell
# Clone
git clone https://github.com/your-org/fuji_os.git
cd fuji_os

# Restore & Build
dotnet restore
dotnet build -c Release

# Run (Debug)
cd src/FujiOS.Shell
dotnet run -c Debug

# Or open in Visual Studio: FujiOS.sln → Set FujiOS.Shell as Startup → F5
```

### Deploy to Q506/ME
```powershell
# 1. Publish Self-Contained
dotnet publish src/FujiOS.Shell/FujiOS.Shell.csproj -c Release -r win-x64 --self-contained true -o C:\Deploy\FujiOS

# 2. Copy to Q506/ME (USB/Network)
# 3. Run as Administrator on Q506/ME:
.\deploy\install-kiosk.ps1 -AppPath "C:\Program Files\FujiOS\FujiOS.Shell.exe"

# 4. Reboot → FujiOS launches automatically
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

### Configuration (`appsettings.json`)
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

---

## 📦 Deployment

### Install Script (`deploy/install-kiosk.ps1`)
```powershell
# Run as Administrator on target device
.\install-kiosk.ps1 -AppPath "C:\Program Files\FujiOS\FujiOS.Shell.exe"
```

**What it does:**
1. Creates `kioskuser` with random password (saved to `kiosk-password.txt`)
2. Sets AutoLogon + Custom Shell
3. Disables Fast Startup, Windows Update, Cortana, etc.
4. Configures Firewall for local IPC only
5. Installs 5 Windows Services via NSSM (CAN, GPS, Power, Network, Update)
6. Creates Scheduled Task for auto-start backup
7. Saves install info to `install-info.json`

### Uninstall
```powershell
.\uninstall.ps1
```

---

## 🗂 Project Structure

```
fuji_os/
├── PROJECT_PLAN.md          # This project plan
├── FujiOS.sln               # Solution file
├── Directory.Build.props    # Common MSBuild props
├── README.md                # This file
├── .gitignore
├── src/
│   ├── FujiOS.Core/
│   ├── FujiOS.Hardware/
│   ├── FujiOS.Services/
│   ├── FujiOS.Shell/
│   ├── FujiOS.Apps.Excavator/
│   ├── FujiOS.Apps.Navigator/
│   ├── FujiOS.Apps.Media/
│   ├── FujiOS.Apps.Camera/
│   └── FujiOS.Apps.Settings/
├── deploy/
│   ├── install-kiosk.ps1
│   ├── uninstall.ps1
│   └── kiosk.reg
└── docs/
    ├── deployment-guide.md
    ├── troubleshooting.md
    ├── ble-protocol.md
    └── can-signals.md
```

---

## 📝 Development Notes

### Adding a New App
1. Create `FujiOS.Apps.NewApp` class library (net8.0-windows)
2. Implement `IApp` interface with `InitializeAsync`, `GetViewAsync`
3. Add Views/ViewModels following MVVM (CommunityToolkit.Mvvm)
4. Register in `App.xaml.cs` DI container
5. Add to Shell dock in `ShellPage.xaml`

### BLE CAN Protocol Analysis
See `docs/ble-protocol.md` for documented frame formats after reverse engineering.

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
| CAN data not parsing | Check `docs/ble-protocol.md`, verify PGN/SPN mapping |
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

- **Issues**: GitHub Issues
- **Docs**: `docs/` folder
- **BLE Protocol**: `docs/ble-protocol.md`
- **CAN Signals**: `docs/can-signals.md`

---

**Built for rugged environments — where Windows meets heavy machinery** 🚜💻