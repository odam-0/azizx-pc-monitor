# Compiles the program together with tests\Smoke.cs and runs it. Needs .\build (run build.ps1 once first).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $root 'build-test'
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item "$root\build\*.dll" $out -Force
Copy-Item "$root\src\App.config" "$out\Smoke.exe.config" -Force
$refs = Get-ChildItem $out -Filter *.dll | ForEach-Object { "/r:$($_.FullName)" }
$files = @(Get-ChildItem "$root\src" -Filter *.cs | ForEach-Object { $_.FullName }) + "$PSScriptRoot\Smoke.cs"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /main:Smoke "/resource:$root\src\app.ico,app.ico" (Get-ChildItem "$root\src\lang" -Filter *.txt | ForEach-Object { "/resource:$($_.FullName),lang.$($_.Name)" }) "/out:$out\Smoke.exe" $refs $files
if ($LASTEXITCODE) { throw 'compile failed' }
Push-Location $out; & "$out\Smoke.exe"; $code = $LASTEXITCODE; Pop-Location
exit $code
