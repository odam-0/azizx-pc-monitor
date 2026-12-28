using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using LibreHardwareMonitor.Hardware;

// One sensor value, copied out of LibreHardwareMonitor so the name matching below can be tested without the hardware.
struct Reading
{
    public SensorType Type; public string Name; public float Value;
    public Reading(SensorType type, string name, float value) { Type = type; Name = name; Value = value; }
}

// Sensor names differ between Intel, AMD and NVIDIA; everything that depends on them is here.
static class Pick
{
    public static float First(List<Reading> all, SensorType type, bool zeroIsFine, params string[] names)
    {
        foreach (var n in names)
            foreach (var s in all)
                if (s.Type == type && s.Name == n && (s.Value > 0 || zeroIsFine && s.Value == 0)) return s.Value;
        return float.NaN;
    }
    public static float Max(List<Reading> all, SensorType type, Func<string, bool> name)
    {
        float v = float.NaN;
        foreach (var s in all) if (s.Type == type && s.Value > 0 && name(s.Name) && !(v >= s.Value)) v = s.Value;
        return v;
    }
    public static float CpuTemp(List<Reading> s)
    {
        float v = First(s, SensorType.Temperature, false, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "CCDs Max (Tdie)", "Core Max");
        return float.IsNaN(v) ? Max(s, SensorType.Temperature, n => !n.Contains("Distance")) : v;
    }
    // One value per core: its threads averaged. "CPU Core #3 Thread #2" and plain "CPU Core #3" both occur.
    public static float[] Cores(List<Reading> s)
    {
        var sum = new SortedDictionary<int, List<float>>();
        foreach (var x in s)
        {
            if (x.Type != SensorType.Load || !x.Name.StartsWith("CPU Core #")) continue;
            int n; if (!int.TryParse(x.Name.Substring(10).Split(' ')[0], out n)) continue;
            List<float> l; if (!sum.TryGetValue(n, out l)) sum[n] = l = new List<float>(); l.Add(x.Value);
        }
        return sum.Values.Select(l => l.Average()).ToArray();
    }
    public static void Fans(List<Reading> s, out float cpu, out float box)
    {
        var f = s.Where(x => x.Type == SensorType.Fan && x.Value > 0).ToList();
        int i = f.FindIndex(x => x.Name.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) >= 0); if (i < 0 && f.Count > 0) i = 0; // boards without names list the processor first
        cpu = i < 0 ? float.NaN : f[i].Value; if (i >= 0) f.RemoveAt(i);
        f.RemoveAll(x => x.Name.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("Pump", StringComparison.OrdinalIgnoreCase) >= 0);
        box = f.Count > 0 ? f.Max(x => x.Value) : float.NaN;
    }
    public static float CpuPower(List<Reading> s) { return First(s, SensorType.Power, false, "CPU Package", "Package"); }
    public static float CpuClock(List<Reading> s) { return Max(s, SensorType.Clock, n => !n.Contains("Bus")); }

    public static float GpuLoad(List<Reading> s)
    {
        float v = First(s, SensorType.Load, true, "GPU Core", "D3D 3D");
        return float.IsNaN(v) ? v : Math.Min(100, v);
    }
    public static float GpuTemp(List<Reading> s) { return First(s, SensorType.Temperature, false, "GPU Core", "GPU VR SoC", "GPU Hot Spot"); }
    public static float GpuClock(List<Reading> s) { return First(s, SensorType.Clock, true, "GPU Core"); }
    public static float GpuFan(List<Reading> s)
    {
        foreach (var x in s) if (x.Type == SensorType.Control && x.Name.StartsWith("GPU Fan")) return x.Value;
        return float.NaN;
    }
    public static float GpuPower(List<Reading> s)
    {
        float v = First(s, SensorType.Power, false, "GPU Package", "GPU PPT", "GPU Power", "GPU Core");
        return float.IsNaN(v) ? Max(s, SensorType.Power, n => true) : v;
    }
    // Used and total video memory in GB. Graphics built into the processor has no memory of its own and uses shared RAM.
    public static void GpuMemory(List<Reading> s, out float used, out float total)
    {
        foreach (var pair in new[] { "GPU Memory", "D3D Dedicated Memory", "D3D Shared Memory" })
        {
            used = First(s, SensorType.SmallData, true, pair + " Used") / 1024; total = First(s, SensorType.SmallData, false, pair + " Total") / 1024;
            if (used >= 0 && total > 0) return;
        }
        used = total = float.NaN;
    }
}

partial class Sensors
{
    // Every video card found, and the one the user wants ("" = automatic: a real card before one built into the processor).
    public volatile string[] GpuNames = new string[0];
    public volatile string GpuWish = "";
    volatile string nvidia;          // name of the chosen card when it is an NVIDIA one, otherwise null
    volatile bool gpuKnown, nvmlOk;
    static readonly object opening = new object();

    static Computer Open(string what, Action<Computer> enable)
    {
        try
        {
            var pc = new Computer(); enable(pc);
            lock (opening) pc.Open();
            return pc;
        }
        catch (Exception e) { Log.Once("open-" + what, e); return null; }
    }
    static List<Reading> Snap(IHardware hw)
    {
        var l = new List<Reading>(); hw.Update();
        foreach (var s in hw.Sensors)
        {
            s.ValuesTimeWindow = TimeSpan.Zero; // the library keeps a day of history per sensor by default; only the current value matters
            if (s.Value.HasValue && !float.IsNaN(s.Value.Value)) l.Add(new Reading(s.SensorType, s.Name, s.Value.Value));
        }
        return l;
    }

    void CpuTempLoop()
    {
        var pc = Open("cpu", c => c.IsCpuEnabled = true); if (pc == null) return;
        while (true)
        {
            try
            {
                var all = new List<Reading>(); foreach (var hw in pc.Hardware) all.AddRange(Snap(hw));
                R.CpuTemp = Pick.CpuTemp(all); R.CpuClock = Pick.CpuClock(all); R.CpuPower = Pick.CpuPower(all); CpuExtras(all);
                if (float.IsNaN(R.CpuTemp)) Log.Once("cputemp", "no temperature sensor value (not elevated, or PawnIO missing)");
            }
            catch (Exception e) { R.CpuTemp = R.CpuClock = R.CpuPower = float.NaN; Log.Once("cputemp", e); }
            Thread.Sleep(2000);
        }
    }

    static int Rank(HardwareType t) { return t == HardwareType.GpuNvidia ? 0 : t == HardwareType.GpuAmd ? 1 : 2; }

    // AMD and Intel cards, and NVIDIA ones when the driver's own interface does not answer.
    void GpuHwLoop()
    {
        var pc = Open("gpu", c => c.IsGpuEnabled = true);
        var cards = pc == null ? new List<IHardware>() : pc.Hardware.ToList();
        var size = new Dictionary<IHardware, float>();
        foreach (var c in cards)
        {
            float used = 0, total = 0;
            try { Pick.GpuMemory(Snap(c), out used, out total); } catch (Exception e) { Log.Once("gpu-size", e); }
            size[c] = total > 0 ? total : 0;
        }
        cards = cards.OrderBy(c => Rank(c.HardwareType)).ThenByDescending(c => size[c]).ToList();
        GpuNames = cards.Select(c => c.Name).Distinct().ToArray();
        while (true)
        {
            var card = cards.Find(c => c.Name == GpuWish) ?? cards.FirstOrDefault();
            nvidia = card == null ? "" : card.HardwareType == HardwareType.GpuNvidia ? card.Name : null;
            gpuKnown = true;
            bool main = nvidia == null || !nvmlOk;
            if (card != null && (main || Any("HOT", "VTMP", "VCLK")))
                try
                {
                    var s = Snap(card); GpuExtras(s); if (!main) { Thread.Sleep(1000); continue; }
                    float used, total; Pick.GpuMemory(s, out used, out total);
                    R.Gpu = Pick.GpuLoad(s); R.GpuTemp = Pick.GpuTemp(s); R.GpuClock = Pick.GpuClock(s); R.GpuFan = Pick.GpuFan(s); R.GpuPower = Pick.GpuPower(s);
                    R.VramTotal = total; R.VramFree = total - used;
                }
                catch (Exception e) { ClearGpu(); Log.Once("gpu-hw", e); }
            Thread.Sleep(1000);
        }
    }
    void ClearGpu() { R.Gpu = R.GpuTemp = R.VramFree = R.VramTotal = R.GpuClock = R.GpuFan = R.GpuPower = float.NaN; }

    // The NVML handle of the chosen card. Names are compared loosely because the two libraries spell them a little differently.
    static int NvmlCard(string name, out IntPtr dev)
    {
        uint n; int rc = Native.nvmlDeviceGetCount_v2(out n);
        for (uint i = 0; rc == 0 && i < n && !string.IsNullOrEmpty(name); i++)
        {
            var b = new byte[96];
            if (Native.nvmlDeviceGetHandleByIndex_v2(i, out dev) != 0 || Native.nvmlDeviceGetName(dev, b, 96) != 0) continue;
            string s = Encoding.ASCII.GetString(b).TrimEnd('\0');
            if (s.Length > 0 && (name.EndsWith(s) || s.EndsWith(name))) return 0;
        }
        return Native.nvmlDeviceGetHandleByIndex_v2(0, out dev);
    }

    // Temperature of the physical disk under a drive letter (StorageDeviceTemperatureProperty).
    static float DriveTemp(string letter)
    {
        using (var h = Native.CreateFile(@"\\.\" + letter + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            var q = new byte[12]; q[0] = 52;
            var o = new byte[512]; int n;
            if (h.IsInvalid || !Native.DeviceIoControl(h, 0x2D1400, q, q.Length, o, o.Length, out n, IntPtr.Zero)) return float.NaN;
            // header: Version, Size, short critical, short warning, ushort count, 2+8 reserved = 24; info: ushort index, short temp
            float v = BitConverter.ToUInt16(o, 12) > 0 ? BitConverter.ToInt16(o, 26) : float.NaN;
            return v > 0 && v < 150 ? v : float.NaN;
        }
    }
    void SsdLoop()
    {
        while (true)
        {
            foreach (var id in Want.Where(w => w == "SSD" || w.StartsWith("DISK")).ToList())
                try { R["T" + id] = DriveTemp(id == "SSD" ? Environment.SystemDirectory.Substring(0, 1) : id.Substring(4)); }
                catch (Exception e) { R["T" + id] = float.NaN; Log.Once("ssd", e); }
            Thread.Sleep(5000);
        }
    }
}
