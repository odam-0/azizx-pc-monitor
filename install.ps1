# Installs PC Monitor from .\build into "C:\Program Files\PC Monitor" and starts it at every logon (elevated,
# because CPU temperature and power sensors need admin rights). Run build.ps1 first. Asks for UAC once.
param([string]$User = "$env:USERDOMAIN\$env:USERNAME")
$ErrorActionPreference = 'Stop'
$from = $PSScriptRoot
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -User `"$User`""
    return
}
if (-not (Test-Path "$from\build\PCMonitor.exe")) { throw 'build\PCMonitor.exe not found - run build.ps1 first' }
$to = 'C:\Program Files\PC Monitor'
if (Get-ScheduledTask -TaskName 'PC Monitor' -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName 'PC Monitor' }
Get-Process PCMonitor, PresentMon -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$to\*" } | Stop-Process -Force
Start-Sleep 1
New-Item -ItemType Directory -Force $to | Out-Null
Copy-Item "$from\build\*" $to -Recurse -Force
$a = New-ScheduledTaskAction -Execute "$to\PCMonitor.exe" -WorkingDirectory $to
$t = New-ScheduledTaskTrigger -AtLogOn -User $User
$p = New-ScheduledTaskPrincipal -UserId $User -LogonType Interactive -RunLevel Highest
$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -Priority 7
Register-ScheduledTask -TaskName 'PC Monitor' -Action $a -Trigger $t -Principal $p -Settings $s -Force | Out-Null
# precompile to native code: less memory and a faster start; harmless if it fails
Push-Location $to; & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\ngen.exe" install PCMonitor.exe /silent | Out-Null; Pop-Location
$l = (New-Object -ComObject WScript.Shell).CreateShortcut("$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Azizx PC Monitor.lnk")
$l.TargetPath = "$to\PCMonitor.exe"; $l.WorkingDirectory = $to; $l.Save()
Remove-Item "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\PC Monitor.lnk" -ErrorAction SilentlyContinue
Start-ScheduledTask -TaskName 'PC Monitor'
Write-Host 'Azizx PC Monitor installed and started.'
