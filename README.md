# Azizx PC Monitor

A small, always-on-top overlay for Windows that shows how your PC is doing: GPU, CPU, RAM, VRAM, temperatures,
power in watts, disk space, network speed and in-game FPS. It reads the values straight from the NVIDIA driver
(NVML) and the hardware sensors, so it shows real GPU load even when Task Manager says 0%.

Mouse clicks go through the overlay, so it never gets in the way of games or other windows.

## What it shows

| Metric | Where it comes from |
|--------|---------------------|
| FPS, 1% and 0.1% low, average FPS of the game, frame time and its graph | PresentMon |
| Name of the game and time played | Windows |
| GPU load, temperature, clock, fan, power, video memory, reason for slowing down | NVIDIA NVML, LibreHardwareMonitor for AMD and Intel |
| GPU hot spot, video memory temperature and clock | LibreHardwareMonitor |
| CPU load, temperature, clock, power, load of every core, hottest core | Windows, LibreHardwareMonitor |
| CPU and case fans | LibreHardwareMonitor |
| RAM use and clock, the programs using the most CPU and RAM | Windows |
| Free space, temperature, read and write speed, activity and health of disks | Windows, LibreHardwareMonitor |
| Download and upload speed, traffic today and this month, ping, packet loss, Wi-Fi signal | Windows |
| Laptop battery: charge, power, time left | Windows |
| Estimated power of the whole PC and electricity used today | calculated |
| Monitor refresh rate, volume, date, clock, uptime | Windows |

A row whose sensor does not exist on your PC is left out. The power of the whole PC is an estimate: CPU and GPU as measured,
plus 35 W for everything else and the loss of the power supply. Traffic and electricity are counted while PC Monitor runs.
Ping sends one small packet a second to `1.1.1.1` (you can change it), and only while its row is switched on.

Each value turns yellow, then red, when it gets risky (high temperature, low disk space). You set the limits yourself.

## Game reports

PC Monitor notices by itself when you start a game and when you close it. After you close it, a small window shows how long
it ran, how long you really played, the average FPS, 1% and 0.1% low, average and highest temperatures, load, memory and
power. Every report is kept in `%APPDATA%\PC Monitor\sessions.csv` and in the "Game history" window.

Known games are found by their folder (Steam, Epic, GOG, Xbox, Riot and others), by the list Windows keeps for Game Bar, or
because an unknown program fills the screen and draws frames. If it guesses wrong, one click on "Not a game" fixes it. Each
game can also have its own look of the panel.

## Settings

Click the tray icon or press **Ctrl+Shift+F11** to open the settings window. There you can:

- pick which metrics to show and in what order
- choose a layout: one row, one column or a grid
- set the position (9 presets, or drag the panel), the transparency, the font and mini graphs
- choose a colour theme or your own colours, or let the text take its colours from the screen; a preview shows the panel over
  dark and light content
- show the overlay only during full-screen games and videos
- save and load profiles, or share your look as a file
- start from a ready-made look: recommended, simple, minimal, gamer or full
- choose the monitor, the hotkeys and the video card
- hide the panel, or shrink it to its first three rows
- choose the language and dark or light windows; both follow Windows by default
- get a sound when a chip stays too hot, and log the rows on the panel to a CSV file

Once a day the program asks GitHub whether there is a newer version and only tells you about it. You can switch this off.
No other data leaves your PC.

**Ctrl+Shift+F10** hides or shows the overlay and **Ctrl+Shift+F9** shrinks or expands it (all hotkeys can be changed). The
same choices are in the menu of the tray icon. Settings are saved to `%APPDATA%\PC Monitor\settings.ini`.

## Languages

English, Uzbek, Russian, Ukrainian, Kazakh, Turkish, German, French, Spanish, Portuguese, Italian, Polish, Indonesian, Chinese,
Japanese and Korean. Found a wrong word? Each language is one text file in [`src/lang`](src/lang), corrections are welcome.

## Requirements

- Windows 10 or 11, 64-bit
- .NET Framework 4.7.2 or newer (already part of Windows 10 and 11)
- Any GPU. Only an NVIDIA card has been tested on real hardware so far; AMD and Intel use the same sensor library.
- Administrator rights once, during install. CPU temperature and power sensors need them.

## Install

1. Download **`PCMonitor-Setup.exe`** from the [Releases page](https://github.com/odam-0/azizx-pc-monitor/releases/latest) and run it.
2. Press **Install**. The overlay appears in the top-right corner.

The setup asks for administrator rights once, installs to `C:\Program Files\PC Monitor` and adds a scheduled task, because the
sensors need those rights at every start. It is not signed with a paid certificate, so Windows may say the publisher is unknown.

CPU temperature, CPU power and fan speeds need the open-source [PawnIO](https://pawnio.eu) driver. The setup offers to
download the official installer and checks it before running it. Without PawnIO everything else still works.

To remove the program, use **Settings > Apps** in Windows. Your settings and game history in `%APPDATA%\PC Monitor` are kept,
and so is PawnIO, because other programs may use it.

## Build it yourself

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1      # the program in .\build and the installer in .\dist
powershell -ExecutionPolicy Bypass -File tests\run.ps1  # checks
powershell -ExecutionPolicy Bypass -File tests\scale.ps1 # window checks at 125 % and 150 %, changes the screen for a moment
```

No Visual Studio is needed: `build.ps1` downloads the libraries and uses the C# compiler built into Windows. `setup.bat`
builds and installs in one go.

## Troubleshooting

| Problem | Fix |
|---------|-----|
| Overlay does not appear after a reboot | Open Task Scheduler and check that the "PC Monitor" task exists, or run the setup again |
| A GPU row is missing | The card or its driver does not report that value |
| CPU temperature is missing | Run the setup again with PawnIO ticked, and start the program from the Start menu |
| FPS stays empty | FPS appears only for an app that draws frames (a game or a video). PresentMon needs admin rights too |
| Something else | Look at `error.log` in `C:\Program Files\PC Monitor` |

## How it works

The program is written in C# 5 on WinForms, in `src`. The panel is a layered window that lets clicks through and
is redrawn about once a second. NVIDIA data comes from `nvml.dll`; other cards, CPU and
fan sensors come from LibreHardwareMonitorLib. FPS comes from a hidden PresentMon process that follows the window in front.

## Terms and privacy

By downloading or installing you accept the [terms of use](TERMS.md). The program can send the author a report when an error happens. It asks
first and sends nothing until you say yes. A report has no name, no files and no paths; [PRIVACY.md](PRIVACY.md) lists what is in it.

## License

[MIT](LICENSE). Third-party parts are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
