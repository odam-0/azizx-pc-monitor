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
        Store.Dir = Path.Combine(Path.GetTempPath(), "pcmonitor-test"); if (Directory.Exists(Store.Dir)) Directory.Delete(Store.Dir, true);
        Names(); Extras(); Tools(); Games(); Windows();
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

    static void Extras()
    {
        var s = new List<Reading> { S(SensorType.Load, "CPU Core #2 Thread #1", 10), S(SensorType.Load, "CPU Core #2 Thread #2", 30), S(SensorType.Load, "CPU Core #1", 50), S(SensorType.Load, "CPU Core Max", 99) };
        Is("load of every core", string.Join(",", Pick.Cores(s)) == "50,20");
        float a, b; Pick.Fans(new List<Reading> { S(SensorType.Fan, "Chassis Fan #1", 700), S(SensorType.Fan, "CPU Fan", 1200), S(SensorType.Fan, "Chassis Fan #2", 900) }, out a, out b); Is("fans", a == 1200 && b == 900);
        var u = new Usage(); u.Add(100, 1, new DateTime(2026, 1, 30)); u.Add(50, 1, new DateTime(2026, 1, 31)); Is("traffic: new day", u.DayBytes == 50 && u.MonthBytes == 150 && u.DayKwh == 1); u.Add(5, 0, new DateTime(2026, 2, 1)); Is("traffic: new month", u.MonthBytes == 5);
        var t = Enumerable.Range(0, 1001).Select(i => i * 0.01).ToArray(); for (int i = 981; i < t.Length; i++) t[i] = t[i - 1] + 0.1; Is("1% low from frame times", Math.Abs(Sensors.Slow(t, 100, 0.99, 100) - 10) < 0.1);
        Is("every row has its own id", Metric.All.Select(m => m.Id).Distinct().Count() == Metric.All.Count);
    }

    static void Tools()
    {
        var a = new HeatAlarm(); var t = new DateTime(2026, 1, 1); int beeps = 0; for (int i = 0; i < 100; i++) if (a.Step(true, t.AddSeconds(i))) beeps++;
        Is("heat alarm: at 10 s and a minute later", beeps == 2 && !a.Step(false, t.AddSeconds(200)));
        var mine = new Version(1, 1, 0, 0);
        Is("newer version is seen", Updates.Parse("{\"tag_name\": \"v1.2.0\"}", mine) == "1.2.0" && Updates.Parse("{\"tag_name\":\"v1.1.0\"}", mine) == "" && Updates.Parse("{\"tag_name\":\"v1.0.9\"}", mine) == "" && Updates.Parse("nonsense", mine) == "");
        Is("hotkey names", HotKey.Name(new AppSettings().KeyToggle) == "Ctrl+Shift+F10" && HotKey.Name(new AppSettings().KeySettings) == "Ctrl+Shift+F11");
        Is("a plain letter is no hotkey", !HotKey.Fine(System.Windows.Forms.Keys.A) && HotKey.Fine(System.Windows.Forms.Keys.A | System.Windows.Forms.Keys.Control) && HotKey.Fine(System.Windows.Forms.Keys.F9));
        CsvLog.Folder = Path.Combine(Store.Dir, "csv"); var c = new CsvLog(); c.Write(new[] { "A,b" }, new[] { "1" }, t); c.Write(new[] { "A,b" }, new[] { "2" }, t.AddSeconds(1)); c.Close();
        var lines = File.ReadAllLines(Directory.GetFiles(CsvLog.Folder)[0]); Is("csv log", lines.Length == 3 && lines[0] == "Vaqt,\"A,b\"" && lines[2].EndsWith(",2"));
        var s = Settings.Preset(2, new Settings()); s.Text = System.Drawing.Color.FromArgb(255, 1, 2, 3); string file = Path.Combine(Store.Dir, "x.pcmonitor"); Store.Save(s, file); var back = Settings.Load(file);
        Is("a look survives a file", back.Items == s.Items && back.Text.ToArgb() == s.Text.ToArgb() && back.Opacity == s.Opacity);
        File.WriteAllText(file, "Items=NOPE\nScale=99999\nFontName=\nLayout=x"); back = Settings.Load(file); Is("a broken file is repaired", back.Shown().Count > 0 && back.Scale == 300);
        for (int i = 0; i < 4; i++) { var p = Settings.Preset(i, new Settings()); Is("look " + i + " only names real rows", p.Shown().Count == p.Items.Split(',').Length); }
    }

    static void Games()
    {
        var f = new FrameStats(); for (int i = 0; i < 9900; i++) f.Add(0.01); for (int i = 0; i < 100; i++) f.Add(0.05); f.Add(5);
        Is("average FPS weighs frames by time", Math.Abs(f.Average - 10000 / 104.0) < 0.1); Is("1% low", Math.Abs(f.Low(0.01) - 20) < 0.1); Is("a pause is not a frame", f.Count == 10000);

        Func<string, bool, int> judge = (p, full) => GameRules.Judge(new Front { Pid = 1, Path = p, Title = "", Full = full });
        Is("Steam game", judge(@"D:\SteamLibrary\steamapps\common\Dota 2\game\bin\win64\dota2.exe", false) == 2);
        Is("browser in full screen is not a game", judge(@"C:\Program Files\Google\Chrome\Application\chrome.exe", true) == 0);
        Is("unknown program: only in full screen", judge(@"C:\Stuff\thing.exe", true) == 1 && judge(@"C:\Stuff\thing.exe", false) == 0);
        Is("a game in a folder called Windows", judge(@"C:\Builds\Windows\thing.exe", true) == 1 && judge(@"C:\Windows\System32\thing.exe", true) == 0);
        Is("launcher is not a game", judge(@"C:\Epic Games\X\XLauncher.exe", true) == 0);
        App.SetRule(new GameRule { Exe = "thing.exe", Kind = 1 }); Is("the user's word wins", judge(@"C:\Stuff\thing.exe", false) == 2);
        Is("name from the Steam folder", GameRules.NameOf(new Front { Path = @"D:\SteamLibrary\steamapps\common\Dota 2\dota2.exe" }) == "Dota 2");

        var sensors = new Sensors(); var w = new GameWatch(sensors); bool alive = true; GameReport got = null; int began = 0, ended = 0; var t0 = new DateTime(2026, 1, 1, 20, 0, 0); int sec = 0;
        w.Started = s => began++; w.Ended = (s, r) => { ended++; got = r; };
        Action<int, string> step = (pid, path) => w.Step(new Front { Pid = pid, Path = path, Title = "" }, t0.AddSeconds(sec++), s => alive, x => IntPtr.Zero, h => t0);
        string game = @"D:\SteamLibrary\steamapps\common\Dota, 2\dota2.exe", other = @"C:\Windows\notepad.exe";
        sensors.R.GpuTemp = 60; sensors.R.CpuTemp = 70; sensors.R.Fps = 144;
        for (int i = 0; i < 65; i++) step(7, game);
        sensors.R.GpuTemp = 80; for (int i = 0; i < 60; i++) step(7, game);
        sensors.R.GpuTemp = 20; for (int i = 0; i < 30; i++) step(8, other); // Alt+Tab
        Is("one start, no end while the game runs", began == 1 && ended == 0);
        alive = false; step(8, other);
        Is("closing the game makes a report", ended == 1 && got != null && got.Game == "Dota, 2");
        Is("whole time and played time", got.Seconds == 155 && got.Played == 121);
        Is("averages only count the game in front", Math.Abs(got.GpuTemp - 69.9f) < 0.2f && got.GpuTempMax == 80 && got.CpuTemp == 70 && got.Fps == 144);
        got.Append(); var h1 = GameReport.History(); Is("history survives a restart", h1.Count == 1 && h1[0].Game == "Dota, 2" && h1[0].Played == 121 && float.IsNaN(h1[0].Low1));
        alive = true; ended = 0; got = null; for (int i = 0; i < 20; i++) step(9, game); alive = false; step(8, other);
        Is("a few seconds make no report", ended == 1 && got == null);
    }
    static readonly System.Drawing.Bitmap Sheet = new System.Drawing.Bitmap(5600, 1300); static int sheetX, sheetY; // all windows side by side
    static void Shot(System.Windows.Forms.Form f, string name)
    {
        // drawn off every screen, so nothing appears in front of whoever runs this
        f.StartPosition = System.Windows.Forms.FormStartPosition.Manual; f.ShowInTaskbar = false; f.Location = new System.Drawing.Point(-5000, -5000); f.Show(); f.Location = new System.Drawing.Point(-5000, -5000); System.Windows.Forms.Application.DoEvents();
        using (var b = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, b.Width, b.Height)); b.Save(name + ".png"); if (Sheet != null) { using (var g = System.Drawing.Graphics.FromImage(Sheet)) g.DrawImageUnscaled(b, sheetX, sheetY); sheetX += b.Width + 6; } }
        f.Close();
    }
    static void Windows()
    {
        System.Windows.Forms.Application.EnableVisualStyles();
        var r = new GameReport { Game = "Dota 2", Exe = "dota2.exe", Start = "2026-12-29 20:00", Seconds = 5025, Played = 4710, Fps = 143.6f, Low1 = 98, Low01 = 71, Cpu = 34, CpuTemp = 66, CpuTempMax = 79, Gpu = 91, GpuTemp = 68, GpuTempMax = 74, Ram = 17.4f, Vram = 5.9f, Watts = 176, Kwh = 0.23f };
        Shot(new HistoryWindow(), "history");
        int draws = 0, wide = 0; Overlay.Tap = b => { draws++; wide = b.Width; b.Save("overlay.png"); };
        var panel = new Overlay(); panel.Cfg = new Settings { Layout = 1 }; panel.Apply(); Is("panel draws", draws == 1);
        int before = wide; panel.ToggleMini(); Is("a shrunk panel is narrower and expands again", wide < before && App.Cfg.Mini); panel.ToggleMini(); Is("expanded", wide == before && !App.Cfg.Mini);
        draws = 0; panel.Toggle(); panel.SetEditing(true); Is("a hidden panel stays hidden while the settings are open", draws == 0); panel.Toggle(); Is("shown again", draws > 0); panel.SetEditing(false);
        for (int lang = 1; lang <= 2; lang++)
        {
            L.Use(lang); App.Cfg.Theme = lang; string to = lang == 1 ? "" : "-en-light"; sheetX = 0; sheetY = (lang - 1) * 650; // Uzbek on dark, English on light
            for (int i = 0; i < 7; i++) { int n = i; var w = new SettingsWindow(panel); w.OpenPage(n); Shot(w, "settings" + n + to); }
            Shot(new ReportWindow(r, false, s => { }, () => { }), "report" + to); Shot(new WelcomeWindow(panel, true), "welcome" + to);
        }
        new HistoryWindow().Dispose(); foreach (var m in Metric.All) { m.Title.ToString(); m.Short.ToString(); }
        foreach (var t in new[] { "issiqlik", "vatt", "drayver" }) L.T(t);
        var fine = panel.Sensors.GpuNames.Concat(new[] { "Segoe UI", "Consolas", "Arial", "Verdana", "Tahoma", "Calibri", "Cascadia Mono", "Bahnschrift", "Georgia", "Impact" }).ToArray();
        var missed = L.Missed.Where(t => !fine.Contains(t) && !t.StartsWith("Monitor ")).ToArray(); Is("everything has an English text: " + string.Join(" / ", missed), missed.Length == 0);
        L.Use(1); App.Cfg.Theme = 0; Sheet.Save("sheet.png"); panel.StopSensors();
        string old = Path.Combine(Store.Dir, "old"); Directory.CreateDirectory(old); Is("new user: language of Windows", L.Saved(old) == 0);
        File.WriteAllText(Path.Combine(old, "settings.ini"), "Scale=100"); Is("user from 1.1 keeps Uzbek", L.Saved(old) == 1); File.WriteAllText(Path.Combine(old, "app.ini"), "Language=2"); Is("the chosen language wins", L.Saved(old) == 2);
        Is("windows open", File.Exists("report.png") && File.Exists("history.png"));
    }

    static void Live()
    {
        var s = new Sensors(); var cfg = new Settings(); Metric.Use(s.R);
        s.SetWant(Metric.All.Select(m => m.Id).Except(new[] { "FPS", "LOW", "L01", "FT", "FTG" }));
        s.Start(); Thread.Sleep(9000);
        Console.WriteLine("cards: " + string.Join(", ", s.GpuNames));
        foreach (var m in Metric.All)
        {
            float v = m.Value(s.R, cfg), t = m.Temp == null ? float.NaN : m.Temp(s.R);
            Console.WriteLine("  " + m.Id.PadRight(8) + (float.IsNaN(v) ? "-" : m.Text(v, cfg)) + (float.IsNaN(t) ? "" : "  " + t + " C") + "  level " + m.Level(s.R));
        }
        foreach (var id in new[] { "HOT", "VCLK", "CORES", "TOPC", "TOPR", "RCLK", "DREAD", "DBUSY", "HZ", "TDAY" }) Is("measured here: " + id, !float.IsNaN(s.R[id]));
        var c = new Settings { Items = "FTG,CORES,TOPC,TOPR,HOT,DREAD,PING,HZ", Layout = 0, Scale = 200 }; s.R.Lists["FTG"] = Enumerable.Range(0, 90).Select(i => i == 60 ? 30f : 7 + i % 3).ToArray(); s.R["FTG"] = 8;
        Overlay.Tap = b => b.Save("extras.png"); var p = new Overlay(s); p.Cfg = c; p.Apply();
        Is("processor load and RAM are measured", !float.IsNaN(s.R.Cpu) && s.R.RamTotal > 0);
        s.Stop();
    }
}
