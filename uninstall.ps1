# Removes PC Monitor: scheduled task, Start menu shortcut and "C:\Program Files\PC Monitor".
# Your settings in %APPDATA%\PC Monitor are kept. Asks for UAC once.
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    return
}
$to = 'C:\Program Files\PC Monitor'
if (Get-ScheduledTask -TaskName 'PC Monitor' -ErrorAction SilentlyContinue) {
    Stop-ScheduledTask -TaskName 'PC Monitor'; Unregister-ScheduledTask -TaskName 'PC Monitor' -Confirm:$false
}
Get-Process PCMonitor, PresentMon -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$to\*" } | Stop-Process -Force
Start-Sleep 1
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\ngen.exe" uninstall "$to\PCMonitor.exe" /silent 2>$null | Out-Null
Remove-Item "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Azizx PC Monitor.lnk", "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\PC Monitor.lnk" -ErrorAction SilentlyContinue
Remove-Item $to -Recurse -Force -ErrorAction SilentlyContinue
Write-Host 'Azizx PC Monitor removed.'
