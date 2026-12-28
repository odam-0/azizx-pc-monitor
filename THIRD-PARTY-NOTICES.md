# Third-party components

`build.ps1` downloads these; they are not stored in this repository, but the installer on the Releases page contains them.
The license texts are in [`licenses`](licenses) and are installed next to the program.

| Component | License | Source |
|-----------|---------|--------|
| LibreHardwareMonitorLib 0.9.6 | MPL-2.0 | https://github.com/LibreHardwareMonitor/LibreHardwareMonitor |
| DiskInfoToolkit 1.1.2 | MPL-2.0 | https://github.com/Blacktempel/DiskInfoToolkit |
| RAMSPDToolkit-NDD 1.4.2 | MPL-2.0 | https://github.com/Blacktempel/RAMSPDToolkit |
| BlackSharp.Core 1.0.7 | MPL-2.0 | https://github.com/Blacktempel/BlackSharp |
| HidSharp 2.6.4 | see `licenses/HidSharp.txt` | https://software.seekye.com/hidsharp |
| .NET libraries (`System.*.dll`) | MIT | https://github.com/dotnet |
| PresentMon 2.3.1 | MIT | https://github.com/GameTechDev/PresentMon |

Not included:

| Component | How it is used |
|-----------|----------------|
| NVIDIA NVML (`nvml.dll`) | part of the NVIDIA driver, loaded at runtime |
| PawnIO 2.2.0, https://pawnio.eu | the setup offers to download the official installer from https://github.com/namazso/PawnIO.Setup and checks its SHA-256 |
