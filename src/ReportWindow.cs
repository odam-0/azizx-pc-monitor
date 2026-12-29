using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Shown in the corner when a game is closed; it never takes the keyboard away.
class ReportWindow : Form
{
    readonly GameReport r; readonly bool quiet;
    static string N(float v, string unit, string f = "0") { return float.IsNaN(v) ? "\u2014" : v.ToString(f, CultureInfo.InvariantCulture) + unit; }
    static string Pair(float avg, float max, string unit) { return float.IsNaN(avg) ? "\u2014" : N(avg, unit) + L.F("  (eng yuqori {0})", N(max, unit)); }

    public static List<KeyValuePair<string, string>> Lines(GameReport r)
    {
        var l = new List<KeyValuePair<string, string>>(); Action<string, string> add = (k, v) => { if (!v.StartsWith("\u2014")) l.Add(new KeyValuePair<string, string>(L.T(k), v)); };
        Action part = () => { if (l.Count > 0 && l[l.Count - 1].Key != "") l.Add(new KeyValuePair<string, string>("", "")); }; // a line between groups
        add("O'yin ochiq turgan vaqt", Ui.Time(r.Seconds)); add("Shundan o'ynalgani", Ui.Time(r.Played)); part();
        add("O'rtacha FPS", N(r.Fps, "")); add("1% low FPS", N(r.Low1, "")); add("0.1% low FPS", N(r.Low01, "")); part();
        add("GPU harorati", Pair(r.GpuTemp, r.GpuTempMax, "\u00B0")); add("CPU harorati", Pair(r.CpuTemp, r.CpuTempMax, "\u00B0")); part();
        add("GPU yuklamasi", N(r.Gpu, "%")); add("CPU yuklamasi", N(r.Cpu, "%"));
        add("Eng ko'p RAM", N(r.Ram, " GB", "0.0")); add("Eng ko'p VRAM", N(r.Vram, " GB", "0.0")); part();
        add("CPU va GPU quvvati", N(r.Watts, " W")); add("Sarflangan tok", N(r.Kwh, L.T(" kVt\u00B7soat"), "0.00"));
        if (l[l.Count - 1].Key == "") l.RemoveAt(l.Count - 1);
        return l;
    }

    public ReportWindow(GameReport report, bool atCorner, Action<string> notGame, Action history)
    {
        r = report; quiet = atCorner; var lines = Lines(r);
        Ui.Frame(this); Text = L.T("O'yin hisoboti"); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; ClientSize = new Size(440, 82 + lines.Sum(l => High(l)) + 64);
        StartPosition = atCorner ? FormStartPosition.Manual : FormStartPosition.CenterScreen;
        var name = new Note { Text = r.Game, Font = Fit.F("Segoe UI Semibold", 15), AutoEllipsis = true, UseMnemonic = false }; name.SetBounds(20, 12, 400, 32); Controls.Add(name);
        var when = new Note { Text = r.Start, ForeColor = Ui.Muted, Font = Fit.F("Segoe UI", 9) }; when.SetBounds(20, 46, 400, 20); Controls.Add(when);
        int y = 78, x = 20;
        foreach (var l in lines)
        {
            if (l.Key == "") { var p = new Panel { BackColor = Ui.Mix(Ui.Bg, Ui.Fg, 0.12f) }; p.SetBounds(20, y + 5, 400, 1); Controls.Add(p); y += High(l); continue; }
            var k = new Note { Text = l.Key, ForeColor = Ui.Muted, TextAlign = ContentAlignment.MiddleLeft }; k.SetBounds(20, y, 196, High(l)); Controls.Add(k);
            var v = new Note { Text = l.Value, TextAlign = ContentAlignment.MiddleRight }; v.SetBounds(220, y, 200, High(l)); Controls.Add(v); y += High(l);
        }
        y += 14;
        Action<string, int, Action> button = (t, w, a) => { var b = Ui.Button(t, a); b.SetBounds(x, y, w, 34); Controls.Add(b); x += w + 8; };
        button("Yopish", 94, Close); button("Nusxa olish", 104, Copy);
        if (history != null) button("Tarix", 84, history);
        if (notGame != null) button("O'yin emas", 94, () => { notGame(r.Exe); Close(); });
    }
    static int High(KeyValuePair<string, string> line) { return line.Key == "" ? 11 : 24; }
    void Copy()
    {
        var s = new StringBuilder(r.Game + " (" + r.Start + ")" + Environment.NewLine);
        foreach (var l in Lines(r)) if (l.Key != "") s.AppendLine(l.Key + ": " + l.Value);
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
        Ui.Frame(this); Text = L.T("O'yinlar tarixi"); ClientSize = new Size(780, 460); MinimumSize = new Size((int)(620 * Fit.K), (int)(300 * Fit.K)); StartPosition = FormStartPosition.CenterScreen; Padding = new Padding(20, 0, 20, 20);
        var all = GameReport.History();
        var hint = new Note { Dock = DockStyle.Top, Height = 32, Font = Fit.F("Segoe UI", 9), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Ui.Muted, Text = all.Count == 0 ? L.T("Hali o'yin yo'q. O'yin yopilgach shu yerda ko'rinadi.") : L.F("{0} ta o'yin, jami {1}. To'liq ko'rish uchun ikki marta bosing.", all.Count, Ui.Time(all.Sum(r => r.Played))) };
        var tall = new ImageList { ImageSize = new Size(1, (int)(30 * Fit.K)) }; Disposed += (s, e) => tall.Dispose(); // the empty picture sets the height of a row
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None, BackColor = Ui.Bg, ForeColor = Ui.Fg, MultiSelect = false, OwnerDraw = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, SmallImageList = tall };
        foreach (var c in new[] { "O'yin|220", "Qachon|140", "O'ynalgan|140", "FPS|60", "1% low|66", "GPU|56", "CPU|56" }) list.Columns.Add(L.T(c.Split('|')[0]), (int)(int.Parse(c.Split('|')[1]) * Fit.K), list.Columns.Count > 2 ? HorizontalAlignment.Right : HorizontalAlignment.Left);
        list.ClientSizeChanged += (s, e) => { int rest = list.ClientSize.Width; for (int i = 1; i < list.Columns.Count; i++) rest -= list.Columns[i].Width; if (rest > 80 * Fit.K && rest != list.Columns[0].Width) list.Columns[0].Width = rest; };
        Action<Graphics, string, Rectangle, int, Color> write = (g, t, r, col, color) => { int m = (int)(6 * Fit.K); r.X += m; r.Width -= 2 * m; TextRenderer.DrawText(g, t, Fit.Choose(col == 0 ? "" : t, list.Font, r.Size, false), r, color, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | (col > 2 ? TextFormatFlags.Right : 0)); };
        Action<Graphics, Rectangle> line = (g, r) => { using (var pen = new Pen(Ui.Mix(Ui.Bg, Ui.Fg, 0.12f))) g.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1); };
        list.DrawColumnHeader += (s, e) => { using (var b = new SolidBrush(Ui.Bg)) e.Graphics.FillRectangle(b, e.Bounds); line(e.Graphics, e.Bounds); write(e.Graphics, e.Header.Text, e.Bounds, e.ColumnIndex, Ui.Muted); };
        list.DrawSubItem += (s, e) => { using (var b = new SolidBrush(e.Item.Selected ? Ui.Btn : Ui.Bg)) e.Graphics.FillRectangle(b, e.Bounds); line(e.Graphics, e.Bounds); write(e.Graphics, e.SubItem.Text, e.Bounds, e.ColumnIndex, Ui.Fg); };
        Func<float, string, string> n = (v, u) => float.IsNaN(v) ? "\u2014" : v.ToString("0", CultureInfo.InvariantCulture) + u;
        foreach (var r in all) list.Items.Add(new ListViewItem(new[] { r.Game, r.Start, Ui.Time(r.Played), n(r.Fps, ""), n(r.Low1, ""), n(r.GpuTemp, "\u00B0"), n(r.CpuTemp, "\u00B0") }) { Tag = r });
        Action open = () => { if (list.SelectedItems.Count == 1) new ReportWindow((GameReport)list.SelectedItems[0].Tag, false, null, null).Show(this); };
        list.DoubleClick += (s, e) => open(); list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) open(); };
        // the dark scroll bar brings lines between the columns with it, so it is only used when there is something to scroll
        bool dark = Ui.Dark, scrolls = false; Action bar = () => { bool now = dark && (all.Count + 1) * tall.ImageSize.Height > list.Height; if (now == scrolls || !list.IsHandleCreated) return; scrolls = now; Ui.DarkScroll(list, now); };
        list.HandleCreated += (s, e) => { scrolls = false; bar(); }; list.SizeChanged += (s, e) => bar(); Controls.Add(list); Controls.Add(hint);
    }
}
