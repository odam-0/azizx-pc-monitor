using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Shared look of all windows: colours that follow Windows, rounded buttons, switches and sliders.
static class Ui
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);

    public static bool Dark = true;
    static Color C(int dark, int light) { return Color.FromArgb(255, Color.FromArgb(Dark ? dark : light)); }
    public static Color Bg { get { return C(0x1B1E24, 0xF7F8FA); } }
    public static Color Side { get { return C(0x15171C, 0xECEEF2); } }
    public static Color Fg { get { return C(0xECEFF3, 0x1A1D22); } }
    public static Color Muted { get { return C(0xA3ACB8, 0x565F6B); } }
    public static Color Btn { get { return C(0x2C313A, 0xDFE3E9); } }
    public static Color Off { get { return C(0x7A8491, 0x7B8592); } }
    public static Color On { get { return C(0x1F6FD0, 0x1F6FD0); } }
    public static Color Accent { get { return C(0x5AA9FF, 0x1F6FD0); } }

    // 0 like Windows, 1 dark, 2 light
    public static void Look(int theme)
    {
        Dark = theme == 1;
        if (theme != 0) return;
        try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) Dark = k == null || Convert.ToInt32(k.GetValue("AppsUseLightTheme", 0)) == 0; }
        catch (Exception e) { Dark = true; Log.Once("theme", e); }
    }
    public static Icon Icon(int size)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) return s == null ? SystemIcons.Application : new Icon(s, size, size);
    }
    public static void Frame(Form f)
    {
        Look(App.Cfg.Theme);
        Fit.Grow(f); f.BackColor = Bg; f.ForeColor = Fg; f.Font = Fit.F("Segoe UI", 10); f.Icon = Icon(32);
        int dark = Dark ? 1 : 0; f.HandleCreated += (s, e) => DwmSetWindowAttribute(f.Handle, 20, ref dark, 4);
    }
    public static void DarkScroll(Control c) { bool dark = Dark; c.HandleCreated += (s, e) => { if (dark) SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }; }
    public static Button Button(string name, Action a) { var b = new RoundButton { Text = L.T(name), BackColor = Btn, ForeColor = Fg }; b.Click += (s, e) => a(); return b; }
    public static string Time(int sec)
    {
        int h = sec / 3600, m = sec / 60 % 60;
        return h > 0 ? L.F("{0} soat {1} daqiqa", h, m) : m > 0 ? L.F("{0} daqiqa {1} soniya", m, sec % 60) : L.F("{0} soniya", sec);
    }
    public static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    public static GraphicsPath Round(RectangleF r, float d)
    {
        var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }
    public static void Fill(Graphics g, Color c, RectangleF r, float d) { using (var p = Round(r, d)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    public static void Ring(Graphics g, RectangleF r, float d, float k) { using (var p = Round(r, d)) using (var pen = new Pen(Accent, 1.5f * k)) g.DrawPath(pen, p); }
}

class RoundButton : Button
{
    public bool Nav, Picked; bool over, down;           // Nav = an entry of the list on the left
    public RoundButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 1, Width - 3, Height - 3); bool plain = Nav && !Picked;
        Color fill = Nav ? Ui.Btn : BackColor; if (!Enabled) fill = Ui.Mix(fill, Ui.Bg, 0.5f); else if (over && !plain) fill = Ui.Mix(fill, Ui.Fg, down ? 0.16f : 0.08f); else if (over) fill = Ui.Mix(Ui.Side, Ui.Btn, 0.6f);
        if (!plain || over) Ui.Fill(g, fill, r, 10 * k);
        if (Nav && Picked) Ui.Fill(g, Ui.Accent, new RectangleF(1, Height / 2f - 8 * k, 3 * k, 16 * k), 3 * k);
        if (Focused && ShowFocusCues) Ui.Ring(g, r, 10 * k, k);
        var t = ClientRectangle; if (Nav) { t.X += (int)(14 * k); t.Width -= (int)(14 * k); }
        TextRenderer.DrawText(g, Text, Fit.Choose(Text, Font, new Size(t.Width - (int)((Nav ? 4 : 10) * k), t.Height), false), t, !Enabled ? Ui.Muted : BackColor == Ui.On && !Nav ? Color.White : ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | (Nav ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
    }
}

// A label whose text gets smaller instead of being cut off; a tall one may use several lines.
class Note : Label
{
    public Note() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); UseMnemonic = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        float k = Fit.K; bool wrap = Height > 34 * k; e.Graphics.Clear(Parent == null ? Ui.Bg : Parent.BackColor);
        var f = Fit.Choose(AutoEllipsis ? "" : Text, Font, Size, wrap);
        var how = TextFormatFlags.NoPrefix | (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.EndEllipsis) | (TextAlign == ContentAlignment.TopRight ? TextFormatFlags.Right : 0) | (TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.VerticalCenter : 0);
        TextRenderer.DrawText(e.Graphics, Text, f, ClientRectangle, ForeColor, how);
    }
}

class Switch : CheckBox
{
    public Switch() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K, h = 18 * k, w = 34 * k, y = (Height - h) / 2; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, y, w, h - 1); float d = Checked ? 12 * k : 10 * k, x = Checked ? r.Right - d - 3 * k : r.X + 4 * k;
        if (Checked) Ui.Fill(g, Ui.On, r, h); else using (var p = Ui.Round(r, h)) using (var pen = new Pen(Ui.Off, 1.3f * k)) g.DrawPath(pen, p);
        using (var b = new SolidBrush(Checked ? Color.White : Ui.Off)) g.FillEllipse(b, x, r.Y + (r.Height - d) / 2, d, d);
        if (Focused && ShowFocusCues) Ui.Ring(g, new RectangleF(r.X, r.Y, r.Width, r.Height), h, k);
        TextRenderer.DrawText(g, Text, Fit.Choose(Text, Font, new Size(Width - (int)(42 * k), Height), false), new Rectangle((int)(42 * k), 0, Width - (int)(42 * k), Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// The normal Windows slider (mouse, keys and screen readers keep working), only drawn differently.
class Slide : TrackBar
{
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, ref Box r);
    public Slide() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnValueChanged(EventArgs e) { base.OnValueChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var t = new Box(); SendMessage(Handle, 0x419, IntPtr.Zero, ref t); // TBM_GETTHUMBRECT
        float x = (t.L + t.R) / 2f, y = (t.T + t.B) / 2f, d = 16 * k, a = 8 * k, b = Width - 8 * k;
        Ui.Fill(g, Ui.Btn, new RectangleF(a, y - 2 * k, b - a, 4 * k), 4 * k); if (x - a > 4 * k) Ui.Fill(g, Ui.Accent, new RectangleF(a, y - 2 * k, x - a, 4 * k), 4 * k);
        using (var s = new SolidBrush(Ui.Accent)) g.FillEllipse(s, x - d / 2, y - d / 2, d, d);
        float n = Focused ? 8 * k : 6 * k; using (var s = new SolidBrush(Ui.Bg)) g.FillEllipse(s, x - n / 2, y - n / 2, n, n);
    }
}

// A closed list to choose from, drawn in the colours of the window.
class Drop : ComboBox
{
    public Drop()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; FlatStyle = FlatStyle.Flat; BackColor = Ui.Btn; ForeColor = Ui.Fg; ItemHeight = (int)(22 * Fit.K);
    }
    protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 1, Width - 3, Height - 3); Ui.Fill(g, Enabled ? Ui.Btn : Ui.Mix(Ui.Btn, Ui.Bg, 0.5f), r, 10 * k);
        if (Focused && ShowFocusCues) Ui.Ring(g, r, 10 * k, k);
        string text = SelectedItem == null ? "" : GetItemText(SelectedItem); TextRenderer.DrawText(g, text, Fit.Choose(text, Font, new Size(Width - (int)(34 * k), Height), false), new Rectangle((int)(8 * k), 0, Width - (int)(34 * k), Height), Enabled ? Ui.Fg : Ui.Muted, Flags);
        float x = Width - 16 * k, y = Height / 2f - 1.5f * k; using (var pen = new Pen(Ui.Muted, 1.5f * k)) g.DrawLines(pen, new[] { new PointF(x - 4 * k, y), new PointF(x, y + 4 * k), new PointF(x + 4 * k, y) });
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return; bool on = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(on ? Ui.On : Ui.Btn)) e.Graphics.FillRectangle(b, e.Bounds);
        var t = e.Bounds; t.X += 6; t.Width -= 6; string text = GetItemText(Items[e.Index]); TextRenderer.DrawText(e.Graphics, text, Fit.Choose(text, Font, t.Size, false), t, on ? Color.White : Ui.Fg, Flags);
    }
}
