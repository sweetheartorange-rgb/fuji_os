# FujiOS Project Plan
**Target Device:** Fujitsu ARROWS Tab Q506/ME (Windows 10/11, 10.1" 1920×1200, Touch, No Battery)
**Goal:** Car/Excavator Infotainment OS — Boot to App, BLE CAN Monitoring, Kiosk Mode

---

## Phase 0: Project Setup & Planning ✅
- [x] Create directory structure
- [x] Define architecture (this document)
- [ ] Initialize Git repo
- [ ] Create solution file (WinUI 3 / .NET 8)

---

## Phase 1: Core Infrastructure (Week 1)
### 1.1 Solution & Shell App
- [ ] `FujiOS.sln` with projects:
  - `FujiOS.Shell` (WinUI 3, Windows App SDK 1.6+)
  - `FujiOS.Core` (Class Library, netstandard2.0)
  - `FujiOS.Hardware` (BLE, Serial, GPIO wrappers)
  - `FujiOS.Services` (Background services: GPS, OBD2, CAN, Power)
  - `FujiOS.Apps.*` (Plugin apps: Navigator, Media, Excavator, Settings)
- [ ] DI Container (Microsoft.Extensions.DependencyInjection)
- [ ] Configuration (appsettings.json + User Secrets)
- [ ] Logging (Serilog: File + Console + Seq)
- [ ] MVVM Base (CommunityToolkit.Mvvm)

### 1.2 Kiosk Hardening (Deploy Scripts)
- [ ] `deploy/install-kiosk.ps1`:
  - Set Custom Shell = FujiOS.Shell.exe
  - AutoLogon (kiosk user, no password)
  - Disable Fast Startup (`powercfg /h off`)
  - Disable Windows Update (GPO)
  - Disable Cortana, Edge, Tips, GameBar, etc.
  - Firewall rules (allow local only)
  - Power plan: High Performance, Never Sleep
- [ ] `deploy/uninstall.ps1` (restore defaults)
- [ ] `deploy/kiosk.reg` (Registry lockdown)
- [ ] Test on Q506/ME (boot → Shell in < 30s)

### 1.3 BLE CAN Service (Bobcat E37)
- [ ] Scan & document BLE protocol (nRF Connect log)
- [ ] `FujiOS.Hardware/BleCanService.cs`:
  - Scan → Connect → Subscribe Notify
  - Parse Raw CAN frames (29-bit J1939)
  - Event: `FrameReceived(CanFrame)`
- [ ] `FujiOS.Services.CanBus/CANBackgroundService.cs`:
  - Generic Host (Windows Service via NSSM or .NET Generic Host)
  - Persistent BLE connection + Auto-reconnect
  - IPC: NamedPipe / gRPC → Shell/Apps
  - Signal cache (latest value per SPN/PGN)
- [ ] J1939 Parser: PGN → SPN → Physical Value (RPM, Temp, Pressure, Fuel, Hours, DTC)

---

## Phase 2: Shell UI — Car/Excavator Style (Week 2)
### 2.1 Layout System
- [ ] `ShellPage.xaml` — NavigationView (Bottom + Left Compact)
- [ ] `StatusBar` (Top 48px): Time, GPS, BT, WiFi, Battery%, Ignition
- [ ] `BottomDock` (96px): Home, Map, Media, Phone, Excavator, Settings, Voice
- [ ] `QuickSettingsFlyout` (Swipe down): Brightness, Volume, WiFi, BT, Night Mode
- [ ] `SplitViewHost` — 70/30 or 50/50 dual app

### 2.2 Theme & UX
- [ ] Dark Mode default (High Contrast)
- [ ] Touch targets ≥ 48×48 dp
- [ ] Large fonts (Base 16pt, Headers 24pt+)
- [ ] Fluent Acrylic/Mica backgrounds
- [ ] Animations: ConnectedAnimation, Reveal, Swipe

### 2.3 Home Page (Widget Grid)
- [ ] 4×2 or 5×2 Grid: Map, Media, Phone, Excavator, Camera, Settings, Diagnostics, Home
- [ ] Live data badges on widgets (RPM, Pressure, Temp)
- [ ] Tap → Launch full app / Split view

---

## Phase 3: Excavator App (Bobcat E37) (Week 2-3)
### 3.1 Dashboard Views
- [ ] **Main Gauges**: RPM (Arc), Hydraulic Pressure (Bar), Coolant Temp (Radial), Fuel (Linear)
- [ ] **Machine Hours / Trip** counter
- [ ] **DTC/Alert Panel**: Active faults, History, Severity (Red/Amber/Green)
- [ ] **Hydraulic Circuit**: Visual schematic with live pressures (Pump, Boom, Arm, Bucket, Swing, Travel)
- [ ] **Data Logger**: CSV export (time, RPM, pressures, temps, GPS)

### 3.2 Signal Mapping (from BLE log)
| SPN/PGN | Signal | Widget | Alarm Threshold |
|---------|--------|--------|-----------------|
| 190 / 65266 | Engine Speed | RPM Gauge | > 2400 RPM |
| 110 / 65265 | Coolant Temp | Temp Gauge | > 105°C |
| 94 / 65263 | Fuel Level | Fuel Bar | < 15% |
| 100/101/102 | Hydraulic Pressures | Circuit View | > 35 MPa |
| 247 / 65253 | Total Engine Hours | Hour Meter | Service interval |
| 65437+ | DTC (DM1) | Alert Panel | Any active |

### 3.3 Features
- [ ] Voice announce: "Overheat", "Low Fuel", "Filter Change Due"
- [ ] Night/Day auto-switch (GPS time + Ambient light sensor if available)
- [ ] Offline-first: SQLite log (30 days rolling)

---

## Phase 4: Supporting Apps (Week 3-4)
| App | Priority | Notes |
|-----|----------|-------|
| **Navigator** | High | MapLibre GL + Offline MBTiles (OSM Japan/Thailand), GPS follow, Route to site |
| **Media** | Medium | MPV.NET backend, USB/SD auto-scan, Bluetooth A2DP |
| **Camera** | High | Rear USB UVC (DirectShow), Guide lines, Low latency (<100ms) |
| **Phone** | Low | Windows Bluetooth HFP (hands-free) |
| **Settings** | High | WiFi, BT, Display, Storage, About, Kiosk Exit (hidden gesture) |

---

## Phase 5: Background Services (Week 3)
| Service | Protocol | Output |
|---------|----------|--------|
| **GPS Service** | NMEA (Serial/USB) | Location, Speed, Heading, Time sync |
| **Power Service** | GPIO (Ignition sense via USB/Arduino) | Sleep/Wake, Shutdown delay |
| **Network Service** | WiFi/Ethernet/Modem | Connection status, Hotspot for tablet |
| **Update Service** | HTTPS + Version.json | Silent OTA (MSIX/AppInstaller) |

---

## Phase 6: Deployment & Testing (Week 4)
- [ ] Build MSIX Package (Self-signed cert → Trusted on device)
- [ ] `install.ps1` — One-click: Install MSIX + Run kiosk hardening + Register services
- [ ] Test on Q506/ME:
  - [ ] Cold boot → Shell < 30s
  - [ ] BLE CAN auto-connect on boot
  - [ ] Touch all screens, gestures
  - [ ] 24h soak test (memory, CPU, BLE stability)
  - [ ] Power loss → Auto boot → Reconnect BLE
- [ ] Documentation: `docs/deployment-guide.md`, `docs/troubleshooting.md`

---

## Phase 7: Production Hardening (Ongoing)
- [ ] UWF (Unified Write Filter) — Protect OS drive
- [ ] HORM (Hibernate Once Resume Many) — Instant boot
- [ ] Watchdog: App crash → Restart, Service crash → Restart, BLE disconnect → Reconnect
- [ ] Remote monitoring: Heartbeat + Logs to server (MQTT/HTTPS)
- [ ] OEM branding: Splash screen, Default config, Serial number binding

---

## Milestones & Deliverables

| Milestone | Target | Deliverable |
|-----------|--------|-------------|
| M1: Skeleton | Day 1 | `FujiOS.sln` builds, Shell launches, Kiosk script works |
| M2: BLE CAN | Day 3 | Live CAN data in Console/logger from Bobcat E37 |
| M3: Shell UI | Day 7 | Home, Dock, StatusBar, SplitView, Theme |
| M4: Excavator App | Day 14 | Gauges, Alerts, Hydraulic view, Logging |
| M5: Full Suite | Day 21 | Navigator, Media, Camera, Settings |
| M6: Deploy Ready | Day 28 | `install.ps1` → Q506/ME runs standalone |

---

## Risks & Mitigations

| Risk | Probability | Impact | Mitigation |
|------|-------------|--------|------------|
| BLE protocol undocumented | High | High | nRF Connect reverse-engineer (Day 1) |
| Q506/ME BIOS no AC Auto Power On | Medium | High | ESP32 + Relay hardware mod (backup plan) |
| WinUI 3 on Atom (slow) | Medium | Medium | Profile, reduce animations, AOT compile |
| BLE disconnects under vibration | Medium | High | Auto-reconnect + exponential backoff, cache last values |
| Windows Update breaks kiosk | Low | High | Disable via GPO + WSUS offline |

---

## Next Actions (Today)
1. [ ] **Get BLE log** — nRF Connect scan Bobcat E37 Monitor → Export hex
2. [ ] **Init Git** — `git init && git add . && git commit -m "Initial structure"`
3. [ ] **Create Solution** — `dotnet new sln -n FujiOS` + WinUI 3 project
4. [ ] **Write BleCanService** — Based on log, parse first frames
5. [ ] **Test on Q506/ME** — Deploy Shell + Kiosk script, verify boot flow

---

## Commands Reference

```bash
# Create solution
cd /Users/swacker/Developer/fuji_os
dotnet new sln -n FujiOS

# WinUI 3 App (requires Windows App SDK 1.6+ workload)
dotnet new winui3 -n FujiOS.Shell -f net8.0-windows10.0.19041.0
dotnet sln add FujiOS.Shell/FujiOS.Shell.csproj

# Class Libraries
dotnet new classlib -n FujiOS.Core -f netstandard2.0
dotnet new classlib -n FujiOS.Hardware -f net8.0-windows10.0.19041.0
dotnet new classlib -n FujiOS.Services -f net8.0-windows10.0.19041.0
dotnet sln add FujiOS.Core/FujiOS.Core.csproj FujiOS.Hardware/FujiOS.Hardware.csproj FujiOS.Services/FujiOS.Services.csproj

# NuGet packages (run in each project)
# FujiOS.Shell: CommunityToolkit.Mvvm, CommunityToolkit.WinUI, Serilog, Serilog.Sinks.File, Microsoft.Extensions.Hosting
# FujiOS.Hardware: Microsoft.Extensions.Logging.Abstractions
# FujiOS.Services: Microsoft.Extensions.Hosting, Grpc.AspNetCore (if gRPC)

# Build
dotnet build -c Release

# Run (from FujiOS.Shell folder)
dotnet run -c Release
```

---

## File Index (Key Files)

```
fuji_os/
├── PROJECT_PLAN.md           # This file
├── FujiOS.sln
├── src/
│   ├── FujiOS.Shell/         # WinUI 3 Kiosk Shell
│   ├── FujiOS.Core/          # Shared: Models, Events, Interfaces, Extensions
│   ├── FujiOS.Hardware/      # BLE, Serial, GPIO, Video
│   ├── FujiOS.Services/      # Background Services (Generic Host)
│   └── FujiOS.Apps.*/        # Plugin Apps (DLLs)
├── deploy/
│   ├── install-kiosk.ps1     # Main installer
│   ├── uninstall.ps1
│   ├── kiosk.reg             # Registry lockdown
│   ├── services/             # NSSM service install scripts
│   └── oem/                  # Branding, default config
├── docs/
│   ├── deployment-guide.md
│   ├── troubleshooting.md
│   ├── ble-protocol.md       # Bobcat E37 BLE spec (from log)
│   └── can-signals.md        # J1939 PGN/SPN mapping
└── tests/
```

---

**Last Updated:** 2025-12-17
**Status:** Phase 0 → Starting Phase 1