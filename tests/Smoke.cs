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
    static int Main(string[] args)
    {
        Native.SetProcessDPIAware(); Console.OutputEncoding = System.Text.Encoding.UTF8; // first of all, like the program itself
        Store.Dir = Path.Combine(Path.GetTempPath(), "pcmonitor-test"); if (Directory.Exists(Store.Dir)) Directory.Delete(Store.Dir, true);
        Names(); Extras(); Tools(); Games(); Colours(); Windows(); Laptop(); Reports();
        if (args.Length == 0) Live(); // "windows": only the checks, for a run at another screen scale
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
        for (int i = 0; i < 5; i++) { var p = Settings.Preset(i, new Settings()); Is("look " + i + " only names real rows", p.Shown().Count == p.Items.Split(',').Length); }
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
    static readonly System.Drawing.Bitmap Sheet = new System.Drawing.Bitmap(7400, 650 * 16, System.Drawing.Imaging.PixelFormat.Format24bppRgb); static int sheetX, sheetY; // all windows side by side
    static void Shot(System.Windows.Forms.Form f, string name, Action then = null)
    {
        // drawn off every screen, so nothing appears in front of whoever runs this
        f.StartPosition = System.Windows.Forms.FormStartPosition.Manual; f.ShowInTaskbar = false; f.Location = new System.Drawing.Point(-5000, -5000); f.Show(); f.Location = new System.Drawing.Point(-5000, -5000); if (then != null) then(); System.Windows.Forms.Application.DoEvents(); if (f.IsDisposed) return; // closed itself
        using (var b = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, b.Width, b.Height)); b.Save(name + ".png"); if (Sheet != null) { using (var g = System.Drawing.Graphics.FromImage(Sheet)) g.DrawImageUnscaled(b, sheetX, sheetY); sheetX += b.Width + 6; } }
        f.Close();
    }
    static void Colours()
    {
        System.Drawing.Color c; Func<string, int> read = t => Hsv.Parse(t, out c) ? c.ToArgb() & 0xFFFFFF : -1;
        Is("colour codes", read("1F6FD0") == 0x1F6FD0 && read(" #1f6fd0 ") == 0x1F6FD0 && read("#17D") == 0x1177DD && read("") == -1 && read("12345") == -1 && read("GG0000") == -1 && read("-12345") == -1 && read("#1234567") == -1 && read(null) == -1);
        bool same = true; float h, s, v;
        for (int i = 0; i < 0x1000000; i += 251) { var a = System.Drawing.Color.FromArgb(255, System.Drawing.Color.FromArgb(i)); Hsv.From(a, out h, out s, out v); same &= Hsv.To(h, s, v).ToArgb() == a.ToArgb() && h >= 0 && h < 360 && s <= 1 && v <= 1; }
        Is("a colour survives hue, saturation and value", same);
        var set = new Settings(); Is("a new panel has the first theme", Theme.Of(set) == 0);
        for (int i = 0; i < Theme.All.Length; i++) { set.Adapt = 2; Theme.All[i].To(set); if (Theme.Of(set) != i || set.Adapt != 0) Is("theme " + i + " is recognised", false); }
        Is("the recommended look has the colours without a background", Theme.Of(Settings.Recommended()) == 3);
        Theme.All[0].To(set); set.Text = System.Drawing.Color.FromArgb(255, 1, 2, 3); Is("one other colour makes them own colours", Theme.Of(set) == -1 && !Theme.Known(set)); var clear = new Settings(); Theme.All[3].To(clear); clear.Opacity = 50; Is("a background ends the look without one", Theme.Of(clear) == -1 && Theme.Known(clear));
        var mine = Theme.Parse(Theme.From(set).ToString()); Theme.All[4].To(set); mine.To(set); Is("own colours come back", Theme.Of(set) == -1 && set.Text.ToArgb() == System.Drawing.Color.FromArgb(255, 1, 2, 3).ToArgb() && set.Opacity == 92 && Theme.Parse("") == null && Theme.Parse("1,2,3,4,5,6") == null);

        var old = System.Drawing.Color.FromArgb(255, 0x1F, 0x6F, 0xD0); var now = old; App.Cfg.Recent = ""; Action<ColorPicker, string> type = (p, t) => All(p).OfType<System.Windows.Forms.TextBox>().First().Text = t;
        Func<Action<ColorPicker>, ColorPicker> with = a => { var p = new ColorPicker("Rang", old, x => now = x); Shot(p, "picker", () => a(p)); return p; };
        with(p => { type(p, "#FF0000"); Is("the picker shows a colour at once", Hsv.Hex(now) == "FF0000"); type(p, "#FF00"); Is("half a code changes nothing", Hsv.Hex(now) == "FF0000"); p.CancelButton.PerformClick(); });
        Is("cancel gives the old colour back", now.ToArgb() == old.ToArgb() && App.Cfg.Recent == "");
        with(p => type(p, "#00FF00")); Is("closing the picker does the same", now.ToArgb() == old.ToArgb());
        with(p => { type(p, "#00FF00"); p.AcceptButton.PerformClick(); }); Is("accepting keeps the new one and remembers it", Hsv.Hex(now) == "00FF00" && App.Cfg.Recent == "00FF00");
        with(p =>
        {
            Action<System.Windows.Forms.Control, System.Windows.Forms.Keys> key = (t, k) => t.GetType().GetMethod("OnKeyDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(t, new object[] { new System.Windows.Forms.KeyEventArgs(k) });
            var shade = All(p).OfType<ShadeField>().First(); var hue = All(p).OfType<HueBar>().First(); type(p, "#FF0000"); key(shade, System.Windows.Forms.Keys.Down | System.Windows.Forms.Keys.Shift); Is("arrow keys: darker", Hsv.Hex(now) == "E60000");
            type(p, "#808080"); for (int i = 0; i < 12; i++) key(hue, System.Windows.Forms.Keys.Right | System.Windows.Forms.Keys.Shift); Is("grey has no hue to change", Hsv.Hex(now) == "808080"); key(shade, System.Windows.Forms.Keys.Right); Is("but keeps the one that was set", now.G > now.R && now.G > now.B);
            key(All(p).OfType<Swatches>().First(), System.Windows.Forms.Keys.Right); key(All(p).OfType<Swatches>().First(), System.Windows.Forms.Keys.Space); Is("arrow and Space take a ready colour", Hsv.Hex(now) == "D5DBE3");
        });
        with(p => { var shade = All(p).OfType<ShadeField>().First(); type(p, "#FF0000"); Press(shade, 0.5f, 0.5f); Is("a click on the field", Math.Abs(shade.S - 0.5f) < 0.02f && Math.Abs(shade.V - 0.5f) < 0.02f && Math.Abs(now.R - 128) < 4 && Math.Abs(now.G - 64) < 4); });
        App.Cfg.Theme = 1; foreach (var part in new[] { "shade", "hue", "hex", "ready" }) { string w = part; var p = new ColorPicker("Rang", old, x => { }); Shot(p, "focus-" + w, () => { Cues(p, All(p).First(x => w == "shade" ? x is ShadeField : w == "hue" ? x is HueBar : w == "hex" ? x is System.Windows.Forms.TextBox : x is Swatches)); if (w == "hex") type(p, "#12"); }); }
        App.Cfg.Recent = "";
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static void Press(System.Windows.Forms.Control c, float x, float y) { var at = new IntPtr((int)(c.Height * y) << 16 | (int)(c.Width * x)); SendMessage(c.Handle, 0x201, new IntPtr(1), at); SendMessage(c.Handle, 0x202, IntPtr.Zero, at); }
    static void Cues(System.Windows.Forms.Form f, System.Windows.Forms.Control c) { c.Focus(); SendMessage(c.Handle, 0x128, new IntPtr(0x10002), IntPtr.Zero); } // as after the first Tab
    static IEnumerable<System.Windows.Forms.Control> All(System.Windows.Forms.Control c) { return c.Controls.Cast<System.Windows.Forms.Control>().SelectMany(x => new[] { x }.Concat(All(x))); }
    static void Click(System.Windows.Forms.Control root, string name) { ((System.Windows.Forms.Button)All(root).First(c => c is System.Windows.Forms.Button && (c.Text == name || c.AccessibleName == name))).PerformClick(); }
    static System.Drawing.Size Px(int w, int h) { return new System.Drawing.Size((int)(w * Fit.K), (int)(h * Fit.K)); }
    static void Windows()
    {
        System.Windows.Forms.Application.EnableVisualStyles(); Console.WriteLine("screen scale " + Fit.K * 100 + "%");
        var r = new GameReport { Game = "Dota 2", Exe = "dota2.exe", Start = "2026-12-29 20:00", Seconds = 5025, Played = 4710, Fps = 143.6f, Low1 = 98, Low01 = 71, Cpu = 34, CpuTemp = 66, CpuTempMax = 79, Gpu = 91, GpuTemp = 68, GpuTempMax = 74, Ram = 17.4f, Vram = 5.9f, Watts = 176, Kwh = 0.23f };
        App.Cfg.Theme = 1; Shot(new HistoryWindow(), "history"); for (int i = 0; i < 20; i++) r.Append(); Shot(new HistoryWindow(), "history-long"); App.Cfg.Theme = 2; Shot(new HistoryWindow(), "history-light");
        int draws = 0, wide = 0; Overlay.Tap = b => { draws++; wide = b.Width; b.Save("overlay.png"); };
        var fed = new Sensors(); fed.R.Fps = 144; fed.R.Low = 98; fed.R.Gpu = 62; fed.R.GpuTemp = 64; fed.R.GpuPower = 118; fed.R.VramTotal = 8; fed.R.VramFree = 2.9f; fed.R.Cpu = 31; fed.R.CpuTemp = 58; fed.R.CpuPower = 47; fed.R.RamTotal = 32; fed.R.RamFree = 14.6f; fed.R.Down = 3.4f; fed.R.Up = 0.4f; fed.R.Disks = new Dictionary<string, float> { { "SSD", 212 } };
        var panel = new Overlay(fed); panel.Cfg = new Settings { Layout = 1 }; panel.Apply(); Is("panel draws", draws == 1);
        int before = wide; panel.ToggleMini(); Is("a shrunk panel is narrower and expands again", wide < before && App.Cfg.Mini); panel.ToggleMini(); Is("expanded", wide == before && !App.Cfg.Mini);
        draws = 0; panel.Toggle(); panel.SetEditing(true); Is("a hidden panel stays hidden while the settings are open", draws == 0); panel.Toggle(); Is("shown again", draws > 0); panel.SetEditing(false);
        for (int lang = 1; lang < L.Codes.Length; lang++)
        {
            L.Use(lang); App.Cfg.Theme = 1 + (lang + 1) % 2; string to = "-" + L.Codes[lang]; sheetX = 0; sheetY = (lang - 1) * 650; // dark and light by turns
            for (int i = 0; i < 8; i++) { int n = i; var w = new SettingsWindow(panel); w.OpenPage(n); Shot(w, "settings" + n + to); }
            App.Cfg.Recent = "1F6FD0,FF8A3D,C6F06A"; Shot(new ColorPicker(L.T("Fon rangi"), System.Drawing.Color.FromArgb(0x1F, 0x6F, 0xD0), c => { }), "picker" + to);
            Shot(new ReportWindow(r, false, s => { }, () => { }), "report" + to); Shot(new WelcomeWindow(panel, true), "question" + to); Shot(new ReportQuestion(), "consent" + to); App.Cfg.Bugs = 0; var more = new WelcomeWindow(panel, true); Shot(more, "welcome" + to, more.Choose);
        }
        Look(panel);
        Is("every text fits: " + string.Join(" / ", Fit.Clipped), Fit.Clipped.Count == 0);
        var all = L.Read("en"); bool whole = true;
        for (int lang = 2; lang < L.Codes.Length; lang++)
        {
            L.Use(lang); new HistoryWindow().Dispose(); foreach (var m in Metric.All) { m.Title.ToString(); m.Short.ToString(); }
            foreach (var t in new[] { "issiqlik", "vatt", "drayver", "yo'q" }) L.T(t);
            var d = L.Read(L.Codes[lang]); foreach (var w in all.Keys) if (!d.ContainsKey(w) || d[w].Trim() == "" && all[w] != "") { whole = false; Console.WriteLine(L.Codes[lang] + " lacks: " + w); }
            // the setup window, with the sizes from Setup.cs
            foreach (var t in d.Values.Where(x => x.Contains("pawnio.eu"))) Fit.Choose(t, Fit.F("Segoe UI", 9), Px(402, 56), true);
            foreach (var t in new[] { "Dastur va uning avtomatik ishga tushishi o'chiriladi. Sozlamalaringiz va o'yinlar tarixi qoladi.", "GPU, CPU, RAM, harorat va FPS ekran burchagida. O'yin yopilganda hisobot chiqaradi." }) Fit.Choose(L.T(t), Fit.F("Segoe UI", 10), Px(420, 44), true);
            Fit.Choose(L.T("O'rnatish bilan foydalanish shartlariga rozi bo'lasiz. Xato hisoboti faqat keyin \"Ha\" desangiz yuboriladi."), Fit.F("Segoe UI", 9), Px(420, 40), true);
        }
        Is("all languages have all texts", whole); Is("setup texts fit: " + string.Join(" / ", Fit.Clipped), Fit.Clipped.Count == 0);
        var fine = panel.Sensors.GpuNames.Concat(L.Names).Concat(new[] { "Segoe UI", "Consolas", "Arial", "Verdana", "Tahoma", "Calibri", "Cascadia Mono", "Bahnschrift", "Georgia", "Impact", "Azizx PC Monitor" }).ToArray();
        var missed = L.Missed.Where(t => !fine.Contains(t) && !t.StartsWith("Monitor ")).ToArray(); Is("nothing is left untranslated: " + string.Join(" / ", missed), missed.Length == 0);
        var culture = Thread.CurrentThread.CurrentUICulture;
        Func<string, string> windows = c => { Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(c); L.Use(0); return L.Code; };
        Is("language comes from Windows", windows("ru-RU") == "ru" && windows("uz-Latn-UZ") == "uz" && windows("pt-BR") == "pt" && windows("zh-CN") == "zh" && windows("sv-SE") == "en"); Thread.CurrentThread.CurrentUICulture = culture;
        var rec = Settings.Recommended(); Is("recommended look", rec.Shown().Count == 7 && rec.Anchor == 3 && rec.MemMode == 1);
        L.Use(1); App.Cfg.Theme = 0; Sheet.Save("sheet.png"); panel.StopSensors();
        string old = Path.Combine(Store.Dir, "old"); Directory.CreateDirectory(old); Is("new user: language of Windows", L.Saved(old) == 0);
        File.WriteAllText(Path.Combine(old, "settings.ini"), "Scale=100"); Is("user from 1.1 keeps Uzbek", L.Saved(old) == 1); File.WriteAllText(Path.Combine(old, "app.ini"), "Language=2"); Is("the chosen language wins", L.Saved(old) == 2);
        Is("windows open", File.Exists("report-uz.png") && File.Exists("history.png"));
    }

    // The page with the colours: what is marked, what is switched off, and how it looks in the main states.
    static void Look(Overlay panel)
    {
        L.Use(2); App.Cfg.Own = ""; Func<SettingsWindow, string> marked = w => string.Join(",", All(w).OfType<ThemeTile>().Where(t => t.Picked).Select(t => t.Text)); Func<SettingsWindow, int> usable = w => All(w).OfType<ColorButton>().Count(b => b.Enabled);
        Action<string, Settings, Action<SettingsWindow>> shot = (name, cfg, then) => { panel.Cfg = cfg; panel.Apply(); for (int t = 1; t < 3; t++) { App.Cfg.Theme = t; var w = new SettingsWindow(panel); w.OpenPage(name.StartsWith("look") ? 1 : 2); Shot(w, name + (t == 1 ? "-dark" : "-light"), () => then(w)); } };
        shot("colours", new Settings(), w => Is("the theme in use is marked", marked(w) == "Dark" && usable(w) == 4));
        shot("colours-screen", Settings.Recommended(), w => Is("colours from the screen: no theme marked, only the background is free", marked(w) == "" && usable(w) == 1));
        var own = new Settings { Layout = 1, Text = System.Drawing.Color.FromArgb(255, 0xC6, 0xF0, 0x6A), Line = System.Drawing.Color.FromArgb(255, 0xFF, 0x8A, 0x3D) }; shot("colours-own", own, w => Is("own colours are marked", marked(w) == "Own colours"));
        App.Cfg.Theme = 1; var one = new SettingsWindow(panel); one.OpenPage(2); panel.Cfg.Adapt = 2;
        Shot(one, "colours-pink", () => { Click(one, "Pink"); Is("a click on a theme uses it and stops following the screen", marked(one) == "Pink" && panel.Cfg.Adapt == 0); Click(one, "Own colours"); Is("own colours are kept beside the themes", marked(one) == "Own colours" && Hsv.Hex(panel.Cfg.Text) == "C6F06A"); Click(one, "White or black"); Is("following the screen can be switched on", panel.Cfg.Adapt == 1 && usable(one) == 1); });
        foreach (var part in new[] { "tile", "bar", "row", "slider" }) { string w = part; var f = new SettingsWindow(panel); f.OpenPage(2); Shot(f, "focus-" + w, () => Cues(f, All(f).First(x => w == "tile" ? x is ThemeTile && x.Text == "Amber" : w == "bar" ? x.Text == "White or black" : w == "row" ? x is ColorButton && x.Enabled : x is Slide && x.Visible))); }
        // a colour row opens the picker; the panel has no background here, so the first colour also has to make it visible
        panel.Cfg = new Settings { Opacity = 0 }; panel.Apply(); var rowed = new SettingsWindow(panel); rowed.OpenPage(2);
        Shot(rowed, "row-picker", () =>
        {
            Action<Action<ColorPicker>> pick = act =>
            {
                bool met = false; using (var wait = new System.Windows.Forms.Timer { Interval = 1 })
                {
                    wait.Tick += (s, e) => { var p = System.Windows.Forms.Application.OpenForms.OfType<ColorPicker>().FirstOrDefault(); if (p == null) return; wait.Stop(); met = true; try { act(p); } finally { p.Close(); } };
                    wait.Start(); Click(rowed, "Background");
                }
                Is("a colour row opens the picker", met);
            };
            Action<ColorPicker> red = p => All(p).OfType<System.Windows.Forms.TextBox>().First().Text = "#C02020";
            pick(p => { red(p); Is("the panel follows the picker", Hsv.Hex(panel.Cfg.Back) == "C02020" && panel.Cfg.Opacity == 92); }); Is("closing the picker brings back colour and transparency", Hsv.Hex(panel.Cfg.Back) == "101318" && panel.Cfg.Opacity == 0);
            pick(p => { red(p); Click(p, "Done"); }); Is("an accepted colour stays", Hsv.Hex(panel.Cfg.Back) == "C02020" && panel.Cfg.Opacity == 92);
        });
        var size = new SettingsWindow(panel); size.OpenPage(1); Shot(size, "slider", () => { var t = All(size).OfType<Slide>().First(x => x.AccessibleName == "Size"); Press(t, 0.5f, 0.5f); Is("a click on a slider goes there", Math.Abs(panel.Cfg.Scale - 180) < 4 && t.Value == panel.Cfg.Scale); });
        panel.Cfg.Custom = false; panel.Cfg.Anchor = 3; var place = new SettingsWindow(panel); place.OpenPage(3); Shot(place, "place", () => { Click(place, "Bottom left"); Is("a click on a place", panel.Cfg.Anchor == 7 && All(place).OfType<Option>().Count(x => x.Look == Option.Kind.Spot && x.Picked) == 1); });
        shot("look", new Settings { Graph = true }, w => { }); shot("look-grid", Settings.Preset(3, new Settings()), w => { }); shot("look-line", Settings.Recommended(), w => { }); shot("look-big", new Settings { Scale = 300 }, w => { });
        panel.Cfg = new Settings(); panel.Apply();
    }

    // Error reports: nothing without a yes, nothing about the user, and a crash without internet is sent later.
    static void Reports()
    {
        var got = new List<string>(); bool net = true; var web = Bugs.Post; Bugs.Post = b => { lock (got) got.Add(b); return net; }; Func<int> count = () => { Thread.Sleep(150); lock (got) return got.Count; }; string kept = Store.At("crash.txt");
        Exception bug = null; try { try { File.ReadAllText(@"C:\Users\Olimjon Karimov\My Games\save.txt"); } catch (Exception e) { throw new InvalidOperationException("dota2.exe of " + Environment.UserName + " on " + Environment.MachineName + " me@mail.com 192.168.1.5 \"secret name\"", e); } } catch (Exception e) { bug = e; }
        foreach (int no in new[] { 0, 2 }) { App.Cfg.Bugs = no; Log.Once("test-no" + no, bug); Bugs.Crash(bug); Bugs.Start().Join(); } Is("no reports without permission", count() == 0 && !File.Exists(kept));
        Bugs.Allow(true); Log.Once("test-yes", bug); Is("an error is reported", count() == 1); string text = got[0]; Console.WriteLine(text);
        Is("a report has nothing personal", !new[] { "Olimjon", "Karimov", "Games", "dota2", "mail.com", "192.168", "secret", Environment.UserName, Environment.MachineName }.Any(x => text.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0) && text.Contains("InvalidOperationException") && text.Contains("\"stack\":\"   "));
        Log.Once("test-text", "only a remark"); Log.Once("test-web", new System.Net.WebException("offline")); Is("remarks and a missing connection are not reported", count() == 1);
        net = false; Bugs.Crash(bug); Is("a crash is kept while there is no internet", count() == 2 && File.Exists(kept)); net = true; Bugs.Start().Join(); Is("it is sent at the next start", count() == 3 && got[2].Contains("\"crash\":true") && !File.Exists(kept));
        net = false; Bugs.Crash(bug); Bugs.Allow(false); Is("switching reports off deletes a kept one", !File.Exists(kept)); net = true; Bugs.Allow(true); for (int i = 0; i < 20; i++) Log.Once("test-many" + i, bug); Is("at most five errors in one run", count() == 8);
        File.WriteAllText("bug.json", text); App.Cfg.Bugs = 0; Bugs.Post = web;
    }

    // A laptop and other video cards cannot be tested on this PC; this feeds the panel what they would report.
    static void Laptop()
    {
        var s = new Sensors(); Metric.Use(s.R); var cfg = new Settings { Items = "BAT,BATW,BATT,GPU,VRAM,WIFI", Layout = 0, MemMode = 1 };
        s.R["BAT"] = 9; s.R["BATW"] = -18.4f; s.R["BATT"] = 25; s.R["WIFI"] = 70; s.R.Gpu = 35; s.R.GpuTemp = 61; s.R.VramTotal = 8; s.R.VramFree = 6;
        Func<string, Metric> row = id => Metric.All.Find(m => m.Id == id); Func<string, string> text = id => row(id).Text(row(id).Value(s.R, cfg), cfg);
        Is("laptop battery rows", text("BAT") == "9%" && text("BATW") == "-18.4 W" && text("BATT") == "0:25" && row("BAT").Level(s.R) == 2 && row("BATT").Level(s.R) == 1);
        Is("shared video memory in GB", text("VRAM") == "2.0 GB"); bool drawn = false; Overlay.Tap = b => { drawn = true; b.Save("laptop.png"); }; var p = new Overlay(s); p.Cfg = cfg; p.Apply(); Is("laptop panel draws", drawn);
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
