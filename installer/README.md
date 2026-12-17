# FujiOS One-Click Installer

> **Double-click → Install → Reboot → Done**  
> Single EXE (~150-200 MB) containing everything needed

---

## 🎯 What It Does

| Step | Action |
|------|--------|
| 1 | **Extracts** FujiOS + deploy scripts to temp |
| 2 | **Copies** FujiOS to `C:\Program Files\FujiOS` |
| 3 | **Runs** `install-kiosk.ps1` (AutoLogon, Custom Shell, Services, Firewall, etc.) |
| 4 | **Installs** 5 Windows Services via NSSM (CAN, GPS, Power, Network, Update) |
| 5 | **Creates** Desktop shortcut |
| 6 | **Reboots** → FujiOS launches automatically |

---

## 📦 Build the Installer

### Prerequisites
- **Visual Studio 2022 17.8+** with **Windows App SDK 1.6+** workload
- **.NET 8 SDK**
- **Git**

### Build Steps

```powershell
# 1. Clone repo
git clone https://github.com/your-org/fuji_os.git
cd fuji_os

# 2. Build installer (from Developer Command Prompt for VS 2022)
cd installer
.\build-installer.ps1 -Version "1.1.0"

# 3. Output: installer/output/FujiOS-Installer-v1.1.0.exe
```

### With Code Signing (Production)
```powershell
.\build-installer.ps1 -Version "1.1.0" -SignCert "YOUR_CERT_THUMBPRINT"
```

### Use Pre-built FujiOS (Skip Shell Build)
```powershell
.\build-installer.ps1 -Version "1.1.0" -SkipFujiOSBuild -FujiOSPath "C:\Deploy\FujiOS"
```

---

## 🚀 Deploy to Target Device

### Option A: USB Drive (Recommended)
```powershell
# 1. Copy installer to USB
Copy-Item installer\output\FujiOS-Installer-v1.1.0.exe E:\

# 2. Plug USB into Q506/ME
# 3. Double-click FujiOS-Installer-v1.1.0.exe
# 4. Click [Install] → Wait 2-3 min → [Reboot Now]
```

### Option B: Network Share
```powershell
# Share installer folder on network
# On Q506/ME: \\SERVER\FujiOS\FujiOS-Installer-v1.1.0.exe
```

### Option C: Silent/Unattended (Automation)
```powershell
# No UI, runs completely headless
FujiOS-Installer-v1.1.0.exe /silent

# Or with parameters
FujiOS-Installer-v1.1.0.exe /silent /targetpath "D:\FujiOS" /noreboot
```

---

## 🖥 Installer UI Walkthrough

```
┌─────────────────────────────────────────────────────────────┐
│ 🚜 FujiOS v1.1.0                    ┌──────────────────┐  │
│                                     │  Welcome         ●  │
│ ┌─────────────────────────────┐     │  Prerequisites   ○  │
│ │ Welcome to FujiOS Installer │     │  Extract         ○  │
│ │ One-click installation for  │     │  Install         ○  │
│ │ Fujitsu ARROWS Tab Q506/ME  │     │  Configure       ○  │
│ │                             │     │  Services        ○  │
│ │ Target: C:\Program Files\   │     │  Complete        ○  │
│ │ FujiOS                      │     └──────────────────┘  │
│ │                             │                             │
│ │ [Install]                   │     ┌──────────────────┐  │
│ └─────────────────────────────┘     │  Progress: 45%   │  │
│                                     │  ████████░░░░░░░  │  │
│                                     │  Running kiosk   │  │
│                                     │  installation... │  │
│                                     │                  │  │
│                                     │  [PS] Creating   │  │
│                                     │  [PS] user...    │  │
│                                     └──────────────────┘  │
└─────────────────────────────────────────────────────────────┘
```

---

## ⚙️ Command Line Options

| Option | Description |
|--------|-------------|
| `/silent` | Run completely headless (no UI) |
| `-s` | Alias for `/silent` |
| `--silent` | Alias for `/silent` |
| `/targetpath "D:\FujiOS"` | Custom install directory (silent mode) |
| `/noreboot` | Don't auto-reboot after install (silent mode) |

---

## 🔧 What Gets Installed

| Component | Location | Purpose |
|-----------|----------|---------|
| FujiOS.Shell.exe | `C:\Program Files\FujiOS\` | Main Kiosk App |
| install-kiosk.ps1 | `C:\Program Files\FujiOS\deploy\` | Kiosk setup script |
| uninstall.ps1 | `C:\Program Files\FujiOS\deploy\` | Uninstaller |
| kiosk.reg | `C:\Program Files\FujiOS\deploy\` | Registry settings |
| nssm.exe | `C:\Program Files\FujiOS\nssm\` | Service manager |
| 5 Windows Services | `services.msc` | CAN, GPS, Power, Network, Update |
| Scheduled Task | Task Scheduler | Auto-start backup |
| Desktop Shortcut | Desktop | Quick launch |

---

## ✅ Post-Install Verification

After reboot, verify:

| ✅ | Check |
|---|-------|
| 1 | No login screen → Direct to FujiOS |
| 2 | No Taskbar, Start Menu, Desktop |
| 3 | Status Bar: Time, GPS, BT, WiFi, Battery, Ignition |
| 4 | Bottom Dock: 7 buttons (Home, Map, Media, Excavator, Camera, Settings, Voice) |
| 5 | Excavator App: Gauges show CAN data (if BLE connected) |
| 6 | Settings → Update: Check button works |

---

## 🆘 Troubleshooting

| Issue | Solution |
|-------|----------|
| **"Administrator required"** | Right-click → Run as Administrator |
| **Install script fails** | Check `C:\Program Files\FujiOS\logs\install.log` |
| **Services not starting** | Run `.\uninstall.ps1` then re-run installer |
| **BLE CAN not connecting** | Settings → CAN Bus → Scan / Verify Device Name |
| **No auto-boot on power** | BIOS: Advanced → Power Management → AC Power Recovery = Power On |
| **Want to remove** | Run `C:\Program Files\FujiOS\deploy\uninstall.ps1` as Admin |

---

## 📝 Installer Logs

| Location | Content |
|----------|---------|
| `C:\Program Files\FujiOS\logs\` | Service logs (CAN, GPS, Power, etc.) |
| `C:\Program Files\FujiOS\install-info.json` | Version, date, config |
| `C:\Program Files\FujiOS\kiosk-password.txt` | **Important!** AutoLogon password |

> ⚠️ **Backup `kiosk-password.txt` and `install-info.json`** — needed for uninstall/troubleshooting

---

## 🔐 Security Notes

- Installer **requires Admin** (UAC prompt)
- Runs `install-kiosk.ps1` with elevated privileges
- Installs services as **SYSTEM** via NSSM
- Sets `AutoAdminLogon` with generated password
- **Code signing recommended** for production (prevents SmartScreen warning)

---

## 📄 License

MIT — Same as FujiOS main project