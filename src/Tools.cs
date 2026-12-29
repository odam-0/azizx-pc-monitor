using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("PC Monitor")]
[assembly: AssemblyProduct("PC Monitor")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

// Beeps when a chip stays too hot: after 10 seconds, then once a minute.
class HeatAlarm
{
    DateTime from = DateTime.MaxValue, last = DateTime.MinValue;
    public bool Step(bool hot, DateTime now)
    {
        if (!hot) { from = DateTime.MaxValue; return false; }
        if (from > now) from = now;
        if ((now - from).TotalSeconds < 10 || (now - last).TotalSeconds < 60) return false;
        last = now; return true;
    }
}

// Writes the rows on the panel to Documents\PC Monitor\*.csv; other rows on the panel start another file.
class CsvLog
{
    public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PC Monitor");
    StreamWriter file; string columns = "";
    static string Quote(string s) { return s.IndexOfAny(new[] { ',', '"' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\""; }
    public void Write(IList<string> names, IList<string> values, DateTime now)
    {
        try
        {
            string head = "Vaqt," + string.Join(",", names.Select(Quote));
            if (file == null || head != columns)
            {
                Close(); Directory.CreateDirectory(Folder); columns = head;
                file = new StreamWriter(Path.Combine(Folder, now.ToString("yyyy-MM-dd HH-mm-ss") + ".csv"), true, new UTF8Encoding(true)) { AutoFlush = true };
                file.WriteLine(head);
            }
            file.WriteLine(now.ToString("yyyy-MM-dd HH:mm:ss") + "," + string.Join(",", values.Select(Quote)));
        }
        catch (Exception e) { Log.Once("csv", e); }
    }
    public void Close() { if (file != null) { file.Dispose(); file = null; } }
}

// Asks GitHub once a day which version is the newest. Nothing is downloaded or installed, the user only gets told.
static class Updates
{
    public const string Page = "https://github.com/odam-0/azizx-pc-monitor/releases/latest";
    public static string Newer = "";
    public static Version Mine { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
    public static string Parse(string json, Version mine)
    {
        var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?(\\d+(?:\\.\\d+){1,3})\""); Version v;
        return m.Success && Version.TryParse(m.Groups[1].Value, out v) && new Version(v.Major, v.Minor, Math.Max(0, v.Build)) > new Version(mine.Major, mine.Minor, mine.Build) ? m.Groups[1].Value : "";
    }
    public static void Watch(Action found)
    {
        new Thread(() =>
        {
            Thread.Sleep(30000);
            while (true)
            {
                if (App.Cfg.Updates)
                    try
                    {
                        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                        using (var w = new WebClient())
                        {
                            w.Headers[HttpRequestHeader.UserAgent] = "PC-Monitor";
                            string v = Parse(w.DownloadString("https://api.github.com/repos/odam-0/azizx-pc-monitor/releases/latest"), Mine);
                            if (v != "" && v != Newer) { Newer = v; found(); }
                        }
                    }
                    catch (WebException) { } // offline, or no release yet
                    catch (Exception e) { Log.Once("update", e); }
                Thread.Sleep(24 * 3600 * 1000);
            }
        }, 262144) { IsBackground = true }.Start();
    }
    // Through Explorer, so the browser does not inherit administrator rights.
    public static void Open() { try { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Page + "\""); } catch (Exception e) { Log.Once("open", e); } }
}

static class HotKey
{
    public static string Name(int k)
    {
        var key = (Keys)k; if (k == 0) return "yo'q";
        return ((key & Keys.Control) != 0 ? "Ctrl+" : "") + ((key & Keys.Shift) != 0 ? "Shift+" : "") + ((key & Keys.Alt) != 0 ? "Alt+" : "") + (key & Keys.KeyCode);
    }
    public static bool Register(IntPtr h, int id, int k)
    {
        if (k == 0) return true; var key = (Keys)k;
        return Native.RegisterHotKey(h, id, 0x4000u | ((key & Keys.Alt) != 0 ? 1u : 0) | ((key & Keys.Control) != 0 ? 2u : 0) | ((key & Keys.Shift) != 0 ? 4u : 0), (uint)(key & Keys.KeyCode));
    }
    // A plain letter would stop working everywhere else, so it needs Ctrl or Alt; function keys may stand alone.
    public static bool Fine(Keys k)
    {
        var c = k & Keys.KeyCode; if (c == Keys.ControlKey || c == Keys.ShiftKey || c == Keys.Menu || c == Keys.LWin || c == Keys.RWin || c == Keys.None) return false;
        return (k & (Keys.Control | Keys.Alt)) != 0 || c >= Keys.F1 && c <= Keys.F24;
    }
}

// A text box that takes the next key combination instead of text. Backspace clears it.
class KeyBox : TextBox
{
    public Action<int> Picked = k => { };
    public KeyBox() { ReadOnly = true; BackColor = Ui.Btn; ForeColor = Ui.Fg; BorderStyle = BorderStyle.FixedSingle; }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == Keys.Tab || k == (Keys.Tab | Keys.Shift) || k == Keys.Escape || k == (Keys.Alt | Keys.F4)) return base.ProcessCmdKey(ref m, k);
        if (k == Keys.Back || k == Keys.Delete) Picked(0); else if (HotKey.Fine(k)) Picked((int)k);
        return true;
    }
}

// The first start: three choices, everything else has a sensible default.
class WelcomeWindow : Form
{
    public WelcomeWindow(Overlay panel, bool startsWithWindows)
    {
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "PC Monitor"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; ShowIcon = false; StartPosition = FormStartPosition.CenterScreen;
        BackColor = Ui.Bg; ForeColor = Ui.Fg; Font = new Font("Segoe UI", 10); ClientSize = new Size(440, 400); TopMost = true;
        Action<Control, int, int, int, int> put = (c, x, y, w, h) => { c.SetBounds(x, y, w, h); Controls.Add(c); };
        put(new Label { Text = "PC Monitor tayyor", Font = new Font("Segoe UI Semibold", 15) }, 17, 14, 406, 32);
        put(new Label { Text = "Panel ekranning o'ng tepasida turadi. Qanday ko'rinsin?", ForeColor = Ui.Muted }, 20, 50, 400, 24);
        var names = new[] { "Oddiy: FPS, GPU, CPU, RAM, disk", "Minimal: bitta kichik qator, FPS, GPU, CPU", "Geymer: FPS, kadr grafigi, harorat, vatt", "To'liq: jadval, ko'proq ma'lumot" };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i; var r = new RadioButton { Text = names[i], Checked = i == 0 }; put(r, 20, 84 + i * 32, 400, 28);
            r.CheckedChanged += (s, e) => { if (!r.Checked) return; panel.Cfg = Settings.Preset(n, panel.Cfg); panel.Apply(); }; // shown at once behind this window
        }
        var report = new CheckBox { Text = "O'yin yopilganda hisobot chiqarsin", Checked = App.Cfg.Report }; put(report, 20, 226, 400, 26);
        var start = new CheckBox { Text = "Kompyuter yonganda o'zi ishga tushsin", Checked = startsWithWindows }; put(start, 20, 256, 400, 26);
        put(new Label { Text = "Sozlamalar: " + HotKey.Name(App.Cfg.KeySettings) + " yoki soat yonidagi belgi.", ForeColor = Ui.Muted }, 20, 294, 400, 24);
        var go = Ui.Button("Boshlash", Close); go.BackColor = Ui.On; put(go, 20, 342, 400, 38); AcceptButton = go;
        FormClosed += (s, e) => { App.Cfg.Report = report.Checked; App.Save(); panel.Cfg.Save(0); if (start.Checked != startsWithWindows) AutoStart.Set(start.Checked); };
    }
}
