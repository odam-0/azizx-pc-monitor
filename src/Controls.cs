using System;
using System.Collections.Generic;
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
    public static Color Bad { get { return C(0xFF7B72, 0xC42B1C); } }
    public static Color Dim { get { return Mix(Muted, Bg, 0.4f); } } // text of something switched off
    public static Color Edge { get { return Mix(Bg, Fg, 0.22f); } }  // hairlines, and the border around a colour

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
    public static void DarkScroll(Control c) { bool dark = Dark; c.HandleCreated += (s, e) => DarkScroll(c, dark); }
    public static void DarkScroll(Control c, bool on) { SetWindowTheme(c.Handle, on ? "DarkMode_Explorer" : null, null); }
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
    public static void Ring(Graphics g, RectangleF r, float d, float k) { Line(g, Accent, r, d, 1.5f * k); }
    public static void Line(Graphics g, Color c, RectangleF r, float d, float width) { using (var p = Round(r, d)) using (var pen = new Pen(c, width)) g.DrawPath(pen, p); }
}

class RoundButton : Button
{
    public bool Nav, Picked; protected bool over, down; // Nav = an entry of the list on the left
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
        TextRenderer.DrawText(g, Text, Fit.Choose(Text, Font, new Size(t.Width - (int)((Nav ? 4 : 10) * k), t.Height), false), t, !Enabled ? Ui.Dim : BackColor == Ui.On && !Nav ? Color.White : ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | (Nav ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
    }
}

// One of several choices that exclude each other. A group is one stop for Tab, the arrow keys move inside it.
class Option : RoundButton
{
    public enum Kind { Part, Radio, Spot }              // a part of a bar, a line of a list, a place on the screen
    public Kind Look; public ContentAlignment Place;
    class Spoken : ButtonBaseAccessibleObject
    {
        readonly Option o; public Spoken(Option b) : base(b) { o = b; }
        public override AccessibleRole Role { get { return AccessibleRole.RadioButton; } }
        public override AccessibleStates State { get { return base.State | (o.Picked ? AccessibleStates.Checked : 0); } }
    }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }
    // Returns what has to be called when the choice was changed somewhere else; -1 = none of them.
    public static Action Group(IList<Option> all, Func<int> get, Action<int> set)
    {
        Action show = () => { int now = get(); for (int i = 0; i < all.Count; i++) { all[i].Picked = i == now; all[i].TabStop = i == Math.Max(now, 0); all[i].Invalidate(); } };
        for (int i = 0; i < all.Count; i++) { int n = i; all[i].Click += (s, e) => { set(n); show(); }; }
        show(); return show;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; bool cue = Focused && ShowFocusCues;
        if (Look == Kind.Part)
        {
            var r = new RectangleF(1, 0, Width - 3, Height - 1);
            if (Picked) Ui.Fill(g, Ui.Dark ? Ui.Mix(Ui.Btn, Ui.Fg, 0.14f) : Color.White, r, 7 * k); else if (over) Ui.Fill(g, Ui.Mix(Ui.Btn, Ui.Fg, down ? 0.1f : 0.06f), r, 7 * k);
            if (Picked) Ui.Fill(g, Ui.Accent, new RectangleF(Width / 2f - 9 * k, r.Bottom - 3 * k, 18 * k, 3 * k), 3 * k);
            if (cue) Ui.Ring(g, new RectangleF(1, 1, Width - 3, Height - 3), 7 * k, k);
            var f = Parent.Controls.OfType<Option>().Select(o => Fit.Choose(o.Text, Font, new Size(Width - (int)(4 * k), Height), false)).OrderBy(o => o.Size).First(); // the same size in all parts
            TextRenderer.DrawText(g, Text, f, ClientRectangle, Picked ? Ui.Fg : Ui.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }
        else if (Look == Kind.Radio)
        {
            float d = 18 * k, y = (Height - d) / 2; var r = new RectangleF(1, y, d, d); int x = (int)(28 * k);
            using (var b = new SolidBrush(Picked ? Ui.On : over ? Ui.Btn : BackColor)) if (Picked || over) g.FillEllipse(b, r);
            if (Picked) { float n = (over ? 9 : 7) * k; using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, r.X + (d - n) / 2, y + (d - n) / 2, n, n); }
            else using (var pen = new Pen(Ui.Off, 1.3f * k)) g.DrawEllipse(pen, r);
            if (cue) Ui.Ring(g, new RectangleF(x - 4 * k, 1, Width - x + 3 * k, Height - 3), 8 * k, k);
            TextRenderer.DrawText(g, Text, Fit.Choose(Text, Font, new Size(Width - x, Height), false), new Rectangle(x, 0, Width - x, Height), Ui.Fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
        else
        {
            int a = (int)Place; bool left = (a & 0x111) != 0, right = (a & 0x444) != 0, top = (a & 0x7) != 0, low = (a & 0x700) != 0;
            float w = 46 * k, h = 18 * k, m = 9 * k; var r = new RectangleF(left ? m : right ? Width - w - m : (Width - w) / 2, top ? m : low ? Height - h - m : (Height - h) / 2, w, h);
            Ui.Fill(g, Picked ? Ui.Accent : Ui.Mix(Ui.Btn, Ui.Fg, down ? 0.4f : over ? 0.3f : 0.14f), r, 6 * k);
            if (cue) Ui.Ring(g, new RectangleF(r.X - 3 * k, r.Y - 3 * k, r.Width + 6 * k, r.Height + 6 * k), 9 * k, k);
        }
    }
}

// A filled area with rounded corners around a text box, a list or a group of choices.
class Box : Panel
{
    readonly Control inside; bool bad;
    public bool Bad { get { return bad; } set { if (bad == value) return; bad = value; Invalidate(); } }
    public Box(Control c = null)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Ui.Btn; inside = c; if (c == null) return;
        Controls.Add(c); c.GotFocus += (s, e) => Invalidate(); c.LostFocus += (s, e) => Invalidate(); var t = c as TextBox; if (t != null) { t.BorderStyle = BorderStyle.None; t.BackColor = Ui.Btn; t.ForeColor = Ui.Fg; Cursor = Cursors.IBeam; }
    }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (inside != null) inside.Focus(); }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (inside == null) return; int m = (int)(3 * Fit.K), x = (int)(9 * Fit.K); var t = inside as TextBox;
        if (t == null) inside.SetBounds(m, m, Width - 2 * m, Height - 2 * m); else t.SetBounds(x, (Height - t.PreferredHeight) / 2, Width - 2 * x, t.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 1, Width - 3, Height - 3); Ui.Fill(g, BackColor, r, 10 * k);
        if (bad) Ui.Line(g, Ui.Bad, r, 10 * k, 1.5f * k); else if (inside is TextBox && inside.Focused) Ui.Ring(g, r, 10 * k, k);
    }
}

// The list of rows: the box ticks, the text only selects, so a row can be moved without unticking it.
class RowList : CheckedListBox
{
    public Func<object, bool> Faint = o => false;
    public RowList() { BackColor = Ui.Btn; ForeColor = Ui.Fg; BorderStyle = BorderStyle.None; IntegralHeight = false; Ui.DarkScroll(this); }
    public override int ItemHeight { get { return (int)(26 * Fit.K); } set { } }
    protected override void OnMouseDown(MouseEventArgs e) { CheckOnClick = e.X < 30 * Fit.K; base.OnMouseDown(e); }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return; var g = e.Graphics; float k = Fit.K; bool on = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(Ui.Btn)) g.FillRectangle(b, e.Bounds); g.SmoothingMode = SmoothingMode.AntiAlias;
        if (on) Ui.Fill(g, Ui.Mix(Ui.Btn, Ui.Fg, 0.1f), new RectangleF(e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 2 * k, e.Bounds.Height - 1), 8 * k);
        var c = new RectangleF(e.Bounds.X + 7 * k, e.Bounds.Y + (e.Bounds.Height - 16 * k) / 2, 16 * k, 16 * k);
        if (GetItemChecked(e.Index))
        {
            Ui.Fill(g, Ui.On, c, 6 * k);
            using (var pen = new Pen(Color.White, 1.6f * k)) g.DrawLines(pen, new[] { new PointF(c.X + 4 * k, c.Y + 8.2f * k), new PointF(c.X + 7 * k, c.Y + 11 * k), new PointF(c.X + 12 * k, c.Y + 5.2f * k) });
        }
        else Ui.Line(g, Ui.Off, c, 6 * k, 1.2f * k);
        var t = e.Bounds; t.X += (int)(31 * k); t.Width -= (int)(35 * k); string text = GetItemText(Items[e.Index]);
        TextRenderer.DrawText(g, text, Fit.Choose(text, Font, t.Size, false), t, Faint(Items[e.Index]) ? Ui.Muted : Ui.Fg, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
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
        var how = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.EndEllipsis) | (TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.MiddleRight ? TextFormatFlags.Right : 0) | (TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.MiddleRight ? TextFormatFlags.VerticalCenter : 0);
        TextRenderer.DrawText(e.Graphics, Text, f, ClientRectangle, ForeColor, how);
    }
}

class Switch : CheckBox
{
    public Switch() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    bool over;
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K, h = 18 * k, w = 34 * k, y = (Height - h) / 2; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, y, w, h - 1); float d = (Checked ? 12 : 10) * k + (over ? 2 * k : 0), x = Checked ? r.Right - d - (over ? 2 : 3) * k : r.X + (over ? 3 : 4) * k;
        if (Checked) Ui.Fill(g, Ui.On, r, h); else using (var p = Ui.Round(r, h)) using (var pen = new Pen(Ui.Off, 1.3f * k)) g.DrawPath(pen, p);
        using (var b = new SolidBrush(Checked ? Color.White : Ui.Off)) g.FillEllipse(b, x, r.Y + (r.Height - d) / 2, d, d);
        if (Focused && ShowFocusCues) Ui.Ring(g, new RectangleF(r.X, r.Y, r.Width, r.Height), h, k);
        TextRenderer.DrawText(g, Text, Fit.Choose(Text, Font, new Size(Width - (int)(42 * k), Height), false), new Rectangle((int)(42 * k), 0, Width - (int)(42 * k), Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// The normal Windows slider (keys and screen readers keep working), drawn differently; a click goes to that place at once.
class Slide : TrackBar
{
    public Slide() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    bool over;
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnValueChanged(EventArgs e) { base.OnValueChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void WndProc(ref Message m)
    {
        bool press = m.Msg == 0x201 || m.Msg == 0x203; if (!press && (!Capture || m.Msg != 0x200 && m.Msg != 0x202)) { base.WndProc(ref m); return; } // left button down, moves and up while it is held
        int x = unchecked((short)(long)m.LParam); float a = 8 * Fit.K; if (press) { Focus(); Capture = true; }
        Value = Minimum + (int)Math.Round(Math.Max(0, Math.Min(1, (x - a) / (Width - 2 * a))) * (Maximum - Minimum));
        if (m.Msg == 0x202) { Capture = false; OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, x, 0, 0)); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        float a = 8 * k, b = Width - 8 * k, x = a + (b - a) * (Value - Minimum) / Math.Max(1, Maximum - Minimum), y = Height / 2f, d = 16 * k; var c = Enabled ? Ui.Accent : Ui.Mix(Ui.Off, Ui.Bg, 0.5f);
        Ui.Fill(g, Ui.Btn, new RectangleF(a, y - 2 * k, b - a, 4 * k), 4 * k); if (x - a > 4 * k) Ui.Fill(g, c, new RectangleF(a, y - 2 * k, x - a, 4 * k), 4 * k);
        using (var s = new SolidBrush(c)) g.FillEllipse(s, x - d / 2, y - d / 2, d, d);
        if (Focused && ShowFocusCues) Ui.Ring(g, new RectangleF(1, y - 11 * k, Width - 3, 22 * k), 10 * k, k);
        float n = (over && Enabled ? 4 : Focused ? 8 : 6) * k; using (var s = new SolidBrush(Ui.Bg)) g.FillEllipse(s, x - n / 2, y - n / 2, n, n);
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
    bool over;
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 1, Width - 3, Height - 3); Ui.Fill(g, !Enabled ? Ui.Mix(Ui.Btn, Ui.Bg, 0.5f) : over ? Ui.Mix(Ui.Btn, Ui.Fg, 0.08f) : Ui.Btn, r, 10 * k);
        if (Focused && ShowFocusCues) Ui.Ring(g, r, 10 * k, k);
        string text = SelectedItem == null ? "" : GetItemText(SelectedItem); TextRenderer.DrawText(g, text, Fit.Choose(text, Font, new Size(Width - (int)(34 * k), Height), false), new Rectangle((int)(8 * k), 0, Width - (int)(34 * k), Height), Enabled ? Ui.Fg : Ui.Dim, Flags);
        float x = Width - 16 * k, y = Height / 2f - 1.5f * k; using (var pen = new Pen(Ui.Muted, 1.5f * k)) g.DrawLines(pen, new[] { new PointF(x - 4 * k, y), new PointF(x, y + 4 * k), new PointF(x + 4 * k, y) });
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return; bool on = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(on ? Ui.On : Ui.Btn)) e.Graphics.FillRectangle(b, e.Bounds);
        var t = e.Bounds; t.X += 6; t.Width -= 6; string text = GetItemText(Items[e.Index]); TextRenderer.DrawText(e.Graphics, text, Fit.Choose(text, Font, t.Size, false), t, on ? Color.White : Ui.Fg, Flags);
    }
}
