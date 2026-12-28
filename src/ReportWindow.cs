using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Shared look of the small windows.
static class Ui
{
    public static readonly Color Bg = Color.FromArgb(0x1B, 0x1E, 0x24), Fg = Color.FromArgb(0xEC, 0xEF, 0xF3), Muted = Color.FromArgb(0xA3, 0xAC, 0xB8), Btn = Color.FromArgb(0x2C, 0x31, 0x3A), On = Color.FromArgb(0x1F, 0x5F, 0xA8);
    public static Button Button(string name, Action a)
    {
        var b = new Button { Text = name, FlatStyle = FlatStyle.Flat, BackColor = Btn, ForeColor = Fg };
        b.FlatAppearance.BorderSize = 0; b.Click += (s, e) => a();
        return b;
    }
    public static string Time(int sec)
    {
        int h = sec / 3600, m = sec / 60 % 60;
        return h > 0 ? h + " soat " + m + " daqiqa" : m > 0 ? m + " daqiqa " + sec % 60 + " soniya" : sec + " soniya";
    }
}

// Shown in the corner when a game is closed; it never takes the keyboard away.
class ReportWindow : Form
{
    readonly GameReport r; readonly bool quiet;
    static string N(float v, string unit, string f = "0") { return float.IsNaN(v) ? "\u2014" : v.ToString(f, CultureInfo.InvariantCulture) + unit; }
    static string Pair(float avg, float max, string unit) { return float.IsNaN(avg) ? "\u2014" : N(avg, unit) + "  (eng yuqori " + N(max, unit) + ")"; }

    public static List<KeyValuePair<string, string>> Lines(GameReport r)
    {
        var l = new List<KeyValuePair<string, string>>(); Action<string, string> add = (k, v) => { if (!v.StartsWith("\u2014")) l.Add(new KeyValuePair<string, string>(k, v)); };
        add("O'yin ochiq turgan vaqt", Ui.Time(r.Seconds)); add("Shundan o'ynalgani", Ui.Time(r.Played));
        add("O'rtacha FPS", N(r.Fps, "")); add("1% low FPS", N(r.Low1, "")); add("0.1% low FPS", N(r.Low01, ""));
        add("GPU harorati", Pair(r.GpuTemp, r.GpuTempMax, "\u00B0")); add("CPU harorati", Pair(r.CpuTemp, r.CpuTempMax, "\u00B0"));
        add("GPU yuklamasi", N(r.Gpu, "%")); add("CPU yuklamasi", N(r.Cpu, "%"));
        add("Eng ko'p RAM", N(r.Ram, " GB", "0.0")); add("Eng ko'p VRAM", N(r.Vram, " GB", "0.0"));
        add("CPU va GPU quvvati", N(r.Watts, " W")); add("Sarflangan tok", N(r.Kwh, " kVt\u00B7soat", "0.00"));
        return l;
    }

    public ReportWindow(GameReport report, bool atCorner, Action<string> notGame, Action history)
    {
        r = report; quiet = atCorner; var lines = Lines(r);
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "O'yin hisoboti"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; ShowIcon = false;
        BackColor = Ui.Bg; ForeColor = Ui.Fg; Font = new Font("Segoe UI", 10); ClientSize = new Size(440, 88 + lines.Count * 26 + 60);
        StartPosition = atCorner ? FormStartPosition.Manual : FormStartPosition.CenterScreen;
        var name = new Label { Text = r.Game, Font = new Font("Segoe UI Semibold", 15), AutoEllipsis = true, UseMnemonic = false }; name.SetBounds(17, 12, 406, 32); Controls.Add(name);
        var when = new Label { Text = r.Start, ForeColor = Ui.Muted, Font = new Font("Segoe UI", 9) }; when.SetBounds(20, 46, 400, 20); Controls.Add(when);
        for (int i = 0; i < lines.Count; i++)
        {
            var k = new Label { Text = lines[i].Key, ForeColor = Ui.Muted }; k.SetBounds(20, 78 + i * 26, 190, 24); Controls.Add(k);
            var v = new Label { Text = lines[i].Value, TextAlign = ContentAlignment.TopRight }; v.SetBounds(200, 78 + i * 26, 220, 24); Controls.Add(v);
        }
        int y = 78 + lines.Count * 26 + 14, x = 20;
        Action<string, int, Action> button = (t, w, a) => { var b = Ui.Button(t, a); b.SetBounds(x, y, w, 34); Controls.Add(b); x += w + 8; };
        button("Yopish", 94, Close); button("Nusxa olish", 104, Copy);
        if (history != null) button("Tarix", 84, history);
        if (notGame != null) button("O'yin emas", 94, () => { notGame(r.Exe); Close(); });
    }
    void Copy()
    {
        var s = new StringBuilder(r.Game + " (" + r.Start + ")" + Environment.NewLine);
        foreach (var l in Lines(r)) s.AppendLine(l.Key + ": " + l.Value);
        try { Clipboard.SetText(s.ToString()); } catch (System.Runtime.InteropServices.ExternalException) { } // another program holds the clipboard
    }
    protected override bool ShowWithoutActivation { get { return quiet; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; if (quiet) p.ExStyle |= 0x8; return p; } }
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e); if (!quiet) return;
        var a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Right - Width - 16, a.Bottom - Height - 16);
    }
}

class HistoryWindow : Form
{
    public HistoryWindow()
    {
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "O'yinlar tarixi"; ClientSize = new Size(760, 440); StartPosition = FormStartPosition.CenterScreen; ShowIcon = false; BackColor = Ui.Bg; ForeColor = Ui.Fg; Font = new Font("Segoe UI", 10); MinimizeBox = false;
        var all = GameReport.History();
        var hint = new Label { Dock = DockStyle.Top, Height = 34, Padding = new Padding(12, 8, 0, 0), ForeColor = Ui.Muted, Text = all.Count == 0 ? "Hali o'yin yo'q. O'yin yopilgach shu yerda ko'rinadi." : all.Count + " ta o'yin, jami " + Ui.Time(all.Sum(r => r.Played)) + ". To'liq ko'rish uchun ikki marta bosing." };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, BackColor = Ui.Btn, ForeColor = Ui.Fg, MultiSelect = false };
        foreach (var c in new[] { "O'yin|220", "Qachon|130", "O'ynalgan|150", "FPS|60", "1% low|60", "GPU|60", "CPU|60" }) list.Columns.Add(c.Split('|')[0], int.Parse(c.Split('|')[1]));
        Func<float, string, string> n = (v, u) => float.IsNaN(v) ? "\u2014" : v.ToString("0", CultureInfo.InvariantCulture) + u;
        foreach (var r in all) list.Items.Add(new ListViewItem(new[] { r.Game, r.Start, Ui.Time(r.Played), n(r.Fps, ""), n(r.Low1, ""), n(r.GpuTemp, "\u00B0"), n(r.CpuTemp, "\u00B0") }) { Tag = r });
        Action open = () => { if (list.SelectedItems.Count == 1) new ReportWindow((GameReport)list.SelectedItems[0].Tag, false, null, null).Show(this); };
        list.DoubleClick += (s, e) => open(); list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) open(); };
        Controls.Add(list); Controls.Add(hint);
    }
}
