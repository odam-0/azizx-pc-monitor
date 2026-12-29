using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct Util { public uint Gpu, Mem; }
    [DllImport("nvml.dll")] public static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] public static extern int nvmlShutdown();
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr dev);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetCount_v2(out uint n);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetName(IntPtr dev, byte[] name, uint len);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetUtilizationRates(IntPtr dev, out Util u);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetTemperature(IntPtr dev, int sensor, out uint t);

    [StructLayout(LayoutKind.Sequential)] public struct GpuMem { public ulong Total, Free, Used; }
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetMemoryInfo(IntPtr dev, out GpuMem m);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetClockInfo(IntPtr dev, int type, out uint mhz);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr dev, out ulong why);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetFanSpeed(IntPtr dev, out uint pct);
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetPowerUsage(IntPtr dev, out uint mw);
    [StructLayout(LayoutKind.Sequential)] public struct Sample { public ulong Time, Val; }
    [DllImport("nvml.dll")] public static extern int nvmlDeviceGetSamples(IntPtr dev, int type, ulong last, out int valType, ref uint n, [In, Out] Sample[] s);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);

    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)]
    public struct MemStatus { public uint Len, Load; public ulong TotalPhys, AvailPhys, A, B, C, D, E; }
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MemStatus m);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint code, byte[] inb, int inl, byte[] outb, int outl, out int ret, IntPtr ov);

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [StructLayout(LayoutKind.Sequential)] public struct Pt { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Pt pos, ref Pt size, IntPtr src, ref Pt srcPos, int key, ref Blend b, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] public static extern bool GetExitCodeProcess(IntPtr h, out int code);
    [DllImport("kernel32.dll")] public static extern bool GetProcessTimes(IntPtr h, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int n);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
}

// All fields are written by the sensor threads and read by the UI thread. NaN = no reading.
class Readings
{
    public volatile float Gpu = float.NaN, GpuTemp = float.NaN, Cpu = float.NaN, CpuTemp = float.NaN, Fps = float.NaN, Low = float.NaN,
        VramFree = float.NaN, VramTotal = float.NaN, GpuClock = float.NaN, GpuFan = float.NaN, GpuPower = float.NaN, CpuClock = float.NaN, CpuPower = float.NaN,
        RamFree = float.NaN, RamTotal = float.NaN, Down = float.NaN, Up = float.NaN;
    public volatile Dictionary<string, float> Disks = new Dictionary<string, float>();
    public readonly ConcurrentDictionary<string, string> Words = new ConcurrentDictionary<string, string>();   // names that go with a value
    public readonly ConcurrentDictionary<string, float[]> Lists = new ConcurrentDictionary<string, float[]>(); // small inline graphs
    // everything measured only on request, by name
    readonly ConcurrentDictionary<string, float> more = new ConcurrentDictionary<string, float>();
    public float this[string id] { get { float v; return more.TryGetValue(id, out v) ? v : float.NaN; } set { more[id] = value; } }
}

static class Log
{
    static readonly object gate = new object();
    static readonly HashSet<string> seen = new HashSet<string>();
    public static void Once(string key, object msg)
    {
        lock (gate)
        {
            if (!seen.Add(key)) return;
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"), DateTime.Now + " " + key + ": " + msg + Environment.NewLine); } catch { }
            var e = msg as Exception; if (e != null) Bugs.Error(e);
        }
    }
}

partial class Sensors
{
    public readonly Readings R = new Readings();
    // Ids of the rows on screen: anything costly that nobody looks at is not measured.
    public volatile HashSet<string> Want = new HashSet<string>();
    bool WantFps { get { return NeedFps || Any("FPS", "LOW", "L01", "FT", "FTG"); } }
    public void SetWant(IEnumerable<string> ids)
    {
        Want = new HashSet<string>(ids);
        NoteWant();
        if (!WantFps) { R.Fps = R.Low = float.NaN; KillPm(); }
    }
    Process pm;
    volatile bool stopping;

    public void Start()
    {
        Run(GpuHwLoop); Run(GpuLoop); Run(CpuLoop); Run(CpuTempLoop); Run(SsdLoop); Run(FpsReadLoop); Run(FpsCalcLoop); Run(NetLoop); Run(DiskLoop); StartExtras();
    }
    static void Run(ThreadStart f) { new Thread(f, 262144) { IsBackground = true }.Start(); }
    public void Stop() { stopping = true; KillPm(); lock (usage) usage.Save(DateTime.Now); }
    void KillPm() { try { if (pm != null && !pm.HasExited) pm.Kill(); } catch { } }

    // Watts. Some drivers (621.47 on the RTX 4060) answer "not supported" to the plain power call but still
    // hand out the raw ~50 Hz power samples, so fall back to the average of the samples since the last call.
    readonly Native.Sample[] powerBuf = new Native.Sample[256];
    ulong powerSeen;
    float GpuWatts(IntPtr dev)
    {
        uint mw;
        if (Native.nvmlDeviceGetPowerUsage(dev, out mw) == 0) return mw / 1000f;
        int type; uint n = (uint)powerBuf.Length;
        if (Native.nvmlDeviceGetSamples(dev, 0, powerSeen, out type, ref n, powerBuf) != 0 || n == 0) return float.NaN;
        double sum = 0;
        for (int i = 0; i < n; i++) { sum += powerBuf[i].Val & 0xFFFFFFFF; powerSeen = Math.Max(powerSeen, powerBuf[i].Time); }
        return (float)(sum / n / 1000);
    }

    // GPU straight from the NVIDIA driver (NVML): counts 3D, CUDA, everything. 2 samples a second, averaged.
    void GpuLoop()
    {
        while (true)
        {
            string name = nvidia;
            if (!gpuKnown || name == null) { nvmlOk = false; Thread.Sleep(500); continue; } // another make of card was chosen
            try
            {
                IntPtr dev = IntPtr.Zero;
                int rc = Native.nvmlInit_v2(); bool started = rc == 0;
                if (started) rc = NvmlCard(name, out dev);
                while (rc == 0 && name == nvidia)
                {
                    float sum = 0; Native.Util u;
                    for (int i = 0; i < 2 && rc == 0; i++) { rc = Native.nvmlDeviceGetUtilizationRates(dev, out u); sum += u.Gpu; Thread.Sleep(500); }
                    uint t = 0;
                    if (rc == 0) rc = Native.nvmlDeviceGetTemperature(dev, 0, out t);
                    if (rc == 0) {
                        nvmlOk = true; R.Gpu = sum / 2; R.GpuTemp = t;
                        // not every card reports these; a missing one shows as a dash
                        Native.GpuMem m; bool ok = Native.nvmlDeviceGetMemoryInfo(dev, out m) == 0;
                        R.VramFree = ok ? m.Free / 1073741824f : float.NaN; R.VramTotal = ok ? m.Total / 1073741824f : float.NaN;
                        uint v;
                        R.GpuClock = Native.nvmlDeviceGetClockInfo(dev, 0, out v) == 0 ? v : float.NaN;
                        R.GpuFan = Native.nvmlDeviceGetFanSpeed(dev, out v) == 0 ? v : float.NaN;
                        R.GpuPower = GpuWatts(dev);
                        ulong why; bool told = Want.Contains("GLIM") && Native.nvmlDeviceGetCurrentClocksThrottleReasons(dev, out why) == 0 && (R.Words["GLIM"] = Limit(why)) != null;
                        R["GLIM"] = told ? 0 : float.NaN;
                    }
                }
                if (rc != 0) Log.Once("nvml", "code " + rc);
                if (started) Native.nvmlShutdown();
            }
            catch (Exception e) { Log.Once("gpu", e); }
            nvmlOk = false; ClearGpu();
            if (name == nvidia) Thread.Sleep(5000);
        }
    }

    void CpuLoop()
    {
        long i0, k0, u0, i1, k1, u1;
        Native.GetSystemTimes(out i0, out k0, out u0);
        while (true)
        {
            Thread.Sleep(1000);
            Native.GetSystemTimes(out i1, out k1, out u1);
            long total = (k1 - k0) + (u1 - u0); // kernel time includes idle
            if (total > 0) R.Cpu = 100f * (total - (i1 - i0)) / total;
            i0 = i1; k0 = k1; u0 = u1;
            var m = new Native.MemStatus { Len = 64 };
            if (Native.GlobalMemoryStatusEx(ref m)) { R.RamTotal = m.TotalPhys / 1073741824f; R.RamFree = m.AvailPhys / 1073741824f; }
        }
    }

    void NetLoop()
    {
        var nics = new List<NetworkInterface>(); var last = new Dictionary<string, long[]>();
        int age = 99; long t0 = Stopwatch.GetTimestamp();
        while (true)
        {
            Thread.Sleep(1000);
            try
            {
                if (age++ >= 30) { nics = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToList(); age = 0; }
                long t1 = Stopwatch.GetTimestamp(); double sec = (t1 - t0) / (double)Stopwatch.Frequency; t0 = t1;
                double down = 0, up = 0, most = 0;
                foreach (var n in nics)
                {
                    var st = n.GetIPStatistics(); long[] o;
                    // busiest adapter, not the sum: VPN and virtual adapters carry the same bytes a second time
                    if (last.TryGetValue(n.Id, out o)) { down = Math.Max(down, (st.BytesReceived - o[0]) / sec); up = Math.Max(up, (st.BytesSent - o[1]) / sec); most = Math.Max(most, st.BytesReceived - o[0] + st.BytesSent - o[1]); }
                    last[n.Id] = new[] { st.BytesReceived, st.BytesSent };
                }
                R.Down = (float)(down / 1048576); R.Up = (float)(up / 1048576); if (most > 0) AddTraffic(most);
            }
            catch (Exception e) { age = 99; Log.Once("net", e); }
        }
    }

    void DiskLoop()
    {
        while (true)
        {
            var d = new Dictionary<string, float>();
            foreach (var id in Want)
            {
                if (id != "SSD" && !id.StartsWith("DISK")) continue;
                try
                {
                    var disk = new DriveInfo(id == "SSD" ? Path.GetPathRoot(Environment.SystemDirectory) : id.Substring(4) + ":\\");
                    d[id] = disk.AvailableFreeSpace / 1073741824f; R["P" + id] = 100f * disk.AvailableFreeSpace / disk.TotalSize;
                }
                catch (Exception) { d[id] = float.NaN; } // unplugged: shows a dash
            }
            R.Disks = d;
            // every 10 seconds, or at once when a new disk row is switched on
            for (int i = 0; i < 20 && !Want.Any(w => (w == "SSD" || w.StartsWith("DISK")) && !d.ContainsKey(w)); i++) Thread.Sleep(500);
        }
    }

    class Chain { public string App; public readonly Queue<double> Times = new Queue<double>(); public double Last; public long Arrived; }
    readonly Dictionary<string, Chain> chains = new Dictionary<string, Chain>();

    void FpsReadLoop()
    {
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PresentMon.exe");
        while (!stopping)
        {
            if (!WantFps) { Thread.Sleep(1000); continue; }
            try
            {
                var psi = new ProcessStartInfo(exe, "--output_stdout --v1_metrics --no_console_stats --no_track_gpu --no_track_input --no_track_display --session_name PCMonitorFps --stop_existing_session --exclude dwm.exe")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                pm = Process.Start(psi);
                pm.PriorityClass = ProcessPriorityClass.Normal; // must keep up with frame events while a game loads the CPU
                pm.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Log.Once("presentmon", e.Data.Replace("\0", "")); };
                pm.BeginErrorReadLine();
                int cApp = -1, cPid = 0, cSwap = 0, cTime = 0; string line;
                while ((line = pm.StandardOutput.ReadLine()) != null)
                {
                    var f = line.Replace("\0", "").Trim().Split(',');
                    if (cApp < 0)
                    {
                        if (!line.Replace("\0", "").Contains("ProcessID")) continue;
                        cApp = 0; cPid = Array.IndexOf(f, "ProcessID"); cSwap = Array.IndexOf(f, "SwapChainAddress"); cTime = Array.IndexOf(f, "TimeInSeconds");
                        if (cPid < 0 || cSwap < 0 || cTime < 0) { Log.Once("presentmon-header", line); return; }
                        continue;
                    }
                    double t;
                    if (f.Length <= cTime || !double.TryParse(f[cTime], NumberStyles.Float, CultureInfo.InvariantCulture, out t)) continue;
                    string key = f[cPid] + "|" + f[cSwap];
                    lock (chains)
                    {
                        Chain c;
                        if (!chains.TryGetValue(key, out c)) chains[key] = c = new Chain { App = f[cApp] };
                        if (c.Last > 0) Frame(f[cPid], f[cSwap], t - c.Last);
                        c.Times.Enqueue(t); c.Last = t; c.Arrived = Stopwatch.GetTimestamp();
                        while (c.Times.Count > 2 && t - c.Times.Peek() > (Want.Contains("L01") ? 60.0 : 10.0)) c.Times.Dequeue();
                    }
                }
            }
            catch (Exception e) { Log.Once("fps", e); }
            if (!stopping && WantFps) Thread.Sleep(5000);
        }
    }

    // FPS of the app in front. Browsers draw from a helper process, so match by exe name and take the busiest one.
    void FpsCalcLoop()
    {
        uint lastPid = 0; string name = "";
        while (true)
        {
            Thread.Sleep(1000);
            if (!WantFps) continue;
            float best = float.NaN, low = float.NaN, low01 = float.NaN; float[] line = null;
            try
            {
                uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
                if (pid != lastPid)
                {
                    name = ""; lastPid = 0;
                    if (pid != 0) using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName + ".exe";
                    lastPid = pid;
                }
                long now = Stopwatch.GetTimestamp();
                lock (chains)
                {
                    foreach (var k in chains.Where(c => now - c.Value.Arrived > 2 * Stopwatch.Frequency).Select(c => c.Key).ToList()) chains.Remove(k);
                    foreach (var c in chains.Values)
                    {
                        if (!c.App.Equals(name, StringComparison.OrdinalIgnoreCase) || c.Times.Count < 2) continue;
                        var all = c.Times.ToArray();
                        int from = all.Length - 1; while (from > 0 && c.Last - all[from - 1] <= 1.0) from--;
                        if (from == all.Length - 1) from--;
                        double span = c.Last - all[from];
                        if (span <= 0) continue;
                        float fps = (float)((all.Length - 1 - from) / span);
                        if (best >= fps) continue;
                        best = fps; low = low01 = float.NaN;
                        // the frame time that only 1% of the last 10 seconds (0.1% of the last minute) of frames were slower than
                        if (Want.Contains("LOW")) low = Slow(all, 10, 0.99, 100);
                        if (Want.Contains("L01")) low01 = Slow(all, 60, 0.999, 1000);
                        if (Want.Contains("FTG")) line = LastFrames(all, 90);
                    }
                }
            }
            catch (ArgumentException) { } // the foreground process just exited
            catch (Exception e) { Log.Once("fpscalc", e); }
            R.Fps = best; R.Low = low; R["L01"] = low01; R["FTG"] = line == null ? float.NaN : 1000 / best; if (line != null) R.Lists["FTG"] = line;
        }
    }
    public static float Slow(double[] times, double seconds, double share, int atLeast)
    {
        int from = Array.FindIndex(times, x => times[times.Length - 1] - x <= seconds), n = times.Length - 1 - from; if (n < atLeast) return float.NaN;
        var gaps = new double[n]; for (int i = 0; i < n; i++) gaps[i] = times[from + i + 1] - times[from + i];
        Array.Sort(gaps); double g = gaps[(int)(n * share)]; return g > 0 ? (float)(1 / g) : float.NaN;
    }
    static float[] LastFrames(double[] times, int count)
    {
        int n = Math.Min(count, times.Length - 1); var ms = new float[n];
        for (int i = 0; i < n; i++) ms[i] = (float)(1000 * (times[times.Length - n + i] - times[times.Length - n + i - 1]));
        return ms;
    }
}

class Metric
{
    public string Id, Label, Name, Widest;             // Widest = longest text it can show, keeps the panel from jittering
    public Func<Readings, Settings, float> Value;
    public Func<Readings, float> Temp;                  // null when it has no temperature
    public Func<float, Settings, string> Text;
    public Func<Readings, int> Level = r => 0;          // 0 normal, 1 warning, 2 critical
    public bool Hw;                                     // needs a sensor that not every PC has
    public volatile bool Seen, TempSeen;                // it has shown a value at least once
    public int Draw;                                    // 0 text, 1 a small line, 2 bars
    public float Full;                                  // graph scale, 0 = automatic

    public string Title { get { return Id.StartsWith("DISK") ? L.F("{0}: disk, bo'sh joy", Id.Substring(4)) : L.T(Name); } }
    public string Short { get { return Id.StartsWith("DISK") ? Label : L.T(Label); } }
    static string N(float v, string f) { return v.ToString(f, CultureInfo.InvariantCulture); }
    static int Low(float v, float warn, float hot) { return v <= hot ? 2 : v <= warn ? 1 : 0; }
    static string Net(float v) { return v < 1 ? N(v * 1024, "0' KB/s'") : N(v, v < 100 ? "0.0' MB/s'" : "0' MB/s'"); }
    static float Mem(float free, float total, Settings s) { return s.MemMode == 0 ? free : s.MemMode == 1 ? total - free : 100 * (total - free) / total; }
    static string MemText(float v, Settings s) { return N(v, s.MemMode == 2 ? "0'%'" : "0.0' GB'"); }
    static int High(float v, float warn, float hot) { return v >= hot ? 2 : v >= warn ? 1 : 0; }
    static string Deg(float v, Settings s) { return N(s.Fahrenheit ? v * 9 / 5 + 32 : v, "0") + "\u00B0"; }
    static string Size(float gb) { return gb < 1 ? N(gb * 1024, "0' MB'") : gb < 1000 ? N(gb, gb < 10 ? "0.0' GB'" : "0' GB'") : N(gb / 1024, "0.0' TB'"); }
    static string Cut(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "\u2026"; }
    static string Clock(float min) { return (int)min / 60 + ":" + ((int)min % 60).ToString("00", CultureInfo.InvariantCulture); }
    static Readings Live;                               // for rows that show a name next to the number
    public static void Use(Readings r) { Live = r; }
    static string Word(string id) { string s; return Live != null && Live.Words.TryGetValue(id, out s) ? s : ""; }
    // rows that only show a value measured by name
    static Metric Plain(string id, string label, string name, string widest, Func<float, Settings, string> text, bool hw = false, Func<Readings, int> level = null, float full = 0)
    {
        return new Metric { Id = id, Label = label, Name = name, Widest = widest, Value = (r, s) => r[id], Text = text, Hw = hw, Level = level ?? (r => 0), Full = full };
    }
    static float Disk(Readings r, string id) { float v; return r.Disks.TryGetValue(id, out v) ? v : float.NaN; }

    public static readonly List<Metric> All = Make();
    static List<Metric> Make()
    {
        Func<float, Settings, string> pct = (v, s) => N(v, "0'%'"), num = (v, s) => N(v, "0"), mhz = (v, s) => N(v, "0' MHz'"), gb = (v, s) => N(v, v < 10 ? "0.0' GB'" : "0' GB'");
        var l = new List<Metric>
        {
            new Metric { Id = "FPS", Label = "FPS", Name = "FPS", Widest = "888", Value = (r, s) => r.Fps, Text = num },
            new Metric { Id = "LOW", Label = "1%", Name = "1% low FPS (qotishlarni ko'rsatadi)", Widest = "888", Value = (r, s) => r.Low, Text = num },
            new Metric { Hw = true, Id = "GPU", Label = "GPU", Name = "GPU yuklamasi", Widest = "100%", Value = (r, s) => r.Gpu, Temp = r => r.GpuTemp, Text = pct, Full = 100 },
            new Metric { Hw = true, Id = "VRAM", Label = "VRAM", Name = "Video xotira (VRAM)", Widest = "88.8 GB", Value = (r, s) => Mem(r.VramFree, r.VramTotal, s), Text = MemText, Level = r => Low(100 * r.VramFree / r.VramTotal, 10, 4) },
            new Metric { Hw = true, Id = "GCLK", Label = "GPU Hz", Name = "GPU chastotasi", Widest = "8888 MHz", Value = (r, s) => r.GpuClock, Text = mhz },
            new Metric { Hw = true, Id = "GFAN", Label = "FAN", Name = "GPU ventilyatori", Widest = "100%", Value = (r, s) => r.GpuFan, Text = pct, Full = 100 },
            new Metric { Hw = true, Id = "GPWR", Label = "GPU W", Name = "GPU quvvati (vatt)", Widest = "888 W", Value = (r, s) => r.GpuPower, Text = (v, s) => N(v, "0' W'") },
            new Metric { Id = "CPU", Label = "CPU", Name = "CPU yuklamasi", Widest = "100%", Value = (r, s) => r.Cpu, Temp = r => r.CpuTemp, Text = pct, Full = 100 },
            new Metric { Hw = true, Id = "CCLK", Label = "CPU Hz", Name = "CPU chastotasi", Widest = "8888 MHz", Value = (r, s) => r.CpuClock, Text = mhz },
            new Metric { Hw = true, Id = "CPWR", Label = "CPU W", Name = "CPU quvvati (vatt)", Widest = "888 W", Value = (r, s) => r.CpuPower, Text = (v, s) => N(v, "0' W'") },
            new Metric { Id = "RAM", Label = "RAM", Name = "Operativ xotira (RAM)", Widest = "88.8 GB", Value = (r, s) => Mem(r.RamFree, r.RamTotal, s), Text = MemText, Level = r => Low(100 * r.RamFree / r.RamTotal, 10, 5) },
            new Metric { Id = "SSD", Label = "SSD", Name = "Windows diski: bo'sh joy", Widest = "888 GB", Value = (r, s) => Disk(r, "SSD"), Temp = r => r["TSSD"], Text = gb, Level = r => Low(r["PSSD"], 10, 5) },
            new Metric { Id = "DOWN", Label = "\u2193", Name = "Internet: yuklab olish tezligi", Widest = "88.8 MB/s", Value = (r, s) => r.Down, Text = (v, s) => Net(v) },
            new Metric { Id = "UP", Label = "\u2191", Name = "Internet: yuborish tezligi", Widest = "88.8 MB/s", Value = (r, s) => r.Up, Text = (v, s) => Net(v) },
            new Metric { Id = "TIME", Label = "Soat", Name = "Soat", Widest = "88:88", Value = (r, s) => 0, Text = (v, s) => DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture) },
            new Metric { Id = "UPT", Label = "Yoniq", Name = "Kompyuter yoniq turgan vaqt", Widest = "888:88", Value = (r, s) => Stopwatch.GetTimestamp() / Stopwatch.Frequency / 60, Text = (v, s) => (int)v / 60 + ":" + ((int)v % 60).ToString("00") },
        };
        Func<float, Settings, string> watt = (v, s) => N(v, "0' W'"), rpm = (v, s) => N(v, "0"), net = (v, s) => Net(v), size = (v, s) => Size(v);
        l.InsertRange(2, new[]
        {
            Plain("L01", "0.1%", "0.1% low FPS (oxirgi daqiqa)", "888", num),
            Plain("AVG", "O'rt", "O'yindagi o'rtacha FPS", "888", num),
            new Metric { Id = "FT", Label = "Kadr", Name = "Kadr vaqti (ms)", Widest = "88.8 ms", Value = (r, s) => 1000 / r.Fps, Text = (v, s) => N(v, "0.0' ms'") },
            Plain("FTG", "Kadr", "Kadr vaqti grafigi", "88888888", num),
            Plain("GAME", "O'yin", "O'yin nomi", "888888888888", (v, s) => Cut(Word("GAME"), 18)),
            Plain("PLAY", "Vaqt", "O'yinda o'tgan vaqt", "88:88", (v, s) => Clock(v))
        });
        l.InsertRange(l.FindIndex(m => m.Id == "CPU"), new[]
        {
            Plain("HOT", "Hot", "GPU eng issiq nuqtasi (hot spot)", "188\u00B0", Deg, true, r => High(r["HOT"], 95, 105)),
            Plain("VTMP", "VRAM", "Video xotira harorati", "188\u00B0", Deg, true, r => High(r["VTMP"], 95, 105)),
            Plain("VCLK", "VRAM Hz", "Video xotira chastotasi", "88888 MHz", mhz, true),
            Plain("GLIM", "Limit", "GPU nega sekinlashgan (NVIDIA)", "issiqlik", (v, s) => L.T(Word("GLIM")), true)
        });
        l.InsertRange(l.FindIndex(m => m.Id == "RAM"), new[]
        {
            Plain("HOTC", "Yadro", "Eng issiq yadro harorati", "188\u00B0", Deg, true, r => High(r["HOTC"], 90, 98)),
            Plain("CMAX", "Yadro", "Eng band yadro yuklamasi", "100%", pct, true, null, 100),
            Plain("CORES", "Yadrolar", "Har yadro yuklamasi (ustunchalar)", "8888888888", num, true),
            Plain("CFAN", "CPU fan", "CPU ventilyatori (RPM)", "8888", rpm, true),
            Plain("SFAN", "Korpus", "Korpus ventilyatori (RPM)", "8888", rpm, true),
            Plain("TOPC", "Band", "Eng ko'p CPU yeyayotgan dastur", "888888888888 100%", (v, s) => Cut(Word("TOPC"), 14) + " " + N(v, "0'%'"))
        });
        l.InsertRange(l.FindIndex(m => m.Id == "SSD"), new[]
        {
            Plain("RCLK", "RAM Hz", "RAM chastotasi", "8888 MHz", mhz, true),
            Plain("TOPR", "RAM", "Eng ko'p RAM yeyayotgan dastur", "888888888888 88.8 GB", (v, s) => Cut(Word("TOPR"), 14) + " " + Size(v))
        });
        l.InsertRange(l.FindIndex(m => m.Id == "DOWN"), new[]
        {
            Plain("DREAD", "O'qish", "Disk: o'qish tezligi", "88.8 MB/s", net, true),
            Plain("DWRITE", "Yozish", "Disk: yozish tezligi", "88.8 MB/s", net, true),
            Plain("DBUSY", "Disk", "Disk bandligi", "100%", pct, true, null, 100),
            Plain("LIFE", "SSD umri", "SSD sog'ligi (eng yomon disk)", "100%", pct, true, r => Low(r["LIFE"], 20, 10))
        });
        l.InsertRange(l.FindIndex(m => m.Id == "TIME"), new[]
        {
            Plain("PING", "Ping", "Internet: ping", "888 ms", (v, s) => N(v, "0' ms'"), false, r => High(r["PING"], 100, 200)),
            Plain("LOSS", "Yo'qolgan", "Internet: yo'qolgan paketlar", "100%", (v, s) => N(v, "0'%'"), false, r => High(r["LOSS"], 2, 10)),
            Plain("TDAY", "Bugun", "Internet: bugungi trafik", "888 GB", size),
            Plain("TMON", "Oy", "Internet: shu oydagi trafik", "888 GB", size),
            Plain("WIFI", "Wi-Fi", "Wi-Fi signali", "100%", pct, true, r => Low(r["WIFI"], 40, 20), 100),
            Plain("BAT", "Batareya", "Batareya", "100%", pct, true, r => Low(r["BAT"], 25, 10), 100),
            Plain("BATW", "Bat W", "Batareya: quvvati (minus = sarflanyapti)", "-88.8 W", (v, s) => N(v, "0.0' W'"), true),
            Plain("BATT", "Qoldi", "Batareya: qolgan vaqt", "88:88", (v, s) => Clock(v), true, r => Low(r["BATT"], 30, 10)),
            Plain("WALL", "~W", "Butun kompyuter vatti (taxminan)", "888 W", watt, true),
            Plain("KWH", "Tok", "Bugungi tok (taxminan)", "88.88 kVt\u00B7s", (v, s) => App.Cfg.KwhPrice > 0 ? N(v * App.Cfg.KwhPrice, "#,0") + L.T(" so'm") : N(v, "0.00") + L.T(" kVt\u00B7s"), true),
            Plain("HZ", "Monitor", "Monitor chastotasi", "888 Hz", (v, s) => N(v, "0' Hz'"), true),
            Plain("VOL", "Ovoz", "Ovoz balandligi", "100%", pct, true, null, 100),
            new Metric { Id = "DATE", Label = "Sana", Name = "Sana", Widest = "88.88.8888", Value = (r, s) => 0, Text = (v, s) => DateTime.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) }
        });
        l.Find(m => m.Id == "FTG").Draw = 1; l.Find(m => m.Id == "CORES").Draw = 2;
        string sys = Path.GetPathRoot(Environment.SystemDirectory);
        foreach (var d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Fixed || d.Name.Equals(sys, StringComparison.OrdinalIgnoreCase)) continue;
            string c = d.Name.Substring(0, 1), id = "DISK" + c;
            l.Add(new Metric { Id = id, Label = c + ":", Name = c + ": disk, bo'sh joy", Widest = "8888 GB", Value = (r, s) => Disk(r, id), Temp = r => r["T" + id], Text = gb, Level = r => Low(r["P" + id], 10, 5) });
        }
        return l;
    }
}

// How the panel looks. Stored in %APPDATA%\PC Monitor\settings.ini, or profil1..3.ini for a profile.
class Settings
{
    public string Items = "FPS,GPU,CPU,RAM,SSD", FontName = "Segoe UI";
    public int Layout, Columns = 2;                       // 0 stacked, 1 side by side, 2 grid with Columns columns
    public int Opacity = 92, TextOpacity = 100, Scale = 100, Radius = 8, Spacing = 4, X, Y;
    public int Anchor;                                    // 0 automatic, 1..9 = screen position like a 3x3 grid
    public int Adapt;                                     // text colours follow the screen: 0 off, 1 black or white, 2 tinted like the picture
    public int MemMode, Interval = 1, WarnTemp = 80, HotTemp = 90;
    public bool Custom, Temps = true, Fahrenheit, Labels = true, Bold, Outline, Graph, Alerts = true, OnlyGames, Hotkeys = true;
    public Color Text = Color.FromArgb(0xF2, 0xF4, 0xF7), Label = Color.FromArgb(0x9A, 0xA4, 0xB2), Back = Color.FromArgb(0x10, 0x13, 0x18), Line = Color.FromArgb(0x4D, 0xA3, 0xFF);

    static string FileOf(int profile) { return Store.At(profile == 0 ? "settings.ini" : "profil" + profile + ".ini"); }
    public static bool Exists(int profile) { return File.Exists(FileOf(profile)); }
    public List<Metric> Shown() { return Items.Split(',').Distinct().Select(i => Metric.All.Find(m => m.Id == i)).Where(m => m != null).ToList(); }

    public static Settings Load(int profile) { return Load(FileOf(profile)); }
    public static Settings Load(string path)
    {
        var s = new Settings();
        try
        {
            Store.Load(s, path);
            if (File.Exists(path) && !File.ReadAllLines(path).Any(l => l.StartsWith("Items="))) // version 1 files had one line per row, e.g. RAM=0
                s.Items = string.Join(",", s.Items.Split(',').Except(File.ReadAllLines(path).Where(l => l.EndsWith("=0")).Select(l => l.Substring(0, l.Length - 2))));
        }
        catch (Exception e) { Log.Once("settings-load", e); }
        s.Fix();
        return s;
    }
    static int C(int v, int min, int max) { return Math.Max(min, Math.Min(max, v)); }
    void Fix()
    {
        Layout = C(Layout, 0, 2); Columns = C(Columns, 2, 6); Opacity = C(Opacity, 0, 100); TextOpacity = C(TextOpacity, 20, 100); Scale = C(Scale, 60, 300);
        Radius = C(Radius, 0, 24); Spacing = C(Spacing, 0, 20); Anchor = C(Anchor, 0, 9); MemMode = C(MemMode, 0, 2); Interval = C(Interval, 1, 10);
        WarnTemp = C(WarnTemp, 40, 110); Adapt = C(Adapt, 0, 2); HotTemp = C(HotTemp, 40, 110);
        if (Shown().Count == 0) Items = "FPS,GPU,CPU,RAM,SSD"; // an empty panel could not be found again
    }
    // The look a new user is offered: one line in the top right corner that takes its colours from the screen.
    public static Settings Recommended() { return Preset(4, new Settings { Anchor = 3, WarnTemp = 68, Adapt = 2 }); }
    // Ready-made looks: 0 simple, 1 minimal, 2 gamer, 3 full, 4 recommended. Place and limits stay as they are.
    public static Settings Preset(int n, Settings now)
    {
        var p = new Settings { X = now.X, Y = now.Y, Custom = now.Custom, Anchor = now.Anchor, Hotkeys = now.Hotkeys, OnlyGames = now.OnlyGames, WarnTemp = now.WarnTemp, HotTemp = now.HotTemp, Interval = now.Interval, Adapt = now.Adapt };
        if (n == 1) { p.Items = "FPS,GPU,CPU"; p.Layout = 1; p.Temps = false; p.Scale = 90; p.Opacity = 60; }
        if (n == 2) { p.Items = "FPS,LOW,FTG,GPU,HOT,GPWR,VRAM,CPU,CPWR,RAM,PLAY"; p.Outline = true; p.Opacity = 45; p.MemMode = 1; }
        if (n == 3) { p.Items = "FPS,LOW,FT,FTG,GPU,HOT,GCLK,GPWR,GFAN,VRAM,CPU,CORES,CCLK,CPWR,CFAN,TOPC,RAM,TOPR,SSD,DREAD,DWRITE,DBUSY,DOWN,UP,BAT,BATT,TIME,UPT"; p.Layout = 2; p.Columns = 3; p.MemMode = 1; }
        if (n == 4) { p.Items = "RAM,FPS,VRAM,GPWR,CPWR,DOWN,UP"; p.FontName = "Verdana"; p.Layout = 1; p.Opacity = 0; p.Scale = 80; p.Radius = 24; p.MemMode = 1; p.Temps = false; p.Bold = p.Outline = true; p.Adapt = 2; p.Text = Color.White; p.Label = Color.FromArgb(0xD5, 0xDB, 0xE3); }
        return p;
    }
    public void Save(int profile) { try { Store.Save(this, FileOf(profile)); } catch (Exception e) { Log.Once("settings-save", e); } }
}

// What lies behind one row, and the text colours that stay readable on it.
class Tone
{
    public bool Light = true, Busy; public Color Value, Label; bool started;
    public float Behind;                                // luminance, 0 black .. 1 white

    static float Lin(float v) { v /= 255; return v <= 0.04045f ? v / 12.92f : (float)Math.Pow((v + 0.055) / 1.055, 2.4); }
    public static float Lum(float r, float g, float b) { return 0.2126f * Lin(r) + 0.7152f * Lin(g) + 0.0722f * Lin(b); }
    static float Contrast(float a, float b) { return (Math.Max(a, b) + 0.05f) / (Math.Min(a, b) + 0.05f); }
    static int Mix(int a, int b, float t) { return (int)Math.Round(a + (b - a) * t); }
    static Color Mix(Color a, Color b, float t) { return Color.FromArgb(Mix(a.R, b.R, t), Mix(a.G, b.G, t), Mix(a.B, b.B, t)); }

    // Moves a colour towards white (or black on a light backdrop) until it has the wanted contrast (WCAG ratio).
    public Color Fit(Color c, float ratio)
    {
        for (int i = 0; i <= 12; i++)
        {
            var m = Mix(c, Light ? Color.White : Color.Black, i / 12f); float l = Lum(m.R, m.G, m.B);
            if (Light == l > Behind && Contrast(l, Behind) >= ratio) return m;
        }
        return Light ? Color.White : Color.Black;
    }
    // Returns true when the colours moved enough to be worth redrawing.
    public bool Update(float r, float g, float b, float lum, float spread, int mode)
    {
        Behind = lum; Busy = spread > (Busy ? 0.12f : 0.17f);
        // the side with more contrast wins; the margin stops flicker on mid-grey
        float white = Contrast(1, lum), black = Contrast(0, lum);
        if (Light ? black > white * 1.25f : white > black * 1.25f) Light = !Light;
        Color a, n;
        if (mode == 2)
        {
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), sat = max <= 0 ? 0 : (max - min) / max;
            // keep the hue of the picture, push its colourfulness, then set how light the text starts
            float boost = sat < 0.06f ? 0 : 2.2f, mid = (max + min) / 2, aim = boost > 0 ? (Light ? 200 : 60) : Light ? 240 : 16;
            Func<float, int> f = v => (int)Math.Max(0, Math.Min(255, aim + (v - mid) * boost * (max > 1 ? Math.Min(3, 160 / max) : 0)));
            var tint = Color.FromArgb(f(r), f(g), f(b)); a = Fit(tint, 5); n = boost > 0 ? Fit(tint, 4) : Fit(Light ? Color.FromArgb(0xC4, 0xCA, 0xD2) : Color.FromArgb(0x3A, 0x40, 0x49), 4.5f);
        }
        else { a = Light ? Color.White : Color.FromArgb(0x0B, 0x0D, 0x10); n = Fit(Light ? Color.FromArgb(0xC4, 0xCA, 0xD2) : Color.FromArgb(0x3A, 0x40, 0x49), 4.5f); }
        float t = started ? 0.6f : 1; Color v0 = Value, l0 = Label;
        Value = Near(a, Value) ? a : Mix(Value, a, t); Label = Near(n, Label) ? n : Mix(Label, n, t);
        bool moved = !started || !Near(v0, Value) || !Near(l0, Label); started = true;
        if (!moved) { Value = v0; Label = l0; }
        return moved;
    }
    static bool Near(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 12; }
}

class Overlay : Form
{
    readonly System.Windows.Forms.Timer look = new System.Windows.Forms.Timer { Interval = 250 };
    readonly Dictionary<string, Tone> tones = new Dictionary<string, Tone>();
    readonly Dictionary<string, Rectangle> areas = new Dictionary<string, Rectangle>(); // where each row was drawn last, in panel pixels
    int panelW; int[] drawnPx = new int[0], screenPx = new int[0]; int drawnW, drawnH, drawnAlpha;
    public Settings Cfg = Settings.Load(0);
    public bool UserHidden, HotkeysFailed;
    public Action OpenSettings = () => { };
    public int Slot;                                    // profile in use because of a game, 0 = the normal settings
    public GameWatch Games;
    public static Action<Bitmap> Tap;                   // tests: the picture goes here and nothing appears on the screen
    readonly System.Windows.Forms.Timer gameTimer = new System.Windows.Forms.Timer { Interval = 1000 };
    static readonly Color Warn = Color.FromArgb(0xFF, 0xB4, 0x3D), Hot = Color.FromArgb(0xFF, 0x5C, 0x5C);
    readonly Sensors sensors;
    public Sensors Sensors { get { return sensors; } }
    // A sensor that has not answered for this long is taken as missing on this PC and its row is left out.
    public bool Missing(Metric m) { return m.Hw && !m.Seen && sensors.Waited(m.Id) > 15; }
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Dictionary<string, Queue<float>> history = new Dictionary<string, Queue<float>>();
    readonly Graphics ruler = Graphics.FromImage(new Bitmap(1, 1));
    static readonly StringFormat Fmt = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces };
    Font font, bold; string fontKey = "", drawn = "";
    bool editing, moving; string keysOn = "off"; int lastX, lastY;

    class Cell { public Metric M; public string Text, Temp; public Color Color, TempColor; public float[] Spark; }
    readonly HeatAlarm alarm = new HeatAlarm(); readonly CsvLog csv = new CsvLog();
    int beat; // makes rows with an inline graph redraw every time

    public Overlay(Sensors ready = null)
    {
        sensors = ready ?? new Sensors();
        Text = "Azizx PC Monitor"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Size = new Size(160, 110);
        ruler.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        sensors.SetWant(Cfg.Shown().Select(m => m.Id));
        Metric.Use(sensors.R); sensors.GpuWish = App.Cfg.Gpu; if (ready == null) sensors.Start();
        Games = new GameWatch(sensors); Games.Started = s => UseProfile(App.Rule(s.Exe).Profile); Games.Ended = GameEnded;
        gameTimer.Tick += (s, e) => { Games.Tick(); ShowGame(); }; gameTimer.Start();
        int n = 0;
        // the runtime would let garbage pile up to ~25 MB before cleaning; once in a while keeps memory flat
        timer.Tick += (s, e) => { if (!moving) Tick(true); if (++n % 60 == 0) GC.Collect(); };
        timer.Interval = Cfg.Interval * 1000; timer.Start();
        look.Tick += (s, e) => { if (Visible) look.Interval = FullScreenInFront(FrontScreen().Bounds) ? 1000 : 250; Adapt(); }; // gentler on games
    }
    public void StopSensors() { sensors.Stop(); csv.Close(); }

    void ShowGame()
    {
        var r = sensors.R; var g = Games.Now ?? Games.Sessions.LastOrDefault();
        if (g == null) { r["GAME"] = r["PLAY"] = r["AVG"] = float.NaN; return; }
        r.Words["GAME"] = g.Name; r["GAME"] = 0; r["PLAY"] = (float)(DateTime.Now - g.Start).TotalMinutes;
        var f = g.Best(); r["AVG"] = f.Count > 1 ? f.Average : g.Fps.Average;
    }
    void UseProfile(int n)
    {
        if (n == Slot || n > 0 && !Settings.Exists(n)) return;
        if (Slot == 0) Cfg.Save(0);
        Slot = n; Cfg = Settings.Load(n); Apply(); ProfileChanged();
    }
    public Action ProfileChanged = () => { };
    void GameEnded(Session s, GameReport r)
    {
        if (Games.Sessions.Count == 0) UseProfile(0);
        if (r == null) return;
        r.Append();
        if (App.Cfg.Report) new ReportWindow(r, true, Games.Forget, () => new HistoryWindow().Show()).Show();
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        // topmost + layered + no taskbar/Alt-Tab + never takes focus + click-through unless being edited
        get { var p = base.CreateParams; p.ExStyle |= 0x8 | 0x80000 | 0x80 | 0x8000000 | (editing ? 0 : 0x20); return p; }
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Apply(); }

    public void Apply()
    {
        sensors.SetWant(Cfg.Shown().Select(m => m.Id));
        if (timer.Interval != Cfg.Interval * 1000) timer.Interval = Cfg.Interval * 1000;
        string keys = Cfg.Hotkeys ? App.Cfg.KeyToggle + "," + App.Cfg.KeySettings + "," + App.Cfg.KeyMini : "off";
        if (Tap == null && keys != keysOn)
        {
            keysOn = keys; HotkeysFailed = false;
            Native.UnregisterHotKey(Handle, 1); Native.UnregisterHotKey(Handle, 2); Native.UnregisterHotKey(Handle, 3);
            if (Cfg.Hotkeys) HotkeysFailed = !HotKey.Register(Handle, 1, App.Cfg.KeyToggle) | !HotKey.Register(Handle, 2, App.Cfg.KeySettings) | !HotKey.Register(Handle, 3, App.Cfg.KeyMini);
        }
        if (Cfg.Adapt == 0) tones.Clear();
        look.Enabled = Cfg.Adapt != 0;
        drawn = ""; if (!moving) Tick(false);
    }

    static void ReadPixels(Bitmap b, ref int[] to)
    {
        int n = b.Width * b.Height; if (to.Length != n) to = new int[n];
        var l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        Marshal.Copy(l.Scan0, to, 0, n); b.UnlockBits(l);
    }
    // Our own background only (no letters, graph or frame): there the screen shows what the eye sees behind the text.
    bool IsBackdrop(int px, int alpha)
    {
        if (Math.Abs(((px >> 24) & 255) - alpha) > 1) return false;
        return alpha < 200 || Math.Abs(((px >> 16) & 255) - Cfg.Back.R) + Math.Abs(((px >> 8) & 255) - Cfg.Back.G) + Math.Abs((px & 255) - Cfg.Back.B) < 12;
    }
    void Adapt()
    {
        if (!Visible || moving || drawnW == 0) return;
        try
        {
            using (var b = new Bitmap(drawnW, drawnH, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(lastX, lastY, 0, 0, b.Size);
                ReadPixels(b, ref screenPx);
            }
        }
        catch (System.ComponentModel.Win32Exception) { return; } // lock screen or UAC prompt: nothing to read
        if (Judge(drawnPx, screenPx, drawnW, drawnH, drawnAlpha, areas, tones)) { drawn = ""; Tick(false); }
    }
    // Compares what we drew with what the screen shows there; returns true when some text needs other colours.
    bool Judge(int[] ours, int[] screen, int w, int h, int alpha, Dictionary<string, Rectangle> areas, Dictionary<string, Tone> tones)
    {
        bool moved = false;
        foreach (var a in areas)
        {
            double r = 0, g = 0, b = 0, l = 0, l2 = 0; int n = 0;
            var q = Rectangle.Intersect(a.Value, new Rectangle(0, 0, w, h));
            for (int y = q.Top; y < q.Bottom; y += 2)
                for (int x = q.Left; x < q.Right; x += 2)
                {
                    int i = y * w + x; if (!IsBackdrop(ours[i], alpha)) continue;
                    int p = screen[i], pr = (p >> 16) & 255, pg = (p >> 8) & 255, pb = p & 255; double lum = (0.2126 * pr + 0.7152 * pg + 0.0722 * pb) / 255;
                    r += pr; g += pg; b += pb; l += lum; l2 += lum * lum; n++;
                }
            if (n < 20) continue;
            r /= n; g /= n; b /= n; l /= n;
            Tone t; if (!tones.TryGetValue(a.Key, out t)) tones[a.Key] = t = new Tone();
            bool busy = t.Busy;
            moved |= t.Update((float)r, (float)g, (float)b, Tone.Lum((float)r, (float)g, (float)b), (float)Math.Sqrt(Math.Max(0, l2 / n - l * l)), Cfg.Adapt) | busy != t.Busy;
        }
        return moved;
    }
    public Action StateChanged = () => { };             // hidden, shrunk or dragged, for the settings window
    public Action Ticked = () => { };                   // new values or another look, for the preview there
    public void Toggle() { UserHidden = !UserHidden; Apply(); StateChanged(); }
    // Shrunk: one short line with the first rows of the list, at the same edge of the screen.
    public const int MiniRows = 3;
    bool Graph { get { return Cfg.Graph && !App.Cfg.Mini; } }
    public void ToggleMini()
    {
        var a = App.Cfg; if (!a.Mini) { a.PanelW = panelW; var b = Screen.FromPoint(new Point(lastX + panelW / 2, lastY)).Bounds; a.MiniRight = lastX + panelW / 2 > b.Left + b.Width / 2; }
        a.Mini = !a.Mini; UserHidden = false; App.Save(); Apply(); StateChanged();
    }

    // While the settings window is open the panel takes the mouse and can be dragged; otherwise clicks go through it.
    public void SetEditing(bool on)
    {
        editing = on;
        int ex = Native.GetWindowLong(Handle, -20);
        Native.SetWindowLong(Handle, -20, on ? ex & ~0x20 : ex | 0x20);
        Apply();
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84 && editing) { m.Result = new IntPtr(2); return; }   // WM_NCHITTEST: whole panel acts as a title bar
        if (m.Msg == 0xA3) return;                                             // a double click must not maximise it
        if (m.Msg == 0x312) { int key = m.WParam.ToInt32(); if (key == 1) Toggle(); else if (key == 3) ToggleMini(); else OpenSettings(); return; } // WM_HOTKEY
        if (m.Msg == 0x231) moving = true;
        base.WndProc(ref m);
        if (m.Msg == 0x232)
        {
            moving = false; Native.Rect r; Native.GetWindowRect(Handle, out r);
            if (r.L != lastX || r.T != lastY) 
            {
                Cfg.Custom = true; Cfg.X = r.L; Cfg.Y = r.T;
                if (App.Cfg.Mini && App.Cfg.PanelW > r.R - r.L)
                {
                    var b = Screen.FromPoint(new Point((r.L + r.R) / 2, r.T)).Bounds; App.Cfg.MiniRight = (r.L + r.R) / 2 > b.Left + b.Width / 2 && r.R - App.Cfg.PanelW >= b.Left;
                    if (App.Cfg.MiniRight) Cfg.X = r.R - App.Cfg.PanelW; App.Save();
                }
                Cfg.Save(Slot);
            }
            Apply(); StateChanged();
        }
    }

    static Screen FrontScreen() { return Screen.FromHandle(Native.GetForegroundWindow()); }
    static Screen MyScreen(Screen front)
    {
        int n = App.Cfg.Screen; var all = Screen.AllScreens;
        return n == 1 ? front : n >= 2 && n - 2 < all.Length ? all[n - 2] : Screen.PrimaryScreen; // a monitor that was unplugged falls back to the main one
    }
    static bool FullScreenInFront(Rectangle b)
    {
        var h = Native.GetForegroundWindow(); Native.Rect r;
        if (!Native.GetWindowRect(h, out r) || r.L > b.Left || r.T > b.Top || r.R < b.Right || r.B < b.Bottom) return false;
        var c = new StringBuilder(64); Native.GetClassName(h, c, 64);
        return c.ToString() != "Progman" && c.ToString() != "WorkerW"; // the desktop itself is not a game
    }
    Color Colour(int level) { return !Cfg.Alerts || level == 0 ? Cfg.Text : level == 1 ? Warn : Hot; }

    void Tick(bool sample)
    {
        var front = FrontScreen(); var scr = MyScreen(front); bool full = FullScreenInFront(front.Bounds);
        bool show = !UserHidden && (editing || !Cfg.OnlyGames || full);
        if (Tap == null && Visible != show) { Visible = show; drawn = ""; }

        var cells = new List<Cell>(); var r = sensors.R;
        var rows = Cfg.Shown(); if (!rows.All(Missing)) rows.RemoveAll(Missing);
        if (App.Cfg.Mini) rows = rows.Take(MiniRows).ToList();
        foreach (var m in rows)
        {
            float v = m.Value(r, Cfg), t = m.Temp == null ? float.NaN : m.Temp(r);
            if (!float.IsNaN(v)) m.Seen = true;
            if (!float.IsNaN(t)) m.TempSeen = true;
            var c = new Cell { M = m, Text = float.IsNaN(v) ? "\u2014" : m.Text(v, Cfg), Color = float.IsNaN(v) ? Cfg.Label : Colour(m.Level(r)) };
            if (Cfg.Temps && m.Temp != null && (m.TempSeen || sensors.Waited(m.Id) < 15))
            {
                int off = m.Id == "SSD" || m.Id.StartsWith("DISK") ? 10 : 0; // drives overheat earlier than chips
                c.Temp = float.IsNaN(t) ? "\u2014" : (Cfg.Fahrenheit ? t * 9 / 5 + 32 : t).ToString("0", CultureInfo.InvariantCulture) + "\u00B0";
                c.TempColor = float.IsNaN(t) ? Cfg.Label : Colour(t >= Cfg.HotTemp - off ? 2 : t >= Cfg.WarnTemp - off ? 1 : 0);
            }
            if (m.Draw != 0 && !float.IsNaN(v)) { r.Lists.TryGetValue(m.Id, out c.Spark); c.Text = ""; }
            cells.Add(c);
            if (!Cfg.Graph) continue;
            Queue<float> q; if (!history.TryGetValue(m.Id, out q)) history[m.Id] = q = new Queue<float>();
            if (sample) { q.Enqueue(float.IsNaN(v) ? 0 : v); while (q.Count > 60) q.Dequeue(); }
        }
        if (!Cfg.Graph) history.Clear();
        if (sample && alarm.Step(App.Cfg.Sound && (r.CpuTemp >= Cfg.HotTemp || r.GpuTemp >= Cfg.HotTemp), DateTime.Now)) System.Media.SystemSounds.Hand.Play();
        if (sample && (App.Cfg.Csv == 1 || App.Cfg.Csv == 2 && Games.Now != null))
        {
            var logged = Cfg.Shown().Where(m => m.Draw == 0).ToList(); var names = new List<string>(); var values = new List<string>(); // missing rows stay in, so the columns do not change
            foreach (var m in logged)
            {
                float v = m.Value(r, Cfg), t = m.Temp == null ? float.NaN : m.Temp(r);
                names.Add(m.Title); values.Add(float.IsNaN(v) ? "" : m.Text(v, Cfg));
                if (m.Temp != null) { names.Add(m.Title + " (\u00B0C)"); values.Add(float.IsNaN(t) ? "" : t.ToString("0", CultureInfo.InvariantCulture)); }
            }
            csv.Write(names, values, DateTime.Now);
        }
        else if (sample) csv.Close();
        last = cells; if (show) Render(cells, scr, full, sample);
        Ticked();
    }

    static readonly float Dpi = Fit.K;
    float Wide(string s, Font f) { return (float)Math.Ceiling(ruler.MeasureString(s, f, PointF.Empty, Fmt).Width); }

    // Sizes at 100 %. Every column is as wide as its widest label, value and temperature.
    class Plan { public List<Cell> Cells; public int Cols; public float[] Lab, Val, Tmp; public float Line, RowH, W, H; }
    const float PadX = 11, PadY = 6, Gap = 18;
    List<Cell> last = new List<Cell>();
    Plan Measure(List<Cell> cells)
    {
        if (fontKey != Cfg.FontName + Cfg.Bold)
        {
            if (font != null) { font.Dispose(); bold.Dispose(); }
            font = new Font(Cfg.FontName, 13, Cfg.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            bold = Cfg.FontName == "Segoe UI" && !Cfg.Bold ? new Font("Segoe UI Semibold", 13, FontStyle.Regular, GraphicsUnit.Pixel) : new Font(Cfg.FontName, 13, FontStyle.Bold, GraphicsUnit.Pixel);
            fontKey = Cfg.FontName + Cfg.Bold;
        }
        int cols = App.Cfg.Mini ? cells.Count : Cfg.Layout == 0 ? 1 : Cfg.Layout == 1 ? cells.Count : Math.Min(Cfg.Columns, cells.Count), rows = (cells.Count + cols - 1) / cols;
        float[] lab = new float[cols], val = new float[cols], tmp = new float[cols];
        for (int i = 0; i < cells.Count; i++)
        {
            int c = i % cols; var m = cells[i].M;
            if (Cfg.Labels) lab[c] = Math.Max(lab[c], Wide(m.Short, font) + 9);
            val[c] = Math.Max(val[c], Math.Max(Wide(m.Widest, bold), Wide(cells[i].Text, bold)));
            if (cells[i].Temp != null) tmp[c] = Math.Max(tmp[c], Wide(Cfg.Fahrenheit ? "188\u00B0" : "88\u00B0", font) + 10);
        }
        float line = 15 + Cfg.Spacing, rowH = line + (Graph ? 15 : 0);
        return new Plan { Cells = cells, Cols = cols, Lab = lab, Val = val, Tmp = tmp, Line = line, RowH = rowH, W = PadX * 2 + lab.Sum() + val.Sum() + tmp.Sum() + Gap * (cols - 1), H = PadY * 2 + rowH * rows };
    }

    // For the preview: how many rows there are now, how much room the first ones need at 100 %, and drawing them on a picture.
    public int Count { get { return last.Count; } }
    public int Step { get { return Cfg.Layout == 2 && !App.Cfg.Mini ? Cfg.Columns : 1; } }
    public bool Line { get { return Cfg.Layout == 1 || App.Cfg.Mini; } }
    public SizeF Need(int rows) { var p = Measure(last.Take(rows).ToList()); return new SizeF(p.W, p.H); }
    public void DrawOn(Bitmap to, Rectangle room, int rows, float k)
    {
        var p = Measure(last.Take(rows).ToList()); int alpha = Cfg.Opacity * 255 / 100;
        var a = new Rectangle(0, 0, Math.Min(room.Width, (int)Math.Ceiling(p.W * k)), Math.Min(room.Height, (int)Math.Ceiling(p.H * k))); a.X = room.X + (room.Width - a.Width) / 2; a.Y = room.Y + (room.Height - a.Height) / 2;
        var where = new Dictionary<string, Rectangle>(); var tone = new Dictionary<string, Tone>(); var pic = Picture(p, k, a.Width, a.Height, alpha, false, where, tone);
        if (Cfg.Adapt != 0)
        {
            int[] ours = new int[0], seen = new int[0]; ReadPixels(pic, ref ours);
            using (var b = new Bitmap(a.Width, a.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                var all = new Rectangle(Point.Empty, a.Size); using (var g = Graphics.FromImage(b)) { g.DrawImage(to, all, a, GraphicsUnit.Pixel); g.DrawImage(pic, all); }
                ReadPixels(b, ref seen);
            }
            Judge(ours, seen, a.Width, a.Height, alpha, where, tone); pic.Dispose(); pic = Picture(p, k, a.Width, a.Height, alpha, false, where, tone);
        }
        using (pic) using (var g = Graphics.FromImage(to)) g.DrawImage(pic, a);
    }

    void Render(List<Cell> cells, Screen scr, bool full, bool sample)
    {
        var p = Measure(cells); float k = Cfg.Scale / 100f * Dpi; int w = (int)Math.Ceiling(p.W * k), h = (int)Math.Ceiling(p.H * k), x, y;

        if (Cfg.Custom)
        {
            int whole = App.Cfg.Mini ? Math.Max(w, App.Cfg.PanelW) : w; // Cfg.X stays the place of the whole panel
            var a = Screen.FromPoint(new Point(Cfg.X + whole / 2, Cfg.Y + h / 2)).Bounds; // keep it on a screen even if a monitor was removed
            x = Math.Max(a.Left, Math.Min(Cfg.X, a.Right - whole)) + (App.Cfg.MiniRight ? whole - w : 0); y = Math.Max(a.Top, Math.Min(Cfg.Y, a.Bottom - h));
        }
        else if (Cfg.Anchor > 0)
        {
            var a = full ? scr.Bounds : scr.WorkingArea; int cx = (Cfg.Anchor - 1) % 3, cy = (Cfg.Anchor - 1) / 3;
            x = a.Left + 8 + (a.Width - w - 16) * cx / 2; y = a.Top + 8 + (a.Height - h - 16) * cy / 2;
        }
        else
        {
            // top right: in the corner over full-screen games, below the browser toolbar otherwise
            x = scr.WorkingArea.Right - w - 8; y = scr.WorkingArea.Top + (full ? 8 : 124);
        }

        string state = x + "," + y; // redraw only when something visible changed
        foreach (var c in cells) state += "|" + c.Text + "|" + c.Temp + (c.Spark != null ? "" + ++beat : "");
        if (state != drawn || (Graph && sample))
            if (Draw(p, x, y, w, h, k)) { drawn = state; lastX = x; lastY = y; if (!App.Cfg.Mini) panelW = w; }
        Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
    }

    void Str(Graphics g, string s, Font f, Color c, float x, float y, bool outline)
    {
        int a = Cfg.TextOpacity * 255 / 100;
        if (outline)
            using (var b = new SolidBrush(Color.FromArgb(a * 2 / 3, c.GetBrightness() > 0.4f ? Color.Black : Color.White)))
                for (int i = 0; i < 9; i++) if (i != 4) g.DrawString(s, f, b, x + i % 3 - 1, y + i / 3 - 1, Fmt);
        using (var b = new SolidBrush(Color.FromArgb(a, c))) g.DrawString(s, f, b, x, y, Fmt);
    }

    static readonly HashSet<string> NoGraph = new HashSet<string> { "TIME", "UPT", "DATE", "GAME", "PLAY", "GLIM", "HZ", "RCLK", "LIFE", "TDAY", "TMON", "KWH" };
    void Inline(Graphics g, Cell c, RectangleF a, Color color)
    {
        var v = c.Spark; int n = v.Length; if (n < 2) return;
        if (c.M.Draw == 2)
            using (var on = new SolidBrush(color)) using (var off = new SolidBrush(Color.FromArgb(60, color)))
                for (int i = 0; i < n; i++)
                {
                    float w = a.Width / n, h = Math.Max(1, a.Height * Math.Min(v[i], 100) / 100), x = a.X + i * w, t = Math.Max(1, w - 1.5f);
                    g.FillRectangle(off, x, a.Y, t, a.Height); g.FillRectangle(on, x, a.Bottom - h, t, h);
                }
        else
        {
            float top = Math.Max(20, v.Max()); // 20 ms fills the row, so a smooth game stays a low calm line
            using (var pen = new Pen(color, 1.2f)) g.DrawLines(pen, v.Select((f, i) => new PointF(a.X + i * a.Width / (n - 1), a.Bottom - f / top * a.Height)).ToArray());
        }
    }

    Bitmap Picture(Plan p, float k, int w, int h, int alpha, bool frame, Dictionary<string, Rectangle> areas, Dictionary<string, Tone> tones)
    {
        var cells = p.Cells; int cols = p.Cols; float[] lab = p.Lab, val = p.Val, tmp = p.Tmp; float line = p.Line, rowH = p.RowH;
        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        using (var path = new GraphicsPath())
        using (var back = new SolidBrush(Color.FromArgb(alpha, Cfg.Back)))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float d = Math.Min(Cfg.Radius * 2 * k, Math.Min(w, h) - 2);
            if (d < 1) path.AddRectangle(new RectangleF(0, 0, w - 1, h - 1));
            else { path.AddArc(0, 0, d, d, 180, 90); path.AddArc(w - d - 1, 0, d, d, 270, 90); path.AddArc(w - d - 1, h - d - 1, d, d, 0, 90); path.AddArc(0, h - d - 1, d, d, 90, 90); path.CloseFigure(); }
            g.FillPath(back, path);
            if (frame) using (var pen = new Pen(Color.FromArgb(0x4D, 0xA3, 0xFF), 2)) g.DrawPath(pen, path);
            g.ScaleTransform(k, k);
            areas.Clear();
            for (int i = 0; i < cells.Count; i++)
            {
                int c = i % cols; var cell = cells[i];
                float left = PadX + Gap * c + lab.Take(c).Sum() + val.Take(c).Sum() + tmp.Take(c).Sum(), top = PadY + rowH * (i / cols), ty = top + (line - 17) / 2;
                float end = left + lab[c] + val[c];
                areas[cell.M.Id] = Rectangle.Round(new RectangleF((left - 3) * k, top * k, (end + tmp[c] - left + 6) * k, rowH * k));
                Color cl = Cfg.Label, cv = cell.Color, ct = cell.TempColor, cg = Cfg.Line; bool ol = Cfg.Outline; Tone tone;
                if (Cfg.Adapt != 0 && tones.TryGetValue(cell.M.Id, out tone))
                {
                    // warnings stay yellow and red, only as dark or light as the backdrop needs
                    Func<Color, Color> fit = o => o == Warn || o == Hot ? tone.Fit(o, 4.5f) : o == Cfg.Label && o != Cfg.Text ? tone.Label : tone.Value;
                    cl = cg = tone.Label; cv = fit(cv); ct = fit(ct); ol |= tone.Busy;
                }
                if (Cfg.Labels) Str(g, cell.M.Short, font, cl, left, ty, ol);
                Str(g, cell.Text, bold, cv, end - Wide(cell.Text, bold), ty, ol);
                if (cell.Spark != null) Inline(g, cell, new RectangleF(left + lab[c], ty + 3, val[c], 12), cg);
                if (cell.Temp != null) Str(g, cell.Temp, font, ct, end + tmp[c] - Wide(cell.Temp, font), ty, ol);
                Queue<float> q;
                if (!Graph || !history.TryGetValue(cell.M.Id, out q) || q.Count < 2 || cell.M.Draw != 0 || NoGraph.Contains(cell.M.Id)) continue;
                float gw = end + tmp[c] - left, gh = 11, gy = top + line + gh, max = cell.M.Full > 0 ? cell.M.Full : Math.Max(q.Max() * 1.1f, 0.001f);
                var pts = q.Select((v, n) => new PointF(left + gw - (q.Count - 1 - n) * gw / 59, gy - Math.Min(v / max, 1) * gh)).ToList();
                using (var pen = new Pen(cg, 1.3f)) g.DrawLines(pen, pts.ToArray());
                pts.Add(new PointF(left + gw, gy)); pts.Add(new PointF(pts[0].X, gy));
                using (var b = new SolidBrush(Color.FromArgb(50, cg))) g.FillPolygon(b, pts.ToArray());
            }
        }
        return bmp;
    }

    bool Draw(Plan p, int x, int y, int w, int h, float k)
    {
        int alpha = Cfg.Opacity * 255 / 100;
        if (editing) alpha = Math.Max(alpha, 40); // fully transparent pixels cannot be grabbed with the mouse
        using (var bmp = Picture(p, k, w, h, alpha, editing, areas, tones))
        {
            if (Tap != null) { Tap(bmp); return true; }
            if (Cfg.Adapt != 0) { ReadPixels(bmp, ref drawnPx); drawnW = w; drawnH = h; drawnAlpha = alpha; } else drawnW = 0;
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero), hb = bmp.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(dc, hb);
            try
            {
                var pos = new Native.Pt { X = x, Y = y }; var size = new Native.Pt { X = w, Y = h }; var zero = new Native.Pt();
                var blend = new Native.Blend { Alpha = 255, Format = 1 };
                bool ok = Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0, ref blend, 2);
                if (!ok) Log.Once("draw", "win32 " + Marshal.GetLastWin32Error());
                return ok;
            }
            finally { Native.SelectObject(dc, old); Native.DeleteObject(hb); Native.DeleteDC(dc); }
        }
    }
}

// The logon trigger of the "PC Monitor" scheduled task. The task itself stays enabled, the Start menu shortcut needs it.
static class AutoStart
{
    static void With(Action<dynamic, dynamic> use)
    {
        dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        svc.Connect();
        dynamic folder = svc.GetFolder("\\");
        use(folder, folder.GetTask("PC Monitor").Definition);
    }
    public static bool Get() { bool on = false; try { With((f, d) => on = d.Triggers[1].Enabled); } catch (Exception e) { Log.Once("autostart-get", e); } return on; }
    public static void Set(bool on) { try { With((f, d) => { d.Triggers[1].Enabled = on; f.RegisterTaskDefinition("PC Monitor", d, 4, null, null, 3); }); } catch (Exception e) { Log.Once("autostart-set", e); } }
}

class SettingsWindow : Form
{
    readonly Overlay panel;
    static Color Muted { get { return Ui.Muted; } }
    const int SideW = 178, PageW = 480, X = 20, W = 440, CX = 196, CW = 264; // on a page: left edge and width of everything, of the controls beside a name
    public Action Again = () => { };                    // opens a fresh window, after the language or the colours changed
    readonly Panel side; readonly Label title; public int Page;
    bool loading;
    Panel page; RowList list; readonly Preview preview; readonly Note said;
    readonly List<Action> refresh = new List<Action>(), sync = new List<Action>(); // reads all values again; only what depends on other values
    readonly List<KeyValuePair<Button, Panel>> pages = new List<KeyValuePair<Button, Panel>>();
    Settings Cfg { get { return panel.Cfg; } }

    public SettingsWindow(Overlay o)
    {
        panel = o;
        Ui.Frame(this); Text = L.T("Azizx PC Monitor sozlamalari"); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(SideW + PageW, 604); TopMost = true;
        side = new Panel { BackColor = Ui.Side }; side.SetBounds(0, 0, SideW, 604); Controls.Add(side);
        var logo = new PictureBox { Image = Ui.Icon(24).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom }; logo.SetBounds(14, 17, 24, 24); side.Controls.Add(logo);
        var name = new Note { Text = "Azizx PC Monitor", Font = Fit.F("Segoe UI Semibold", 9.5f), TextAlign = ContentAlignment.MiddleLeft }; name.SetBounds(46, 16, SideW - 50, 26); side.Controls.Add(name);
        title = new Note { Font = Fit.F("Segoe UI Semibold", 15), TextAlign = ContentAlignment.MiddleLeft }; title.SetBounds(SideW + X, 14, 220, 32); Controls.Add(title);
        said = new Note { Font = Fit.F("Segoe UI", 9), ForeColor = Muted, TextAlign = ContentAlignment.MiddleRight }; said.SetBounds(SideW + X + 224, 18, W - 224, 28); Controls.Add(said);
        preview = new Preview(panel) { Said = t => said.Text = t, AccessibleName = L.T("Panel") }; preview.SetBounds(X, 0, W, 110);

        AddPage("Ko'rsatkichlar"); Rows();
        AddPage("Ko'rinish"); Look();
        AddPage("Ranglar"); Colours();
        AddPage("Joyi"); Place();
        AddPage("O'yinlar"); GamesPage();
        AddPage("Tayyor va profil"); Other();
        AddPage("Qurilma"); Device();
        AddPage("Umumiy"); General();

        var cap = new Note { Text = L.T("Panel"), ForeColor = Muted, Font = Fit.F("Segoe UI", 9) }; cap.SetBounds(14, 468, 150, 18); side.Controls.Add(cap);
        var hide = MakeButton("Yashirish", panel.Toggle); hide.SetBounds(12, 488, SideW - 24, 34); side.Controls.Add(hide);
        var mini = MakeButton("Kichraytirish", panel.ToggleMini); mini.SetBounds(12, 528, SideW - 24, 34); side.Controls.Add(mini);
        Action state = () => { hide.Text = L.T(panel.UserHidden ? "Ko'rsatish" : "Yashirish"); mini.Text = L.T(App.Cfg.Mini ? "Kattalashtirish" : "Kichraytirish"); };
        panel.StateChanged = () => { state(); Sync(); }; state(); panel.Ticked = preview.Renew;
        var done = MakeButton("Tayyor", Close); done.BackColor = Ui.On; done.SetBounds(SideW + PageW - 150, 556, 130, 34); Controls.Add(done);
        Reload(); OpenPage(0);
        Shown += (s, e) => { panel.SetEditing(true); if (Overlay.Tap == null) Activate(); TopMost = false; };
        Resize += (s, e) => { if (IsHandleCreated && Visible) panel.SetEditing(WindowState != FormWindowState.Minimized); }; // minimised: clicks go through the panel again
        Action other = () => Reload(); panel.ProfileChanged = other;
        FormClosed += (s, e) => { panel.ProfileChanged = panel.StateChanged = panel.Ticked = () => { }; Cfg.Save(panel.Slot); panel.SetEditing(false); };
    }

    void Rows()
    {
        Hint("Belgilanganlari panelda ko'rinadi. Tartibini strelkalar bilan o'zgartir.", 0);
        list = new RowList { AccessibleName = L.T("Ko'rsatkichlar ro'yxati"), Faint = o => ((Entry)o).Note != "" };
        Put(new Box(list), X, 26, 384, 262);
        list.ItemCheck += (s, e) => { if (!loading) BeginInvoke(new Action(ReadList)); }; // the new state is only visible after the event
        var up = AddButton("\u25B2", 412, 26, 48, () => MoveRow(-1), "Yuqoriga"); var down = AddButton("\u25BC", 412, 64, 48, () => MoveRow(1), "Pastga");
        Action can = () => { int i = list.SelectedIndex; up.Enabled = i > 0; down.Enabled = i >= 0 && i < list.Items.Count - 1; }; list.SelectedIndexChanged += (s, e) => { if (!loading) can(); };
        refresh.Add(FillList); sync.Add(can);
        Check("Harorat", X, 300, 140, () => Cfg.Temps, v => Cfg.Temps = v);
        Check("\u00B0F da", 170, 300, 90, () => Cfg.Fahrenheit, v => Cfg.Fahrenheit = v);
        Check("Nomlari (GPU, CPU...)", 268, 300, 192, () => Cfg.Labels, v => Cfg.Labels = v);
        Combo("RAM va VRAM", 334, new[] { "Bo'sh qolgani (GB)", "Band bo'lgani (GB)", "Band bo'lgani (%)" }, () => Cfg.MemMode, v => Cfg.MemMode = v);
        Check("Xavfli bo'lsa rangi o'zgarsin (sariq, qizil)", X, 374, W, () => Cfg.Alerts, v => Cfg.Alerts = v);
        Slider("Sariq rang, harorat", 404, 40, 110, "\u00B0", () => Cfg.WarnTemp, v => Cfg.WarnTemp = v);
        Slider("Qizil rang, harorat", 436, 40, 110, "\u00B0", () => Cfg.HotTemp, v => Cfg.HotTemp = v);
        Hint("Kichik panelda ro'yxatning birinchi 3 ta qatori qoladi.", 474);
    }
    class Entry { public Metric M; public string Note = ""; public override string ToString() { return M.Title + Note; } }
    void FillList()
    {
        var shown = Cfg.Shown(); list.Items.Clear();
        foreach (var m in shown) list.Items.Add(new Entry { M = m, Note = panel.Missing(m) ? L.T(" (bu kompyuterda yo'q)") : "" }, true);
        foreach (var m in Metric.All.Except(shown)) list.Items.Add(new Entry { M = m }, false);
        list.TopIndex = 0;
    }
    void ReadList()
    {
        var ids = list.CheckedItems.Cast<Entry>().Select(e => e.M.Id).ToArray();
        if (ids.Length == 0) { Reload(); return; } // at least one row must stay
        Cfg.Items = string.Join(",", ids); Changed();
    }
    void MoveRow(int by)
    {
        int i = list.SelectedIndex, j = i + by; if (i < 0 || j < 0 || j >= list.Items.Count) return;
        var it = list.Items[i]; bool on = list.GetItemChecked(i);
        loading = true; list.Items.RemoveAt(i); list.Items.Insert(j, it); list.SetItemChecked(j, on); list.SelectedIndex = j; loading = false;
        ReadList();
    }

    void Look() // the first 110 are for the preview, here and under Colours
    {
        Head("Panel", 124);
        Combo("Joylashuvi", 148, new[] { "Ustma-ust (stack)", "Yonma-yon (bitta qator)", "Jadval (bir necha ustun)" }, () => Cfg.Layout, v => Cfg.Layout = v);
        var cols = Slider("Jadval ustunlari", 180, 2, 6, "", () => Cfg.Columns, v => Cfg.Columns = v); sync.Add(() => cols.Enabled = Cfg.Layout == 2);
        Slider("O'lchami", 212, 60, 300, "%", () => Cfg.Scale, v => Cfg.Scale = v);
        Slider("Burchak yumaloqligi", 244, 0, 24, "", () => Cfg.Radius, v => Cfg.Radius = v);
        Slider("Qatorlar orasi", 276, 0, 20, "", () => Cfg.Spacing, v => Cfg.Spacing = v);
        Check("Mini grafik", X, 310, W, () => Cfg.Graph, v => Cfg.Graph = v);
        Head("Yozuv", 354);
        var fonts = new[] { "Segoe UI", "Consolas", "Arial", "Verdana", "Tahoma", "Calibri", "Cascadia Mono", "Bahnschrift", "Georgia", "Impact" };
        Combo("Shrift", 378, fonts, () => Math.Max(0, Array.IndexOf(fonts, Cfg.FontName)), v => Cfg.FontName = fonts[v]);
        Check("Qalin yozuv", X, 414, 200, () => Cfg.Bold, v => Cfg.Bold = v);
        Check("Yozuv konturi", 240, 414, 220, () => Cfg.Outline, v => Cfg.Outline = v);
    }

    void Colours()
    {
        var from = Head("Ekranga moslashish", 124, true);
        var bar = new Box { AccessibleName = L.T("Ekranga moslashish") }; Put(bar, X, 148, W, 34);
        Group(bar, new[] { "O'chiq", "Oq yoki qora", "Rasm rangiga mos" }.Select((t, i) => At(new Option { Text = L.T(t) }, 4 + i * 144, 4, 144, 26)).ToArray(), () => Cfg.Adapt, v => Cfg.Adapt = v);
        sync.Add(() => from.Text = L.T(Cfg.Adapt == 0 ? "Pastdagi ranglar ishlatiladi" : "Yozuv ranglari ekrandan olinadi"));

        var which = Head("Mavzu", 194, true); int own = Theme.All.Length;
        var grid = new Panel { AccessibleName = L.T("Mavzu") }; Put(grid, X - 3, 216, W + 6, 104);
        var tiles = Theme.All.Concat(new Theme[] { null }).Select((t, i) => At(new ThemeTile { Theme = t, Text = L.T(t == null ? "O'z rangim" : t.Name) }, i % 4 * 112, i / 4 * 53, 110, 51)).ToArray();
        Func<int> now = () => Cfg.Adapt != 0 ? -1 : Theme.Of(Cfg) < 0 ? own : Theme.Of(Cfg);
        sync.Add(() => { var t = (ThemeTile)tiles[own]; t.Theme = Theme.Of(Cfg) < 0 ? Theme.From(Cfg) : Theme.Parse(App.Cfg.Own); t.Enabled = t.Theme != null; which.Text = now() < 0 ? "" : tiles[now()].Text; });
        Group(grid, tiles, now, v => { var t = ((ThemeTile)tiles[v]).Theme; KeepOwn(); t.To(Cfg); Reload(); });

        Head("Alohida ranglar", 330);
        ColorRow("Yozuv", "Yozuv rangi", X, 354, true, () => Cfg.Text, (s, c) => s.Text = c); ColorRow("Nomlar", "Nomlar rangi", 243, 354, true, () => Cfg.Label, (s, c) => s.Label = c);
        ColorRow("Fon", "Fon rangi", X, 392, false, () => Cfg.Back, (s, c) => s.Back = c); ColorRow("Grafik", "Grafik rangi", 243, 392, true, () => Cfg.Line, (s, c) => s.Line = c);
        Slider("Fon shaffofligi", 432, 0, 100, "%", () => 100 - Cfg.Opacity, v => Cfg.Opacity = 100 - v);
        Slider("Yozuv shaffofligi", 464, 0, 80, "%", () => 100 - Cfg.TextOpacity, v => Cfg.TextOpacity = 100 - v);
    }
    // The user's own colours stay on their tile while something else replaces them.
    void KeepOwn() { if (!Theme.Known(Cfg)) { App.Cfg.Own = Theme.From(Cfg).ToString(); App.Save(); } }
    // "text" = one of the colours that come from the screen when the panel follows it.
    void ColorRow(string name, string title, int x, int y, bool text, Func<Color> get, Action<Settings, Color> set)
    {
        ColorButton b = null; b = new ColorButton { Text = L.T(name), ForeColor = Ui.Fg };
        b.Click += (s, e) =>
        {
            // a game that starts meanwhile brings its own profile, so this keeps to the settings it began with
            var cfg = Cfg; int slot = panel.Slot, opacity = cfg.Opacity; var old = get();
            using (var p = new ColorPicker(L.T(title), old, c =>
            {
                set(cfg, c); if (!text && opacity == 0) cfg.Opacity = c.ToArgb() == old.ToArgb() ? 0 : 92; // a colour on a background nobody can see
                panel.Apply(); Sync();
            })) p.ShowDialog(this);
            cfg.Save(slot); Reload();
        };
        Put(b, x, y, 217, 34);
        sync.Add(() => { b.Enabled = !text || Cfg.Adapt == 0; b.Value = get(); b.Note = !b.Enabled ? L.T("ekrandan") : !text && Cfg.Opacity == 0 ? L.T("shaffof") : "#" + Hsv.Hex(b.Value); b.AccessibleName = L.T(title) + ", " + b.Note; b.Invalidate(); });
    }

    void Place()
    {
        Hint("Panelni sichqoncha bilan istalgan joyga sudra yoki pastdan joy tanla.", 0);
        var hints = new[] { "Tepa chap", "Tepa o'rta", "Tepa o'ng", "Chap o'rta", "Markaz", "O'ng o'rta", "Past chap", "Past o'rta", "Past o'ng" };
        var where = new[] { ContentAlignment.TopLeft, ContentAlignment.TopCenter, ContentAlignment.TopRight, ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight, ContentAlignment.BottomLeft, ContentAlignment.BottomCenter, ContentAlignment.BottomRight };
        var screen = new Box { AccessibleName = L.T("Joyi") }; Put(screen, X, 28, W, 210);
        Func<int> now = () => Cfg.Custom ? -1 : Cfg.Anchor; Action<int> go = v => { Cfg.Custom = false; Cfg.Anchor = v; };
        Group(screen, hints.Select((t, i) => At(new Option { Look = Option.Kind.Spot, Place = where[i], AccessibleName = L.T(t) }, 4 + i % 3 * 144, 4 + i / 3 * 67, 144, 67)).ToArray(), () => now() - 1, v => go(v + 1));
        var rest = new Panel { AccessibleName = L.T("Joyi") }; Put(rest, X, 248, W, 30);
        Group(rest, new[] { At(new Option { Look = Option.Kind.Radio, Text = L.T("Avtomatik (brauzer tugmalarini yopmaydi)") }, 0, 0, W, 30) }, () => now() == 0 ? 0 : -1, v => go(0));
        var hand = Hint("Panel sichqoncha bilan qo'yilgan.", 282); sync.Add(() => hand.Visible = Cfg.Custom);
        var screens = new[] { L.T("Asosiy monitor"), L.T("Oldingi oyna turgan monitor") }.Concat(Screen.AllScreens.Select((s, i) => "Monitor " + (i + 1) + " (" + s.Bounds.Width + "x" + s.Bounds.Height + ")")).ToArray();
        Combo("Panel monitori", 318, screens, () => App.Cfg.Screen < screens.Length ? App.Cfg.Screen : 0, v => { App.Cfg.Screen = v; App.Save(); Cfg.Custom = false; });
        Check("Faqat to'liq ekran o'yin yoki video paytida ko'rinsin", X, 360, W, () => Cfg.OnlyGames, v => Cfg.OnlyGames = v);
        Hint("Bu oyna ochiq turganda panel baribir ko'rinadi.", 390);
    }

    void Other()
    {
        Head("Tayyor ko'rinishlar (joyi o'zgarmaydi)", 0);
        AddButton("Tavsiya etilgan", X, 26, W, () => Preset(4));
        AddButton("Oddiy", X, 66, 104, () => Preset(0)); AddButton("Minimal", 132, 66, 104, () => Preset(1)); AddButton("Geymer", 244, 66, 104, () => Preset(2)); AddButton("To'liq", 356, 66, 104, () => Preset(3));
        Head("O'z profillaring", 122);
        for (int i = 1; i <= 3; i++)
        {
            int n = i, y = 108 + i * 40; Button load = null;
            AddButton("Profil " + n + " ga saqlash", X, y, 216, () => { Cfg.Save(n); load.Enabled = true; });
            load = AddButton("Profil " + n + " ni yoqish", 244, y, 216, () => { KeepOwn(); panel.Cfg = Settings.Load(n); Reload(); Changed(); });
            load.Enabled = Settings.Exists(n);
        }
        Head("Fayl", 284);
        AddButton("Ko'rinishni faylga saqlash", X, 310, 216, Export); AddButton("Fayldan yuklash", 244, 310, 216, Import);
    }
    void General()
    {
        Combo("Til", 0, new[] { "Windows tiliga qarab" }.Concat(L.Names.Skip(1)).ToArray(), () => App.Cfg.Language < L.Codes.Length ? App.Cfg.Language : 0, v => { App.Cfg.Language = v; App.Save(); L.Use(v); BeginInvoke(Again); });
        Combo("Oyna rangi", 34, new[] { "Windows'ga qarab", "Qora", "Oq" }, () => App.Cfg.Theme, v => { App.Cfg.Theme = v; App.Save(); BeginInvoke(Again); });
        var auto = new Switch { Text = L.T("Kompyuter yonganda o'zi ishga tushsin") }; Put(auto, X, 78, W, 26);
        bool ready = false; var mine = page;
        mine.VisibleChanged += (s, e) => { if (mine.Visible && !ready) { auto.Checked = AutoStart.Get(); ready = true; } }; // asked only when this page is opened
        auto.CheckedChanged += (s, e) => { if (ready) AutoStart.Set(auto.Checked); };
        Check("Yangi versiya chiqsa xabar bersin", X, 110, W, () => App.Cfg.Updates, v => { App.Cfg.Updates = v; App.Save(); });
        Check("Xato hisobotini yuborish", X, 142, W, () => App.Cfg.Bugs == 1, Bugs.Allow);
        Check("Tezkor tugmalar", X, 182, W, () => Cfg.Hotkeys, v => Cfg.Hotkeys = v);
        var keys = new[] { Key("Yashirish tugmasi", 214, () => App.Cfg.KeyToggle, v => App.Cfg.KeyToggle = v), Key("Kichraytirish tugmasi", 248, () => App.Cfg.KeyMini, v => App.Cfg.KeyMini = v), Key("Sozlamalar tugmasi", 282, () => App.Cfg.KeySettings, v => App.Cfg.KeySettings = v) };
        var how = Hint("", 316); how.Height = 36;
        sync.Add(() => { foreach (var k in keys) k.Enabled = Cfg.Hotkeys; how.Text = L.T(panel.HotkeysFailed ? "Tugmalardan biri boshqa dasturda band, boshqasini tanla." : "Maydonni bosib, yangi tugmalarni bos. Backspace o'chiradi."); how.ForeColor = panel.HotkeysFailed ? Ui.Bad : Muted; });
        var news = AddButton("", X, 360, W, Updates.Open);
        refresh.Add(() => news.Text = Updates.Newer == "" ? L.F("Versiya {0}, yuklab olish sahifasi", Updates.Mine.ToString(3)) : L.F("Yangi versiya {0} chiqdi, yuklab olish", Updates.Newer));
        AddButton("Shartlar va maxfiylik", X, 440, W, () => Updates.Open(Bugs.Terms));
        AddButton("Tavsiya etilgan holatga qaytarish", X, 400, W, () => { KeepOwn(); panel.Cfg = Settings.Recommended(); Reload(); Changed(); });
    }
    void GamesPage()
    {
        Check("O'yin ochilib-yopilganini o'zi sezsin", X, 0, W, () => App.Cfg.Watch, v => { App.Cfg.Watch = v; App.Save(); });
        Check("O'yin yopilganda hisobot chiqarsin", X, 32, W, () => App.Cfg.Report, v => { App.Cfg.Report = v; App.Save(); });
        AddButton("O'yinlar tarixi", X, 70, 216, () => new HistoryWindow().Show());
        Head("Alohida o'yin sozlamasi", 126);
        var pick = new Drop { AccessibleName = L.T("O'yin") }; Put(pick, X, 150, W, 28);
        ComboBox kind = null, profile = null; bool filling = false;
        Action show = () => { filling = true; bool on = pick.SelectedItem != null; kind.Enabled = profile.Enabled = on; var r = App.Rule((string)pick.SelectedItem ?? ""); kind.SelectedIndex = r.Kind; profile.SelectedIndex = r.Profile; filling = false; };
        Action<string> fill = want =>
        {
            pick.Items.Clear();
            foreach (var exe in panel.Games.Sessions.Select(s => s.Exe).Concat(GameReport.History().Select(r => r.Exe)).Concat(App.Rules().Select(r => r.Exe)).Select(s => s.ToLowerInvariant()).Distinct()) pick.Items.Add(exe);
            pick.SelectedItem = want; if (pick.SelectedIndex < 0 && pick.Items.Count > 0) pick.SelectedIndex = 0; show();
        };
        Action save = () => { if (filling || pick.SelectedItem == null) return; App.SetRule(new GameRule { Exe = (string)pick.SelectedItem, Kind = kind.SelectedIndex, Profile = profile.SelectedIndex }); panel.Games.Rejudge(); };
        kind = Choice("Bu dastur", 184, new[] { "O'zi aniqlasin", "O'yin", "O'yin emas" }, save);
        profile = Choice("Ko'rinishi", 218, new[] { "O'zgarmasin", "Profil 1", "Profil 2", "Profil 3" }, save);
        pick.SelectedIndexChanged += (s, e) => { if (!filling) show(); };
        AddButton("Ro'yxatga o'yin qo'shish (.exe)", X, 260, W, () =>
        {
            using (var d = new OpenFileDialog { Filter = L.T("Dastur") + " (*.exe)|*.exe", DereferenceLinks = true })
                if (d.ShowDialog(this) == DialogResult.OK) { string exe = Path.GetFileName(d.FileName).ToLowerInvariant(); var r = App.Rule(exe); r.Kind = 1; App.SetRule(r); panel.Games.Rejudge(); fill(exe); }
        });
        Hint("O'yin yopilsa eski ko'rinish qaytadi.", 302);
        fill(null);
    }
    ComboBox Choice(string name, int y, string[] items, Action changed)
    {
        var c = new Drop { AccessibleName = L.T(name) };
        c.Items.AddRange(items.Select(L.T).ToArray()); Caption(name, y); Put(c, CX, y, CW, 28);
        c.SelectedIndexChanged += (s, e) => changed();
        return c;
    }
    void Device()
    {
        var cards = panel.Sensors.GpuNames;
        Combo("Videokarta", 0, new[] { L.T("O'zi tanlasin") }.Concat(cards).ToArray(), () => Array.IndexOf(cards, App.Cfg.Gpu) + 1, v => { App.Cfg.Gpu = v == 0 ? "" : cards[v - 1]; App.Save(); panel.Sensors.GpuWish = App.Cfg.Gpu; });
        Slider("Yangilanish (soniya)", 34, 1, 10, "", () => Cfg.Interval, v => Cfg.Interval = v);
        Field("Ping manzili", 68, () => App.Cfg.PingHost, v => { if (v.Length > 0 && v.IndexOfAny(new[] { ' ', '/', ':' }) < 0) App.Cfg.PingHost = v; });
        Field("1 kVt\u00B7soat narxi (so'm)", 102, () => Store.Text(App.Cfg.KwhPrice), v => { float f; if (float.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 0) App.Cfg.KwhPrice = f; });
        Hint("Narx 0 bo'lsa, tok kVt\u00B7soatda ko'rinadi.", 134);
        Check("Qizil haroratdan oshsa ovoz bersin", X, 172, W, () => App.Cfg.Sound, v => { App.Cfg.Sound = v; App.Save(); });
        Combo("CSV faylga yozish", 212, new[] { "Yozilmasin", "Doim", "Faqat o'yinda" }, () => App.Cfg.Csv, v => { App.Cfg.Csv = v; App.Save(); });
        Hint("Fayllar: Hujjatlar\\PC Monitor", 244);
    }
    KeyBox Key(string name, int y, Func<int> get, Action<int> set)
    {
        var b = new KeyBox { AccessibleName = L.T(name) }; Caption(name, y); Put(new Box(b), CX, y, CW, 28);
        b.Picked = k => { set(k); App.Save(); Reload(); Changed(); }; refresh.Add(() => b.Text = HotKey.Name(get())); return b;
    }
    static string LookFile { get { return L.T("PC Monitor ko'rinishi") + " (*.pcmonitor)|*.pcmonitor"; } }
    void Export()
    {
        using (var d = new SaveFileDialog { Filter = LookFile, FileName = L.T("ko'rinish") + ".pcmonitor" })
            if (d.ShowDialog(this) == DialogResult.OK) try { Store.Save(Cfg, d.FileName); } catch (Exception e) { MessageBox.Show(this, e.Message, Text); }
    }
    void Import()
    {
        using (var d = new OpenFileDialog { Filter = LookFile })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            if (new FileInfo(d.FileName).Length > 65536 || !File.ReadAllLines(d.FileName).Any(l => l.StartsWith("Items="))) { MessageBox.Show(this, L.T("Bu fayl PC Monitor ko'rinishi emas."), Text); return; }
            var s = Settings.Load(d.FileName); s.X = Cfg.X; s.Y = Cfg.Y; s.Custom = Cfg.Custom; // the place on another person's screen means nothing here
            KeepOwn(); panel.Cfg = s; Reload(); Changed();
        }
    }
    void Field(string name, int y, Func<string> get, Action<string> set)
    {
        var b = new TextBox { AccessibleName = L.T(name) }; Caption(name, y); Put(new Box(b), CX, y, CW, 28);
        Action done = () => { set(b.Text.Trim()); App.Save(); b.Text = get(); };
        b.Leave += (s, e) => done(); b.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; done(); } };
        FormClosing += (s, e) => done(); refresh.Add(() => b.Text = get());
    }
    void Preset(int n) { KeepOwn(); panel.Cfg = Settings.Preset(n, Cfg); Reload(); Changed(); }

    // ---- building blocks
    void AddPage(string name)
    {
        page = new Panel { Visible = false }; page.SetBounds(SideW, 54, PageW, 498); Controls.Add(page);
        int n = pages.Count; var b = (RoundButton)MakeButton(name, () => OpenPage(n)); b.Nav = true; b.BackColor = Ui.Side; b.SetBounds(8, 58 + n * 38, SideW - 16, 34); side.Controls.Add(b);
        pages.Add(new KeyValuePair<Button, Panel>(b, page));
    }
    public void OpenPage(int n)
    {
        Page = n; title.Text = pages[n].Key.Text; bool seen = said.Visible = n == 1 || n == 2; if (seen) pages[n].Value.Controls.Add(preview);
        for (int i = 0; i < pages.Count; i++) { pages[i].Value.Visible = i == n; ((RoundButton)pages[i].Key).Picked = i == n; pages[i].Key.Invalidate(); }
    }
    void Reload() { loading = true; foreach (var a in refresh) a(); loading = false; Sync(); }
    void Sync() { foreach (var a in sync) a(); }
    void Changed() { if (loading) return; Cfg.Save(panel.Slot); panel.Apply(); Sync(); }
    void Put(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); page.Controls.Add(c); }
    static Option At(Option o, int x, int y, int w, int h) { o.SetBounds(x, y, w, h); return o; }
    void Group(Control box, Option[] all, Func<int> get, Action<int> set) { box.Controls.AddRange(all); sync.Add(Option.Group(all, get, v => { set(v); Changed(); })); }
    Note Hint(string s, int y) { var l = new Note { Text = L.T(s), ForeColor = Muted, Font = Fit.F("Segoe UI", 9) }; Put(l, X, y, W, 20); return l; }
    void Caption(string s, int y) { Put(new Note { Text = L.T(s), TextAlign = ContentAlignment.MiddleLeft }, X, y, CX - X - 8, 28); }
    // The title of a section; with "state" it returns a text at the right edge that says how things are now.
    Note Head(string s, int y, bool state = false)
    {
        Put(new Note { Text = L.T(s), Font = Fit.F("Segoe UI Semibold", 10), TextAlign = ContentAlignment.MiddleLeft }, X, y, state ? 176 : W, 20); if (!state) return null;
        var n = new Note { ForeColor = Muted, Font = Fit.F("Segoe UI", 9), TextAlign = ContentAlignment.MiddleRight }; Put(n, X + 180, y, W - 180, 20); return n;
    }

    Slide Slider(string name, int y, int min, int max, string unit, Func<int> get, Action<int> set)
    {
        var val = new Note { TextAlign = ContentAlignment.MiddleRight, ForeColor = Muted };
        var t = new Slide { Minimum = min, Maximum = max, TickStyle = TickStyle.None, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), AutoSize = false, AccessibleName = L.T(name) };
        Caption(name, y); Put(t, CX - 7, y, 222, 28); Put(val, 412, y, 48, 28);
        t.ValueChanged += (s, e) => { val.Text = t.Value + unit; if (!loading) { set(t.Value); panel.Apply(); Sync(); } };
        t.MouseUp += (s, e) => Changed(); t.KeyUp += (s, e) => Changed(); // save once per change, not per pixel
        refresh.Add(() => { t.Value = Math.Max(min, Math.Min(max, get())); val.Text = t.Value + unit; }); return t;
    }
    void Combo(string name, int y, string[] items, Func<int> get, Action<int> set)
    {
        var c = new Drop { AccessibleName = L.T(name) };
        c.Items.AddRange(items.Select(L.T).ToArray());
        Caption(name, y); Put(c, CX, y, CW, 28);
        c.SelectedIndexChanged += (s, e) => { if (!loading) { set(c.SelectedIndex); Changed(); } };
        refresh.Add(() => c.SelectedIndex = get());
    }
    void Check(string name, int x, int y, int w, Func<bool> get, Action<bool> set)
    {
        var c = new Switch { Text = L.T(name) };
        Put(c, x, y, w, 26);
        c.CheckedChanged += (s, e) => { if (!loading) { set(c.Checked); Changed(); } };
        refresh.Add(() => c.Checked = get());
    }
    static Button MakeButton(string name, Action a) { return Ui.Button(name, a); }
    Button AddButton(string name, int x, int y, int w, Action a, string hint = null)
    {
        var b = MakeButton(name, a); if (hint != null) b.AccessibleName = L.T(hint);
        Put(b, x, y, w, 34); return b;
    }
}

static class Program
{
    const string EventName = "Local\\PCMonitorSettings";
    static SettingsWindow open;
    static void Show(Overlay win, int page, Point? at)
    {
        var w = open = new SettingsWindow(win); w.FormClosed += (s, e) => { if (open == w) open = null; };
        w.Again = () => { var p = w.Location; int n = w.Page; w.Close(); Show(win, n, p); };
        w.OpenPage(page); if (at != null) { w.StartPosition = FormStartPosition.Manual; w.Location = at.Value; }
        w.Show();
    }

    [STAThread]
    static void Main()
    {
        Native.SetProcessDPIAware();
        // Already running: ask that copy to open its settings window.
        EventWaitHandle ev;
        if (EventWaitHandle.TryOpenExisting(EventName, EventWaitHandleRights.Modify, out ev)) { ev.Set(); return; }
        var me = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator))
        {
            // Started from the shortcut while not running: go through the scheduled task, which has the rights the sensors need.
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/run /tn \"PC Monitor\"") { UseShellExecute = false, CreateNoWindow = true });
            return;
        }
        var sec = new EventWaitHandleSecurity();
        sec.AddAccessRule(new EventWaitHandleAccessRule(me.User, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        bool first;
        using (ev = new EventWaitHandle(false, EventResetMode.AutoReset, EventName, out first, sec))
        {
            if (!first) return;
            Application.EnableVisualStyles(); App.Load(); Bugs.Watch();
            bool fresh = !Settings.Exists(0);
            var win = new Overlay(); if (fresh) win.Cfg = Settings.Recommended(); // shown behind the question
            Action settings = () =>
            {
                if (open != null) { if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal; open.Activate(); return; }
                Show(win, 0, null);
            };
            win.OpenSettings = settings;
            var menu = new ContextMenu();
            Action fill = () =>
            {
                menu.MenuItems.Clear();
                menu.MenuItems.Add(L.T("Sozlamalar"), (s, e) => settings());
                menu.MenuItems.Add(L.T(win.UserHidden ? "Panelni ko'rsatish" : "Panelni yashirish"), (s, e) => win.Toggle());
                menu.MenuItems.Add(L.T(App.Cfg.Mini ? "Panelni kattalashtirish" : "Panelni kichraytirish"), (s, e) => win.ToggleMini());
                menu.MenuItems.Add(L.T("O'yinlar tarixi"), (s, e) => new HistoryWindow().Show());
                menu.MenuItems.Add("-"); menu.MenuItems.Add(L.T("Dasturdan chiqish"), (s, e) => Application.Exit());
            };
            fill(); menu.Popup += (s, e) => fill(); // the texts follow the state and the language
            var tray = new NotifyIcon { Icon = Ui.Icon(16), Text = "Azizx PC Monitor", ContextMenu = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) settings(); };
            tray.BalloonTipClicked += (s, e) => Updates.Open();
            win.Show();
            Updates.Watch(() => win.BeginInvoke(new Action(() => tray.ShowBalloonTip(10000, "Azizx PC Monitor", L.F("Yangi versiya {0} chiqdi. Yuklab olish uchun bosing.", Updates.Newer), ToolTipIcon.Info))));
            Action ask = () => { if (App.Cfg.Bugs == 0) new ReportQuestion().Show(); };
            if (fresh) { var hello = new WelcomeWindow(win, AutoStart.Get()); hello.FormClosed += (s, e) => ask(); hello.Show(); } else ask();
            new Thread(() => { while (true) { ev.WaitOne(); win.BeginInvoke(settings); } }, 262144) { IsBackground = true }.Start();
            Application.Run();
            win.StopSensors(); tray.Dispose();
        }
    }
}