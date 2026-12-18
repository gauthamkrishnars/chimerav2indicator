# mouseindicator

Lightweight native Windows system-tray battery, DPI, and polling-rate monitor for **Kreo Chimera V2** (Compx `VID_3554&PID_F512`) over **2.4 GHz**—no Bluetooth or vendor software required.

## Features
- **Live System Tray Icon:** Displays current battery `%` with color-coded status (green > 30%, amber ≤ 30%, red ≤ 15%, blue when charging, gray with last known `%` when asleep).
- **Hover Tooltip:** Shows battery `%`, cell voltage (`V`), active DPI, and polling rate (`Hz`).
- **Low-Battery Alert:** Windows notification when battery drops to `≤ 15%`.
- **Ultra-Lightweight:** ~15.5 KB standalone `.exe`, ~22 MB private RAM, ~0% CPU (polls every 30 seconds via Win32 HID `UsagePage 0xFF02`).
- **Start with Windows:** Toggleable from the tray right-click menu.

## Build from Source (Windows)
No extra SDKs required—uses the built-in .NET Framework 4.x C# compiler:

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /optimize+ /out:ChimeraBatteryTray.exe ChimeraBatteryTray.cs /reference:System.Windows.Forms.dll /reference:System.Drawing.dll
```

## Usage
1. Run `ChimeraBatteryTray.exe`.
2. (Optional) Drag the icon out of the taskbar `^` overflow menu to pin it next to your Ethernet/Volume icons.
3. Right-click the icon for **Refresh Now**, **Start with Windows**, or **Exit**.
