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
