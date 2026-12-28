# Changelog

## Unreleased
- GPU values for AMD and Intel cards, and a fallback for NVIDIA when NVML does not answer
- CPU temperature and power on AMD processors
- RAM, video memory and disk warnings use percent, so small PCs are not always yellow
- Temperature of every disk, not only the Windows one
- Rows whose sensor does not exist on this PC are hidden
- Notices when a game starts and ends, and shows a report: time, FPS, 1% and 0.1% low, temperatures, load, power
- Game history window, and a panel profile for each game
- Choice of video card on PCs with more than one
- Checks in `tests\run.ps1`

## 1.0.0 - 2026-12-28
First public release: overlay, settings window, profiles, hotkeys, FPS from PresentMon, build and install scripts.
