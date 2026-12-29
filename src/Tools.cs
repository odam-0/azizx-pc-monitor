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

[assembly: AssemblyTitle("Azizx PC Monitor")]
[assembly: AssemblyProduct("Azizx PC Monitor")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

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
            string head = L.T("Vaqt") + "," + string.Join(",", names.Select(Quote));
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
    public static void Open() { Open(Page); }
    public static void Open(string page) { try { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + page + "\""); } catch (Exception e) { Log.Once("open", e); } }
}

static class HotKey
{
    public static string Name(int k)
    {
        var key = (Keys)k; if (k == 0) return L.T("yo'q");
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
    public KeyBox() { ReadOnly = true; }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == Keys.Tab || k == (Keys.Tab | Keys.Shift) || k == Keys.Escape || k == (Keys.Alt | Keys.F4)) return base.ProcessCmdKey(ref m, k);
        if (k == Keys.Back || k == Keys.Delete) Picked(0); else if (HotKey.Fine(k)) Picked((int)k);
        return true;
    }
}

// The first start: "use the recommended settings?". Yes is one click, No shows the choices.
class WelcomeWindow : Form
{
    readonly Overlay panel; readonly bool startsWithWindows; Switch report, start;
    void Put(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); Controls.Add(c); }

    public WelcomeWindow(Overlay o, bool auto)
    {
        panel = o; startsWithWindows = auto;
        Ui.Frame(this); Text = "Azizx PC Monitor"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(440, 226); TopMost = true;
        Put(new Note { Text = L.T("Tavsiya etilgan sozlamalarni qo'yaymi?"), Font = Fit.F("Segoe UI Semibold", 15) }, 20, 16, 400, 32);
        Put(new Note { Text = L.T("O'ng tepada bitta qator: RAM, FPS, video xotira, vatt va internet tezligi. Istalgan payt o'zgartirsa bo'ladi."), ForeColor = Ui.Muted }, 20, 56, 400, 64);
        var yes = Ui.Button("Ha, qo'y", () => { panel.Cfg = Settings.Recommended(); panel.Apply(); Close(); }); yes.BackColor = Ui.On; Put(yes, 20, 166, 195, 40); AcceptButton = yes;
        Put(Ui.Button("Yo'q, o'zim tanlayman", Choose), 225, 166, 195, 40);
        Put(new Note { Text = L.F("Sozlamalar: {0} yoki soat yonidagi belgi.", HotKey.Name(App.Cfg.KeySettings)), ForeColor = Ui.Muted, Font = Fit.F("Segoe UI", 9) }, 20, 128, 400, 22);
        FormClosed += (s, e) =>
        {
            if (report != null) App.Cfg.Report = report.Checked;
            App.Save(); panel.Cfg.Save(0); if (start != null && start.Checked != startsWithWindows) AutoStart.Set(start.Checked);
        };
    }
    public void Choose()
    {
        SuspendLayout(); float k = Fit.K; // the window itself has already grown
        while (Controls.Count > 0) Controls[0].Dispose();
        var page = new Panel { BackColor = BackColor }; page.SetBounds(0, 0, 440, 400); Action<Control, int, int, int, int> put = (c, x, y, w, h) => { c.SetBounds(x, y, w, h); page.Controls.Add(c); };
        put(new Note { Text = L.T("Azizx PC Monitor tayyor"), Font = Fit.F("Segoe UI Semibold", 15) }, 20, 14, 400, 32);
        put(new Note { Text = L.T("Panel ekranning o'ng tepasida turadi. Qanday ko'rinsin?"), ForeColor = Ui.Muted }, 20, 50, 400, 24);
        var names = new[] { "Oddiy: FPS, GPU, CPU, RAM, disk", "Minimal: bitta kichik qator, FPS, GPU, CPU", "Geymer: FPS, kadr grafigi, harorat, vatt", "To'liq: jadval, ko'proq ma'lumot" };
        int look = 0; var all = names.Select(n => new Option { Look = Option.Kind.Radio, Text = L.T(n) }).ToArray(); var group = new Panel { BackColor = BackColor }; group.SetBounds(20, 82, 400, 128); page.Controls.Add(group);
        for (int i = 0; i < all.Length; i++) { all[i].SetBounds(0, i * 32, 400, 30); group.Controls.Add(all[i]); }
        Option.Group(all, () => look, n => { look = n; Show(n); });
        report = new Switch { Text = L.T("O'yin yopilganda hisobot chiqarsin"), Checked = App.Cfg.Report }; put(report, 20, 226, 400, 26);
        start = new Switch { Text = L.T("Kompyuter yonganda o'zi ishga tushsin"), Checked = startsWithWindows }; put(start, 20, 256, 400, 26);
        put(new Note { Text = L.F("Sozlamalar: {0} yoki soat yonidagi belgi.", HotKey.Name(App.Cfg.KeySettings)), ForeColor = Ui.Muted }, 20, 294, 400, 24);
        var go = Ui.Button("Boshlash", Close); go.BackColor = Ui.On; put(go, 20, 342, 400, 38); AcceptButton = go;
        ClientSize = new Size((int)(440 * k), (int)(400 * k)); if (k != 1) page.Scale(new SizeF(k, k)); Controls.Add(page); ResumeLayout(); Show(0);
    }
    void Show(int n) { panel.Cfg = Settings.Preset(n, new Settings()); panel.Apply(); } // seen at once behind this window
}
