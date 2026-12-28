# PC Monitor

A small, always-on-top overlay for Windows that shows how your PC is doing: GPU, CPU, RAM, VRAM, temperatures,
power in watts, disk space, network speed and in-game FPS. It reads the values straight from the NVIDIA driver
(NVML) and the hardware sensors, so it shows real GPU load even when Task Manager says 0%.

Mouse clicks go through the overlay, so it never gets in the way of games or other windows.

## What it shows

| Metric | Where it comes from |
|--------|---------------------|
| FPS and 1% low FPS of the app in front | PresentMon |
| GPU load, temperature, clock, fan, power (W), VRAM | NVIDIA NVML |
| CPU load, temperature, clock, power (W) | LibreHardwareMonitor |
| RAM: free, used or used % | Windows |
| System SSD free space and temperature, plus any other drive | Windows / LibreHardwareMonitor |
| Download and upload speed | Windows |
| Clock and uptime | Windows |

Each value turns yellow, then red, when it gets risky (high temperature, low disk space). You set the limits yourself.

## Game reports

PC Monitor notices by itself when you start a game and when you close it. After you close it, a small window shows how long
it ran, how long you really played, the average FPS, 1% and 0.1% low, average and highest temperatures, load, memory and
power. Every report is kept in `%APPDATA%\PC Monitor\sessions.csv` and in the "O'yinlar tarixi" window.

Known games are found by their folder (Steam, Epic, GOG, Xbox, Riot and others), by the list Windows keeps for Game Bar, or
because an unknown program fills the screen and draws frames. If it guesses wrong, one click on "O'yin emas" fixes it. Each
game can also have its own look of the panel.

## Settings

Click the tray icon or press **Ctrl+Shift+F11** to open the settings window. There you can:

- pick which metrics to show and in what order
- choose a layout: one row, one column or a grid
- set the position (9 presets, or drag the panel), the colours, the transparency, the font and mini graphs
- show the overlay only during full-screen games and videos
- save and load profiles

**Ctrl+Shift+F10** shows or hides the overlay. Settings are saved to `%APPDATA%\PC Monitor\settings.ini`.

> The settings window is in Uzbek for now. An English version is on the [roadmap](ROADMAP.md).

## Requirements

- Windows 10 or 11, 64-bit
- .NET Framework 4.7.2 or newer (already part of Windows 10 and 11)
- An NVIDIA GPU for the GPU metrics. Everything else works on any PC.
- Administrator rights once, during install. CPU temperature and power sensors need them.

## Install

1. Download this repo: green **Code** button, then **Download ZIP**, then unzip it. You can also clone it:
   ```
   git clone https://github.com/odam-0/pc-monitor.git
   ```
2. Double-click **`setup.bat`**. It will:
   - download LibreHardwareMonitorLib (NuGet) and PresentMon (GitHub) into `packages\` and `build\`
   - compile `PCMonitor.exe` with the C# compiler built into Windows, so you do not need Visual Studio
   - ask for UAC once and install to `C:\Program Files\PC Monitor`
   - add a scheduled task so the overlay starts at every logon with the rights the sensors need
3. The overlay appears in the top-right corner.

To run the steps by hand:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1     # builds into .\build
powershell -ExecutionPolicy Bypass -File install.ps1   # installs and starts it
```

## Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File uninstall.ps1
```

This removes the scheduled task, the Start menu shortcut and `C:\Program Files\PC Monitor`. Your settings in
`%APPDATA%` are kept.

## Troubleshooting

| Problem | Fix |
|---------|-----|
| Overlay does not appear after a reboot | Open Task Scheduler and check that the "PC Monitor" task exists, or run `install.ps1` again |
| GPU values show `N/A` | You need an NVIDIA GPU and driver. Some drivers do not report the plain power value, so the overlay averages raw samples instead |
| CPU temperature is empty | Start it through the scheduled task or the Start menu shortcut, because it needs admin rights |
| FPS stays empty | FPS appears only for an app that draws frames (a game or a video). PresentMon needs admin rights too |
| Something else | Look at `error.log` in `C:\Program Files\PC Monitor` |

## How it works

`src/PCMonitor.cs` is a single C# 5 file built on WinForms. The panel is a layered window that lets clicks through and
is redrawn about once a second. GPU data comes from `nvml.dll` through P/Invoke. CPU and disk sensors come from
LibreHardwareMonitorLib. FPS comes from a hidden PresentMon process that follows the window in front.

## License

[MIT](LICENSE). Third-party parts are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
