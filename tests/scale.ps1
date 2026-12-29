# Runs the window checks at 125 % and 150 % screen scale and puts the scale back. The screen changes for about half a minute.
$ErrorActionPreference = 'Stop'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Scale {
  [StructLayout(LayoutKind.Sequential)] public struct Path { public uint sLow; public int sHigh; public uint sId, sMode, sFlags; public uint tLow; public int tHigh; public uint tId, tMode, tech, rot, scal, num, den, order; public int avail; public uint tFlags, flags; }
  [StructLayout(LayoutKind.Sequential)] public struct Get { public int type, size; public uint low; public int high; public uint id; public int min, cur, max; }
  [StructLayout(LayoutKind.Sequential)] public struct Set { public int type, size; public uint low; public int high; public uint id; public int rel; }
  [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint p, out uint m);
  [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint p, [Out] Path[] ps, ref uint m, IntPtr ms, IntPtr z);
  [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref Get g);
  [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref Set s);
  static Get Read() {
    uint p, m; GetDisplayConfigBufferSizes(2, out p, out m); var ps = new Path[p]; var ms = Marshal.AllocHGlobal((int)m * 64);
    try { int rc = QueryDisplayConfig(2, ref p, ps, ref m, ms, IntPtr.Zero); if (rc != 0 || p == 0) throw new Exception("query " + rc); } finally { Marshal.FreeHGlobal(ms); }
    var g = new Get { type = -3, size = 32, low = ps[0].sLow, high = ps[0].sHigh, id = ps[0].sId }; int r = DisplayConfigGetDeviceInfo(ref g); if (r != 0) throw new Exception("get " + r); return g;
  }
  static readonly int[] All = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };
  public static int Now() { var g = Read(); return All[g.cur - g.min]; }
  public static void To(int percent) { var g = Read(); var s = new Set { type = -4, size = 24, low = g.low, high = g.high, id = g.id, rel = Array.IndexOf(All, percent) + g.min }; int r = DisplayConfigSetDeviceInfo(ref s); if (r != 0) throw new Exception("set " + r); }
}
'@
$out = Join-Path (Split-Path $PSScriptRoot) 'build-test'; $before = [Scale]::Now(); "scale now: $before%"; $bad = 0
try {
    foreach ($n in 125, 150) {
        [Scale]::To($n); Start-Sleep 2
        $to = "$out\scale$n"; New-Item -ItemType Directory -Force $to | Out-Null
        Push-Location $to; & "$out\Smoke.exe" windows | Where-Object { $_ -match 'FAIL|ALL OK|screen scale' }; $bad += $LASTEXITCODE; Pop-Location
    }
}
finally { [Scale]::To($before); "scale back: $([Scale]::Now())%" }
exit $bad
