# Changelog

## 1.2.0 - 2026-12-30
- The program is now called Azizx PC Monitor. Settings and game history from 1.1 are kept
- The panel can be hidden or shrunk to its first three rows: from the settings window, the tray icon or a hotkey (Ctrl+Shift+F9)
- The settings window can be minimised, and no longer stays above every other window
- New settings window with a list of pages, switches and sliders; dark or light like Windows, or as you choose
- English, with a language switch. Whoever used 1.1 keeps Uzbek until they change it
- New icon
- A hidden panel stays hidden while the settings window is open

## 1.1.0 - 2026-12-29
- GPU values for AMD and Intel cards, and a fallback for NVIDIA when NVML does not answer
- CPU temperature and power on AMD processors
- RAM, video memory and disk warnings use percent, so small PCs are not always yellow
- Temperature of every disk, not only the Windows one
- Rows whose sensor does not exist on this PC are hidden
- Notices when a game starts and ends, and shows a report: time, FPS, 1% and 0.1% low, temperatures, load, power
- 35 new rows: 0.1% low, average FPS, frame time and its graph, game name and time, hot spot, video memory temperature and clock, slowdown reason, load of every core, hottest core, fans, top programs, RAM clock, disk speed, activity and health, ping, packet loss, traffic, Wi-Fi, battery, power of the whole PC, electricity, monitor Hz, volume, date
- First-start window and four ready-made looks
- Choice of monitor, own hotkeys, sharp text on scaled displays
- Heat sound, CSV log, sharing a look as a file, news about a new version
- One-file installer and uninstaller; it can install the PawnIO sensor driver
- Game history window, and a panel profile for each game
- Choice of video card on PCs with more than one
- Checks in `tests\run.ps1`

## 1.0.0 - 2026-12-28
First public release: overlay, settings window, profiles, hotkeys, FPS from PresentMon, build and install scripts.
