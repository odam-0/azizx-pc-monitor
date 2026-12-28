using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using LibreHardwareMonitor.Hardware;

static class Win
{
    [DllImport("ntdll.dll")] public static extern int NtQuerySystemInformation(int what, IntPtr buf, int size, out int need);
    [StructLayout(LayoutKind.Sequential)]
    public struct Battery { public byte OnLine, Present, Charging, Discharging, S1, S2, S3, Tag; public uint Max, Remaining; public int Rate; public uint Seconds, Alert1, Alert2; }
    [DllImport("powrprof.dll")] public static extern int CallNtPowerInformation(int level, IntPtr input, int inSize, out Battery b, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettings(string device, int mode, byte[] m);

    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint version, IntPtr r, out uint got, out IntPtr h);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr h, ref Guid id, int what, IntPtr r, out int size, out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);

    public static float Wifi()
    {
        uint v; IntPtr h, list, d; int n; float best = float.NaN;
        if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return best;
        try
        {
            if (WlanEnumInterfaces(h, IntPtr.Zero, out list) != 0) return best;
            for (int i = 0, count = Marshal.ReadInt32(list); i < count; i++)
            {
                var id = (Guid)Marshal.PtrToStructure(new IntPtr(list.ToInt64() + 8 + i * 532), typeof(Guid)); // GUID, 256 characters, state
                if (WlanQueryInterface(h, ref id, 7, IntPtr.Zero, out n, out d, IntPtr.Zero) != 0) continue;
                if (n >= 580 && Marshal.ReadInt32(d) == 1) best = Marshal.ReadInt32(d, 576); // connected: signal quality in percent
                WlanFreeMemory(d);
            }
            WlanFreeMemory(list);
        }
        finally { WlanCloseHandle(h, IntPtr.Zero); }
        return best;
    }
    public static float Hz(string screen)
    {
        var m = new byte[220]; m[68] = 220; // DEVMODEW: size at 68, refresh rate at 184
        int hz = EnumDisplaySettings(screen, -1, m) ? BitConverter.ToInt32(m, 184) : 0; return hz > 1 ? hz : float.NaN;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices { int Skip(); [PreserveSig] int GetDefault(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        int A(); int B(); int C(); int D(); int E(); int F();
        [PreserveSig] int GetLevel(out float v);
        int G(); int H(); int I(); int J(); int K();
        [PreserveSig] int GetMute(out bool m);
    }
    public static float Volume()
    {
        IDevice d; object o; float v; bool mute; var id = typeof(IVolume).GUID; var all = new Devices();
        try
        {
            if (((IDevices)all).GetDefault(0, 1, out d) != 0 || d.Activate(ref id, 23, IntPtr.Zero, out o) != 0) return float.NaN;
            var e = (IVolume)o; bool ok = e.GetLevel(out v) == 0 & e.GetMute(out mute) == 0;
            Marshal.ReleaseComObject(o); Marshal.ReleaseComObject(d);
            return !ok ? float.NaN : mute ? 0 : v * 100;
        }
        finally { Marshal.ReleaseComObject(all); }
    }
}

// Running totals that must survive a restart (usage.ini). They only grow while PC Monitor runs.
class Usage
{
    public string Day = "", Month = "";
    public double DayBytes, MonthBytes, DayKwh;
    DateTime saved = DateTime.Now;
    public void Add(double bytes, double kwh, DateTime now)
    {
        string d = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), m = d.Substring(0, 7);
        if (Day != d) { Day = d; DayBytes = DayKwh = 0; }
        if (Month != m) { Month = m; MonthBytes = 0; }
        DayBytes += bytes; MonthBytes += bytes; DayKwh += kwh;
        if (Math.Abs((now - saved).TotalMinutes) >= 2) Save(now);
    }
    public void Save(DateTime now) { saved = now; try { Store.Save(this, Store.At("usage.ini")); } catch (Exception e) { Log.Once("usage", e); } }
    public static Usage Load() { var u = new Usage(); try { Store.Load(u, Store.At("usage.ini")); } catch (Exception e) { Log.Once("usage", e); } return u; }
}

partial class Sensors
{
    readonly Usage usage = Usage.Load();
    static readonly Dictionary<string, DateTime> since = new Dictionary<string, DateTime>();
    // Seconds since this row was switched on
    public double Waited(string id) { DateTime t; lock (since) return since.TryGetValue(id, out t) ? (DateTime.Now - t).TotalSeconds : 0; }
    void NoteWant() { lock (since) { foreach (var i in Want) if (!since.ContainsKey(i)) since[i] = DateTime.Now; foreach (var i in since.Keys.Where(k => !Want.Contains(k)).ToList()) since.Remove(i); } }
    bool Any(params string[] ids) { return ids.Any(Want.Contains); }

    void StartExtras() { Run(BoardLoop); Run(DiskIoLoop); Run(HealthLoop); Run(PingLoop); Run(TopLoop); Run(MiscLoop); Run(PowerLoop); }

    // A loop body that runs only while one of its rows is on screen, and clears them when it fails.
    void While(string what, int ms, string[] ids, Action body)
    {
        while (!stopping)
        {
            if (!Any(ids)) { foreach (var i in ids) R[i] = float.NaN; Thread.Sleep(500); continue; }
            try { body(); } catch (Exception e) { foreach (var i in ids) R[i] = float.NaN; Log.Once(what, e); }
            Thread.Sleep(ms);
        }
    }

    void CpuExtras(List<Reading> s)
    {
        R["HOTC"] = Pick.Max(s, SensorType.Temperature, n => n.Contains("#") && !n.Contains("Distance") || n.StartsWith("CCD") && !n.StartsWith("CCDs"));
        if (!Any("CORES", "CMAX")) return;
        var cores = Pick.Cores(s); R.Lists["CORES"] = cores; R["CORES"] = R["CMAX"] = cores.Length > 0 ? cores.Max() : float.NaN;
    }
    void GpuExtras(List<Reading> s)
    {
        R["HOT"] = Pick.First(s, SensorType.Temperature, false, "GPU Hot Spot"); R["VTMP"] = Pick.First(s, SensorType.Temperature, false, "GPU Memory Junction", "GPU Memory");
        R["VCLK"] = Pick.First(s, SensorType.Clock, false, "GPU Memory");
    }

    void BoardLoop()
    {
        Computer pc = null;
        While("board", 2000, new[] { "CFAN", "SFAN" }, () =>
        {
            if (pc == null) pc = Open("board", c => c.IsMotherboardEnabled = true); if (pc == null) return;
            var all = new List<Reading>(); foreach (var hw in pc.Hardware) { all.AddRange(Snap(hw)); foreach (var sub in hw.SubHardware) all.AddRange(Snap(sub)); }
            float cpu, box; Pick.Fans(all, out cpu, out box); R["CFAN"] = cpu; R["SFAN"] = box;
        });
    }

    // Bytes moved by every physical disk together, and how busy the busiest one is.
    void DiskIoLoop()
    {
        var last = new Dictionary<int, long[]>();
        While("diskio", 1000, new[] { "DREAD", "DWRITE", "DBUSY" }, () =>
        {
            double read = 0, write = 0, busy = 0; bool any = false;
            for (int i = 0; i < 16; i++)
                using (var h = Native.CreateFile(@"\\.\PhysicalDrive" + i, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    var o = new byte[88]; int n; long[] p;
                    if (h.IsInvalid || !Native.DeviceIoControl(h, 0x70020, null, 0, o, o.Length, out n, IntPtr.Zero)) continue; // IOCTL_DISK_PERFORMANCE
                    var q = new[] { BitConverter.ToInt64(o, 0), BitConverter.ToInt64(o, 8), BitConverter.ToInt64(o, 32), BitConverter.ToInt64(o, 56) }; // read, written, idle, time
                    if (last.TryGetValue(i, out p) && q[3] > p[3])
                    {
                        double sec = (q[3] - p[3]) / 1e7; any = true;
                        read += Math.Max(0, q[0] - p[0]) / sec; write += Math.Max(0, q[1] - p[1]) / sec; busy = Math.Max(busy, 1 - (q[2] - p[2]) / 1e7 / sec);
                    }
                    last[i] = q;
                }
            R["DREAD"] = any ? (float)(read / 1048576) : float.NaN; R["DWRITE"] = any ? (float)(write / 1048576) : float.NaN; R["DBUSY"] = any ? (float)Math.Max(0, Math.Min(100, busy * 100)) : float.NaN;
        });
    }

    // Life left of an NVMe disk in percent, from its own health page (log page 2, byte 5 = percent used)
    static float NvmeLife(int disk)
    {
        using (var h = Native.CreateFile(@"\\.\PhysicalDrive" + disk, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            var b = new byte[560]; int n = 0; foreach (int v in new[] { 50, 0, 3, 2, 2, 0, 40, 512 }) { BitConverter.GetBytes(v).CopyTo(b, n); n += 4; }
            if (h.IsInvalid || !Native.DeviceIoControl(h, 0x2D1400, b, b.Length, b, b.Length, out n, IntPtr.Zero) || n < 60) return float.NaN;
            return b[48 + 3] == 0 ? float.NaN : Math.Max(0, 100 - b[48 + 5]); // byte 3, spare space left, is never 0 on a page that was really filled in
        }
    }
    void HealthLoop()
    {
        Computer pc = null; var t = DateTime.MinValue;
        While("health", 1000, new[] { "LIFE" }, () =>
        {
            if ((DateTime.Now - t).TotalMinutes < 10 && !float.IsNaN(R["LIFE"])) return;
            if ((DateTime.Now - t).TotalSeconds < 30) return;
            t = DateTime.Now; if (pc == null) pc = Open("storage", c => c.IsStorageEnabled = true) ?? new Computer();
            float worst = float.NaN;
            for (int i = 0; i < 16; i++) { float v = NvmeLife(i); if (!float.IsNaN(v) && !(worst <= v)) worst = v; }
            // the library answers 101 for a disk that does not tell
            foreach (var hw in pc.Hardware) foreach (var s in Snap(hw)) if (s.Type == SensorType.Level && s.Name.Contains("Life") && s.Value <= 100 && !(worst <= s.Value)) worst = s.Value;
            R["LIFE"] = worst;
        });
    }

    void PingLoop()
    {
        var last = new Queue<bool>();
        While("ping", 1000, new[] { "PING", "LOSS" }, () =>
        {
            long ms = -1;
            using (var p = new Ping()) try { var a = p.Send(App.Cfg.PingHost, 1000); if (a.Status == IPStatus.Success) ms = a.RoundtripTime; } catch (PingException) { }
            last.Enqueue(ms >= 0); while (last.Count > 60) last.Dequeue();
            R["PING"] = ms >= 0 ? Math.Max(1, ms) : float.NaN; R["LOSS"] = 100f * last.Count(ok => !ok) / last.Count;
        });
    }

    // Programs using the most processor time and memory; processes with the same name count as one.
    void TopLoop()
    {
        var before = new Dictionary<int, long>(); long t0 = 0; int size = 1 << 20;
        While("top", 2000, new[] { "TOPC", "TOPR" }, () =>
        {
            IntPtr buf = Marshal.AllocHGlobal(size); int need;
            try
            {
                int rc = Win.NtQuerySystemInformation(5, buf, size, out need);
                if (rc == unchecked((int)0xC0000004)) { size = need + (1 << 18); return; }
                if (rc != 0) throw new InvalidOperationException("status " + rc);
                long t1 = Stopwatch.GetTimestamp(); double sec = (t1 - t0) / (double)Stopwatch.Frequency; bool first = t0 == 0; t0 = t1;
                var now = new Dictionary<int, long>(); var cpu = new Dictionary<string, double>(); var ram = new Dictionary<string, double>();
                for (long at = buf.ToInt64(); ;)
                {
                    var p = new IntPtr(at); int pid = (int)Marshal.ReadInt64(p, 80), len = (ushort)Marshal.ReadInt16(p, 56); IntPtr str = Marshal.ReadIntPtr(p, 64);
                    if (pid != 0 && str != IntPtr.Zero && len > 0)
                    {
                        string name = Marshal.PtrToStringUni(str, len / 2); if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                        long used = Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), old; double v; now[pid] = used;
                        if (before.TryGetValue(pid, out old) && used >= old) { cpu.TryGetValue(name, out v); cpu[name] = v + (used - old) / 1e7; }
                        ram.TryGetValue(name, out v); ram[name] = v + Marshal.ReadInt64(p, 8); // private working set, the number Task Manager shows
                    }
                    int next = Marshal.ReadInt32(p); if (next == 0) break; at += next;
                }
                before = now; var topR = ram.OrderByDescending(k => k.Value).First();
                R["TOPR"] = (float)(topR.Value / 1073741824); R.Words["TOPR"] = topR.Key;
                if (first || cpu.Count == 0) return;
                var topC = cpu.OrderByDescending(k => k.Value).First();
                R["TOPC"] = (float)(100 * topC.Value / sec / Environment.ProcessorCount); R.Words["TOPC"] = topC.Key;
            }
            finally { Marshal.FreeHGlobal(buf); }
        });
    }

    void MiscLoop()
    {
        bool ramAsked = false;
        While("misc", 1000, new[] { "BAT", "BATW", "BATT", "WIFI", "VOL", "HZ", "RCLK" }, () =>
        {
            if (Any("BAT", "BATW", "BATT"))
            {
                Win.Battery b; bool ok = Win.CallNtPowerInformation(5, IntPtr.Zero, 0, out b, Marshal.SizeOf(typeof(Win.Battery))) == 0 && b.Present != 0 && b.Max > 0;
                R["BAT"] = ok ? Math.Min(100, 100f * b.Remaining / b.Max) : float.NaN; R["BATW"] = ok && b.Rate != int.MinValue ? b.Rate / 1000f : float.NaN;
                R["BATT"] = ok && b.Discharging != 0 && b.Seconds < 360000 ? b.Seconds / 60f : float.NaN;
            }
            if (Want.Contains("WIFI")) try { R["WIFI"] = Win.Wifi(); } catch (DllNotFoundException) { }
            if (Want.Contains("VOL")) R["VOL"] = Win.Volume();
            if (Want.Contains("HZ")) R["HZ"] = Win.Hz(System.Windows.Forms.Screen.PrimaryScreen.DeviceName);
            if (Want.Contains("RCLK") && !ramAsked)
            {
                ramAsked = true;
                using (var q = new System.Management.ManagementObjectSearcher("SELECT ConfiguredClockSpeed FROM Win32_PhysicalMemory"))
                    foreach (var m in q.Get()) { float v = Convert.ToSingle(m["ConfiguredClockSpeed"] ?? 0); if (v > 0 && !(R["RCLK"] <= v)) R["RCLK"] = v; }
            }
            else if (!Want.Contains("RCLK")) ramAsked = false;
        });
    }

    // Power from the wall is a guess: processor and card as measured, 35 W for the rest, 90 % efficient power supply.
    public static float Wall(float cpu, float gpu) { return float.IsNaN(cpu) ? float.NaN : (cpu + (float.IsNaN(gpu) ? 0 : gpu) + 35) / 0.9f; }
    void PowerLoop()
    {
        long t0 = Stopwatch.GetTimestamp();
        while (!stopping)
        {
            Thread.Sleep(1000);
            long t1 = Stopwatch.GetTimestamp(); double hours = Math.Min(5, (t1 - t0) / (double)Stopwatch.Frequency) / 3600; t0 = t1; // a PC that slept used nothing
            float w = Wall(R.CpuPower, R.GpuPower); R["WALL"] = w;
            lock (usage) { usage.Add(0, float.IsNaN(w) ? 0 : w * hours / 1000, DateTime.Now); R["KWH"] = usage.DayKwh > 0 ? (float)usage.DayKwh : float.NaN; R["TDAY"] = (float)(usage.DayBytes / 1073741824); R["TMON"] = (float)(usage.MonthBytes / 1073741824); }
        }
    }
    void AddTraffic(double bytes) { lock (usage) usage.Add(bytes, 0, DateTime.Now); }

    // Why the card runs below its full clock, from the reasons NVML reports
    static string Limit(ulong r) { return (r & 0x60) != 0 ? "issiqlik" : (r & 0x84) != 0 ? "vatt" : (r & 0x8) != 0 ? "drayver" : "yo'q"; }
}
