using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using LibreHardwareMonitor.Hardware;

// Checks that need no special hardware, then a short look at what this PC reports. Run tests\run.ps1.
static class Smoke
{
    static int bad;
    static void Is(string what, bool ok) { if (!ok) bad++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); }
    static bool Near(float a, float b) { return Math.Abs(a - b) < 0.01f; }
    static Reading T(string n, float v) { return new Reading(SensorType.Temperature, n, v); }
    static Reading S(SensorType t, string n, float v) { return new Reading(t, n, v); }

    [STAThread]
    static int Main()
    {
        Names();
        Live();
        Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED");
        return bad;
    }

    static void Names()
    {
        var ryzen = new List<Reading> { T("Core (Tctl/Tdie)", 61), T("CCD1 (Tdie)", 58), S(SensorType.Power, "Package", 74), S(SensorType.Clock, "Bus Speed", 9999), S(SensorType.Clock, "Core #1", 4600), S(SensorType.Clock, "Core #2", 4700) };
        Is("AMD processor temperature", Near(Pick.CpuTemp(ryzen), 61)); Is("AMD processor watts", Near(Pick.CpuPower(ryzen), 74)); Is("fastest core, bus ignored", Near(Pick.CpuClock(ryzen), 4700));
        var intel = new List<Reading> { T("P-Core #1 Distance to TjMax", 70), T("Core Max", 55), T("CPU Package", 56), S(SensorType.Power, "CPU Package", 0) };
        Is("Intel processor temperature", Near(Pick.CpuTemp(intel), 56)); Is("0 W means no reading", float.IsNaN(Pick.CpuPower(intel)));
        Is("distance to the limit is not a temperature", float.IsNaN(Pick.CpuTemp(new List<Reading> { T("P-Core #1 Distance to TjMax", 70) })));

        float used, total;
        var radeon = new List<Reading> { S(SensorType.Load, "GPU Core", 0), T("GPU Core", 50), T("GPU Hot Spot", 66), S(SensorType.Control, "GPU Fan", 31), S(SensorType.Power, "GPU Package", 180), S(SensorType.SmallData, "GPU Memory Used", 2048), S(SensorType.SmallData, "GPU Memory Total", 16384) };
        Pick.GpuMemory(radeon, out used, out total);
        Is("AMD card", Near(Pick.GpuLoad(radeon), 0) && Near(Pick.GpuTemp(radeon), 50) && Near(Pick.GpuFan(radeon), 31) && Near(Pick.GpuPower(radeon), 180) && Near(used, 2) && Near(total, 16));
        var uhd = new List<Reading> { S(SensorType.Load, "D3D 3D", 12), S(SensorType.SmallData, "D3D Shared Memory Used", 1024), S(SensorType.SmallData, "D3D Shared Memory Total", 8192) };
        Pick.GpuMemory(uhd, out used, out total);
        Is("Intel built-in graphics", Near(Pick.GpuLoad(uhd), 12) && Near(used, 1) && Near(total, 8) && float.IsNaN(Pick.GpuTemp(uhd)) && float.IsNaN(Pick.GpuFan(uhd)));
    }

    static void Live()
    {
        var s = new Sensors(); var cfg = new Settings();
        s.SetWant(Metric.All.Select(m => m.Id).Where(i => i != "FPS" && i != "LOW"));
        s.Start(); Thread.Sleep(9000);
        Console.WriteLine("cards: " + string.Join(", ", s.GpuNames));
        foreach (var m in Metric.All)
        {
            float v = m.Value(s.R, cfg), t = m.Temp == null ? float.NaN : m.Temp(s.R);
            Console.WriteLine("  " + m.Id.PadRight(8) + (float.IsNaN(v) ? "-" : m.Text(v, cfg)) + (float.IsNaN(t) ? "" : "  " + t + " C") + "  level " + m.Level(s.R));
        }
        Is("processor load and RAM are measured", !float.IsNaN(s.R.Cpu) && s.R.RamTotal > 0);
        s.Stop();
    }
}
