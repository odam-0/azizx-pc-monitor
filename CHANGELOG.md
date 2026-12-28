# Changelog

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
