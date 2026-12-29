# Builds Azizx PC Monitor into .\build: downloads LibreHardwareMonitorLib (NuGet) and PresentMon, then compiles with the
# C# compiler that ships with Windows (.NET Framework 4.x). No Visual Studio needed.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = $PSScriptRoot
$build = Join-Path $root 'build'
$pkgs = Join-Path $root 'packages'
$lhmVersion = '0.9.6'
$presentMonUrl = 'https://github.com/GameTechDev/PresentMon/releases/download/v2.3.1/PresentMon-2.3.1-x64.exe'

New-Item -ItemType Directory -Force $build, $pkgs | Out-Null

$nuget = Join-Path $pkgs 'nuget.exe'
if (-not (Test-Path $nuget)) {
    Write-Host 'Downloading nuget.exe...'
    Invoke-WebRequest 'https://dist.nuget.org/win-x86-commandline/latest/nuget.exe' -OutFile $nuget
}
Write-Host "Restoring LibreHardwareMonitorLib $lhmVersion..."
& $nuget install LibreHardwareMonitorLib -Version $lhmVersion -OutputDirectory $pkgs -Framework net472 -NonInteractive | Out-Null
if ($LASTEXITCODE) { throw 'nuget install failed' }

# Copy the best .NET Framework build of every package into .\build
foreach ($pkg in Get-ChildItem $pkgs -Directory) {
    foreach ($lib in (Join-Path $pkg.FullName 'runtimes\win-x64\lib'), (Join-Path $pkg.FullName 'lib')) {
        if (-not (Test-Path $lib)) { continue }
        $tfm = 'net472', 'net471', 'net47', 'net462', 'net461', 'net46', 'net45', 'netstandard2.0' |
            Where-Object { Test-Path (Join-Path $lib $_) } | Select-Object -First 1
        if ($tfm) { Get-ChildItem (Join-Path $lib $tfm) -Filter *.dll | Copy-Item -Destination $build -Force; break }
    }
}

$pm = Join-Path $build 'PresentMon.exe'
if (-not (Test-Path $pm)) {
    Write-Host 'Downloading PresentMon...'
    Invoke-WebRequest $presentMonUrl -OutFile $pm
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw ".NET Framework 4 compiler not found at $csc" }
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$lang = Get-ChildItem "$root\src\lang" -Filter *.txt | ForEach-Object { "/resource:$($_.FullName),lang.$($_.Name)" }
$refs = @('System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Core.dll') + (Get-ChildItem $build -Filter *.dll | ForEach-Object { $_.FullName })
$refs += Join-Path $fw 'Facades\netstandard.dll' | Where-Object { Test-Path $_ }
Write-Host 'Compiling...'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /out:"$build\PCMonitor.exe" "/win32icon:$root\src\app.ico" "/resource:$root\src\app.ico,app.ico" $lang ($refs | ForEach-Object { "/r:$_" }) (Get-ChildItem "$root\src" -Filter *.cs | ForEach-Object { $_.FullName })
if ($LASTEXITCODE) { throw 'compile failed' }
Copy-Item "$root\src\App.config" "$build\PCMonitor.exe.config" -Force
Write-Host "Done: $build\PCMonitor.exe"

# The installer: one file with everything above inside
$dist = Join-Path $root 'dist'; $stage = Join-Path $dist 'stage'; $zip = Join-Path $dist 'payload.zip'
Remove-Item $stage, $zip -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "$build\*.dll", "$build\PCMonitor.exe", "$build\PCMonitor.exe.config", "$pm", "$root\LICENSE", "$root\THIRD-PARTY-NOTICES.md" $stage
Copy-Item "$root\licenses" $stage -Recurse
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/win32manifest:$root\setup\setup.manifest" "/resource:$zip,payload.zip" $lang /r:System.IO.Compression.dll "/out:$dist\PCMonitor-Setup.exe" "/win32icon:$root\src\app.ico" "$root\setup\Setup.cs" "$root\src\Lang.cs"
if ($LASTEXITCODE) { throw 'setup compile failed' }
Remove-Item $stage, $zip -Recurse -Force
Write-Host "Done: $dist\PCMonitor-Setup.exe"
