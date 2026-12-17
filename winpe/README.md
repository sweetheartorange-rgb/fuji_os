# FujiOS Bootable USB (WinPE-based)

> **Bare Metal Deploy** — Boot USB → Auto Partition → Install Windows + FujiOS → Reboot → Ready

---

## 🎯 Use Cases

| Scenario | Option 1 (Installer EXE) | Option 2 (WinPE USB) |
|----------|-------------------------|---------------------|
| **Existing Windows** | ✅ Perfect | ❌ Overkill |
| **New Device / No OS** | ❌ Can't run EXE | ✅ Perfect |
| **Corrupted Windows** | ❌ May fail | ✅ Clean install |
| **Factory Mass Deploy** | Manual per device | ✅ Automated |
| **Different Disk Layout** | Limited | ✅ Full control |
| **Time per Device** | 3-5 min | 15-25 min |

---

## 📋 Prerequisites (Dev Machine)

| Tool | Version | Install |
|------|---------|---------|
| **Windows ADK** | 10.0.22621+ | [Download](https://learn.microsoft.com/windows-hardware/get-started/adk-install) |
| **WinPE Add-on** | Same as ADK | Included in ADK installer |
| **FujiOS Installer EXE** | From Option 1 | `installer/output/FujiOS-Installer-v1.1.0.exe` |
| **Windows ISO** | Win 10/11 Pro/Ent | Mount to get `install.wim` |
| **Q506/ME Drivers** | Chipset, Touch, WiFi, BT, Audio | Fujitsu support site |

> ⚠️ **Must run from "Deployment and Imaging Tools Environment" (Start Menu → Windows Kits → Deployment and Imaging Tools Environment) as Administrator**

---

## 🛠 Build Bootable USB

### 1. Prepare Files

```powershell
# 1. Build FujiOS Installer (Option 1) first
cd fuji_os\installer
.\build-installer.ps1 -Version "1.1.0"

# 2. Download Q506/ME drivers from Fujitsu support
#    Extract to C:\Drivers\Q506ME (must have .inf files)

# 3. Mount Windows ISO (Win 10/11 Pro/Ent)
#    Note the drive letter (e.g., D:)
```

### 2. Run Build Script

```powershell
# Open "Deployment and Imaging Tools Environment" as Administrator
cd fuji_os\winpe

# Build USB directly (ERASES USB!)
.\build-winpe-usb.ps1 `
  -UsbDriveLetter E: `
  -WindowsIsoPath D: `
  -FujiOSInstallerPath "C:\fuji_os\installer\output\FujiOS-Installer-v1.1.0.exe" `
  -DriversPath "C:\Drivers\Q506ME"

# Or build ISO only (for Ventoy/virtual media)
.\build-winpe-usb.ps1 `
  -WindowsIsoPath D: `
  -FujiOSInstallerPath "C:\fuji_os\installer\output\FujiOS-Installer-v1.1.0.exe" `
  -DriversPath "C:\Drivers\Q506ME" `
  -OutputIso "C:\FujiOS-WinPE.iso"
```

### Parameters

| Parameter | Required | Description |
|-----------|----------|-------------|
| `-UsbDriveLetter` | If no ISO | Target USB (e.g., `E:`) — **ALL DATA LOST** |
| `-WindowsIsoPath` | ✅ | Mounted Windows ISO drive/folder |
| `-FujiOSInstallerPath` | ✅ | Path to Option 1 EXE |
| `-DriversPath` | Recommended | Q506/ME drivers folder |
| `-OutputIso` | Alternative | Output ISO file path |
| `-Architecture` | Optional | `amd64` (default) or `x86` |
| `-WinPEVersion` | Optional | ADK version (default `10.0.22621.1`) |

---

## 🚀 Deploy to Q506/ME

### Boot from USB

1. **Insert USB** into Q506/ME (USB-A port)
2. **Power on** → Press **F2** repeatedly → Enter BIOS
3. **Boot tab** → Set USB as **1st Boot Priority**
4. **Save & Exit (F10)**

### Auto Installation Flow

```
┌─────────────────────────────────────────────────────────────┐
│  FujiOS WinPE - Auto Installation                           │
│  ========================================================  │
│  [1/4] Partitioning disk...  ✅                             │
│  [2/4] Applying Windows...     ✅  (5-10 min)               │
│  [3/4] Installing FujiOS...    ✅  (2-3 min)                │
│  [4/4] Finalizing...           🔄  Rebooting...             │
└─────────────────────────────────────────────────────────────┘
```

**Timeline:** ~15-25 minutes total (depends on USB speed, CPU)

### Post-Install

After final reboot:
1. **No login screen** → Direct to FujiOS Shell
2. **Status Bar**: Time, GPS, BT, WiFi, Battery, Ignition
3. **Bottom Dock**: 7 buttons (Home, Map, Media, Excavator, Camera, Settings, Voice)
4. **Settings → CAN Bus** → Scan for BLE E37 Monitor

---

## 🔧 Customization

### Modify Partition Sizes

Edit `winpe-files/scripts/partition-disk.ps1`:
```powershell
[parameter(int]$EspSizeMB = 100)  # EFI partition size
```

### Change Windows Edition (Index)

Edit `winpe-files/scripts/apply-windows.ps1`:
```powershell
[int]$ImageIndex = 1  # 1=Pro, 2=Pro Education, 3=Pro Workstation, 4=Enterprise
```

Check available indices:
```powershell
dism /Get-WimInfo /WimFile:D:\sources\install.wim
```

### Add Custom Drivers

Place `.inf` drivers in `DriversPath` folder structure:
```
Drivers\
├── Chipset\
│   ├── intelchip.inf
│   └── ...
├── Touch\
│   ├── hidtouch.inf
│   └── ...
├── Wireless\
│   ├── wifi.inf
│   └── ...
└── Bluetooth\
    ├── bt.inf
    └── ...
```

### Custom autounattend.xml

Edit `winpe-files/autounattend.xml` for:
- Different timezone
- Custom computer name
- Additional FirstLogonCommands
- Product key injection

---

## 📦 What Gets Installed

| Component | Source | Destination |
|-----------|--------|-------------|
| Windows 10/11 | `install.wim` (ISO) | `T:\` (C: after reboot) |
| EFI Boot | WinPE | `S:\` (100 MB FAT32) |
| FujiOS Installer | Option 1 EXE | `T:\FujiOS\` → `C:\FujiOS\` |
| autounattend.xml | winpe-files | `S:\` + `T:\` |
| Q506/ME Drivers | DriversPath | Injected into WinPE + Windows |

---

## 🆘 Troubleshooting

| Issue | Solution |
|-------|----------|
| **"ADK tools not found"** | Install Windows ADK + WinPE Add-on; run from "Deployment and Imaging Tools Environment" |
| **"USB not found"** | Check drive letter with `Get-Disk`; ensure USB is plugged in |
| **"install.wim not found"** | Mount Windows ISO; verify `sources\install.wim` exists |
| **"DISM Apply-Image failed"** | Check WIM index with `dism /Get-WimInfo`; try different index |
| **"BCDBOOT failed"** | Ensure ESP partition (S:) is FAT32 and has 100 MB |
| **Touch/WiFi/BT not working** | Add correct drivers to `DriversPath`; verify `.inf` files |
| **Boot loops / BSOD** | Check `X:\Windows\Logs\` in WinPE; try different Windows ISO |
| **Fujitsu BIOS doesn't boot USB** | Disable Secure Boot; Enable CSM/Legacy; Try different USB port |

---

## 📝 Build Log Location

Build logs in temp directory:
```
%TEMP%\FujiOS_WinPE_YYYYMMDD_HHMMSS\
├── dism.log
├── oscdimg.log
└── build-output.log
```

---

## 🔐 Security Notes

- **No password** in autounattend.xml (blank for kioskuser/Administrator)
- **AutoLogon** enabled for kioskuser
- **FirstLogonCommands** runs FujiOS Installer silently
- **Secure Boot**: Works with UEFI/GPT (disable if issues)
- **BitLocker**: Not enabled by default (add to scripts if needed)

---

## 📄 License

MIT — Same as FujiOS main project