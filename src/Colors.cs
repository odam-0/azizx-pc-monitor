using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// Colours as hue 0..360, saturation and value 0..1, and as six hex digits.
static class Hsv
{
    public static void From(Color c, out float h, out float s, out float v)
    {
        int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B)); float d = max - min;
        v = max / 255f; s = max == 0 ? 0 : d / max;
        h = d == 0 ? 0 : max == c.R ? 60 * ((c.G - c.B) / d) : max == c.G ? 60 * ((c.B - c.R) / d) + 120 : 60 * ((c.R - c.G) / d) + 240; if (h < 0) h += 360;
    }
    public static Color To(float h, float s, float v)
    {
        Func<int, int> f = n => { float k = (n + h / 60) % 6; return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))))); };
        return Color.FromArgb(f(5), f(3), f(1));
    }
    public static string Hex(Color c) { return (c.ToArgb() & 0xFFFFFF).ToString("X6"); }
    // Takes 1F6FD0, #1F6FD0 and the short #17D.
    public static bool Parse(string s, out Color c)
    {
        c = Color.Black; s = (s ?? "").Trim(); if (s.StartsWith("#")) s = s.Substring(1);
        if (s.Length == 3) s = "" + s[0] + s[0] + s[1] + s[1] + s[2] + s[2];
        int n; if (s.Length != 6 || !int.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out n)) return false;
        c = Color.FromArgb(255, Color.FromArgb(n)); return true;
    }
    public static List<Color> List(string s) { Color c = Color.Empty; return (s ?? "").Split(',').Where(x => Parse(x, out c)).Select(x => c).ToList(); }
}

// Four colours that belong together, with how strong the background is.
class Theme
{
    public string Name; public Color Text, Label, Back, Line; public int Opacity = 92; public bool Outline;
    static Theme Make(string name, int text, int label, int back, int line) { Func<int, Color> c = v => Color.FromArgb(255, Color.FromArgb(v)); return new Theme { Name = name, Text = c(text), Label = c(label), Back = c(back), Line = c(line) }; }
    public static readonly Theme[] All = Make();
    static Theme[] Make()
    {
        var t = new[]
        {
            Make("Qora", 0xF2F4F7, 0x9AA4B2, 0x101318, 0x4DA3FF), Make("Oq", 0x14181F, 0x5A6472, 0xFFFFFF, 0x1F6FD0), Make("Yuqori kontrast", 0xFFFF00, 0xFFFFFF, 0x000000, 0x00FFFF), Make("Fonsiz", 0xFFFFFF, 0xD5DBE3, 0x101318, 0x4DA3FF),
            Make("Yashil neon", 0x5CFF8A, 0x35B85C, 0x06120A, 0x5CFF8A), Make("Pushti", 0xFFD6EA, 0xE58AB8, 0x24101B, 0xFF6FB5), Make("Kahrabo", 0xFFD08A, 0xC2935A, 0x1A130A, 0xFFB454)
        };
        t[2].Opacity = 100; t[3].Opacity = 0; t[3].Outline = true; return t;
    }
    public static Theme From(Settings s) { return new Theme { Name = "O'z rangim", Text = s.Text, Label = s.Label, Back = s.Back, Line = s.Line, Opacity = s.Opacity, Outline = s.Outline }; }
    bool Same(Settings s) { return Text.ToArgb() == s.Text.ToArgb() && Label.ToArgb() == s.Label.ToArgb() && Back.ToArgb() == s.Back.ToArgb() && Line.ToArgb() == s.Line.ToArgb(); }
    // Which one is in use, -1 = the user's own colours. "Fonsiz" is over as soon as there is a background.
    public static int Of(Settings s) { return Array.FindIndex(All, t => t.Same(s) && (t.Opacity > 0 || s.Opacity == 0)); }
    public static bool Known(Settings s) { return All.Any(t => t.Same(s)); }
    // Colours of a theme are only visible while the text does not take its colours from the screen, so that is switched off.
    public void To(Settings s) { s.Text = Text; s.Label = Label; s.Back = Back; s.Line = Line; s.Opacity = Opacity; s.Outline = Outline; s.Adapt = 0; }
    public override string ToString() { return string.Join(",", new[] { Text, Label, Back, Line }.Select(Hsv.Hex)) + "," + Opacity + "," + (Outline ? 1 : 0); }
    public static Theme Parse(string s)
    {
        var p = (s ?? "").Split(','); var c = Hsv.List(string.Join(",", p.Take(4))); int o, l;
        if (p.Length != 6 || c.Count != 4 || !int.TryParse(p[4], out o) || !int.TryParse(p[5], out l)) return null;
        return new Theme { Name = "O'z rangim", Text = c[0], Label = c[1], Back = c[2], Line = c[3], Opacity = Math.Max(0, Math.Min(100, o)), Outline = l != 0 };
    }
}

// What lies behind the panel in the pictures of this window: a dark scene and a light page.
static class Scene
{
    public static readonly Color Dark = Color.FromArgb(0x1D, 0x2E, 0x38), Light = Color.FromArgb(0xF4, 0xF1, 0xEA);
    public static void Draw(Graphics g, RectangleF r, bool dark, float k)
    {
        var old = g.Clip; g.SetClip(r, CombineMode.Intersect);
        using (var a = new SolidBrush(dark ? Dark : Light)) g.FillRectangle(a, r);
        if (dark)
        {
            using (var b = new SolidBrush(Color.FromArgb(0x26, 0x3D, 0x49))) g.FillPolygon(b, new[] { new PointF(r.X, r.Bottom), new PointF(r.X, r.Y + r.Height * 0.62f), new PointF(r.X + r.Width * 0.3f, r.Y + r.Height * 0.3f), new PointF(r.X + r.Width * 0.75f, r.Bottom) });
            using (var b = new SolidBrush(Color.FromArgb(0x15, 0x22, 0x2A))) g.FillPolygon(b, new[] { new PointF(r.X + r.Width * 0.2f, r.Bottom), new PointF(r.X + r.Width * 0.72f, r.Y + r.Height * 0.45f), new PointF(r.Right, r.Y + r.Height * 0.7f), new PointF(r.Right, r.Bottom) });
        }
        else
            using (var b = new SolidBrush(Color.FromArgb(0xD8, 0xD3, 0xC8)))
                for (int i = 0; 12 * k + i * 12 * k < r.Height - 6 * k; i++) g.FillRectangle(b, r.X + 14 * k, r.Y + 12 * k + i * 12 * k, (r.Width - 28 * k) * (i % 4 == 3 ? 0.55f : i % 3 == 1 ? 0.9f : 1), 3 * k);
        g.Clip = old; old.Dispose();
    }
}

// The panel as it is now, over dark and over light content. Drawn again only when the panel itself was.
class Preview : Control
{
    readonly Overlay panel; Bitmap pic; int shown; float size; bool below; public Action<string> Said = s => { };
    public Preview(Overlay o) { panel = o; TabStop = false; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); }
    public void Renew() { if (pic != null) pic.Dispose(); pic = null; if (!Visible) return; Arrange(); Invalidate(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); Renew(); }
    protected override void Dispose(bool all) { if (all && pic != null) { pic.Dispose(); pic = null; } base.Dispose(all); }
    protected override void OnSizeChanged(EventArgs e) { Renew(); base.OnSizeChanged(e); }
    // At its real size, with as many rows as there is room for. A list or a grid may get a little smaller to show more of them;
    // with fewer than three rows everything gets smaller instead. Light goes beside dark, or below it when the panel is wide.
    void Arrange()
    {
        int all = panel.Count, step = panel.Step; float ui = Fit.K, real = panel.Cfg.Scale / 100f * ui, least = real * (panel.Line ? 1 : 0.75f); shown = 0; size = real;
        for (int n = Math.Min(all, 3); n > 0 && n <= all; n++)
        {
            if (n > step && n != all && n % step != 0) continue;
            var s = panel.Need(n); float under = Math.Min((Width - 16 * ui) / s.Width, (Height / 2f - 6 * ui) / s.Height), beside = Math.Min((Width / 2f - 16 * ui) / s.Width, (Height - 12 * ui) / s.Height), best = Math.Max(under, beside);
            if (best < least && shown > 0) break;
            shown = n; below = beside < real && under > beside; size = Math.Min(real, best);
        }
        Said(all == 0 ? "" : L.F("Namuna: {0}/{1} qator, {2}", shown, all, Math.Round(size / ui * 100).ToString(CultureInfo.InvariantCulture) + "%"));
    }
    Bitmap Make()
    {
        var b = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb); float ui = Fit.K;
        var one = below ? new Rectangle(0, 0, Width, Height / 2) : new Rectangle(0, 0, Width / 2, Height); var two = below ? new Rectangle(0, one.Height, Width, Height - one.Height) : new Rectangle(one.Width, 0, Width - one.Width, Height);
        using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; Scene.Draw(g, one, true, ui); Scene.Draw(g, two, false, ui); }
        if (shown > 0 && shown <= panel.Count) { panel.DrawOn(b, one, shown, size); panel.DrawOn(b, two, shown, size); }
        return b;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (pic == null) pic = Make();
        var g = e.Graphics; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var t = new TextureBrush(pic)) using (var p = Ui.Round(r, 10 * Fit.K)) using (var pen = new Pen(Ui.Edge)) { g.FillPath(t, p); g.DrawPath(pen, p); }
    }
}

// One theme, drawn in its own colours.
class ThemeTile : Option
{
    public Theme Theme;                                 // null = the user has not made own colours yet
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(3 * k, 3 * k, Width - 6 * k - 1, Height - 6 * k - 1); var t = Theme;
        if (t == null) { Ui.Line(g, Ui.Edge, r, 8 * k, k); Write(g, Text, Fit.F("Segoe UI", 9), Ui.Dim, r, 0, false, true); return; }
        using (var p = Ui.Round(r, 8 * k))
        {
            bool clear = t.Opacity < 50; // seen through: dark on one half, light on the other
            if (clear) { using (var b = new SolidBrush(Scene.Dark)) g.FillPath(b, p); var clip = g.Clip; g.SetClip(new RectangleF(r.X + r.Width * 0.62f, 0, Width, Height)); using (var b = new SolidBrush(Scene.Light)) g.FillPath(b, p); g.Clip = clip; clip.Dispose(); }
            using (var b = new SolidBrush(Color.FromArgb(clear ? t.Opacity * 255 / 100 : 255, t.Back))) g.FillPath(b, p);
            using (var pen = new Pen(over && !Picked ? Ui.Muted : Ui.Edge, over ? 1.5f * k : 1)) g.DrawPath(pen, p);
        }
        if (Picked) Ui.Line(g, Ui.Accent, new RectangleF(k, k, Width - 2 * k - 1, Height - 2 * k - 1), 12 * k, 2 * k); else if (Focused && ShowFocusCues) Ui.Line(g, Ui.Fg, new RectangleF(k, k, Width - 2 * k - 1, Height - 2 * k - 1), 12 * k, 1.5f * k);
        if (Picked && Focused && ShowFocusCues) Ui.Line(g, Ui.Fg, r, 8 * k, 1.5f * k);
        Write(g, Text, Fit.F("Segoe UI Semibold", 9), t.Text, r, 4 * k, t.Outline, false);
        int w = Write(g, "GPU", Fit.F("Segoe UI", 8), t.Label, r, 20 * k, t.Outline, false); var next = r; next.X += w + 4 * k; next.Width -= w + 4 * k; Write(g, "62%", Fit.F("Segoe UI Semibold", 8), t.Text, next, 20 * k, t.Outline, false);
        float x = r.Right - 32 * k, y = r.Y + 33 * k; var up = new[] { 2, 5, 3, 9, 6, 8 };
        using (var pen = new Pen(t.Line, 1.4f * k)) g.DrawLines(pen, up.Select((v, i) => new PointF(x + i * 4.8f * k, y - v * k)).ToArray());
    }
    static int Write(Graphics g, string s, Font font, Color c, RectangleF r, float y, bool outline, bool middle)
    {
        float k = Fit.K; const TextFormatFlags How = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        using (font)
        {
            var f = Fit.Choose(s, font, new Size((int)(r.Width - 12 * k), (int)r.Height), false); var size = TextRenderer.MeasureText(g, s, f, new Size(9999, 9999), How);
            var at = new Point((int)(middle ? r.X + (r.Width - size.Width) / 2 : r.X + 8 * k), (int)(middle ? r.Y + (r.Height - size.Height) / 2 : r.Y + y));
            if (outline) for (int i = 0; i < 9; i++) if (i != 4) TextRenderer.DrawText(g, s, f, new Point(at.X + i % 3 - 1, at.Y + i / 3 - 1), Color.FromArgb(0x30, 0x34, 0x3A), How);
            TextRenderer.DrawText(g, s, f, at, c, How); return size.Width;
        }
    }
}

// A button that shows the colour it changes, with a note at the right edge.
class ColorButton : RoundButton
{
    public Color Value; public string Note = "";
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent == null ? Ui.Bg : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var r = new RectangleF(1, 1, Width - 3, Height - 3);
        Ui.Fill(g, !Enabled ? Ui.Mix(Ui.Btn, Ui.Bg, 0.6f) : over ? Ui.Mix(Ui.Btn, Ui.Fg, down ? 0.16f : 0.08f) : Ui.Btn, r, 10 * k); if (Focused && ShowFocusCues) Ui.Ring(g, r, 10 * k, k);
        var c = new RectangleF(8 * k, (Height - 20 * k) / 2, 20 * k, 20 * k); if (Enabled) Ui.Fill(g, Value, c, 6 * k); Ui.Line(g, Enabled ? Ui.Mix(Ui.Btn, Ui.Fg, 0.35f) : Ui.Edge, c, 6 * k, k);
        int x = (int)(37 * k), w = Width - x - (int)(10 * k); const TextFormatFlags How = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        using (var small = Fit.F("Segoe UI", 9))
        {
            var f = Fit.Choose(Note, small, new Size(w * 55 / 100, Height), false); int n = TextRenderer.MeasureText(g, Note, f, new Size(9999, 9999), How).Width;
            TextRenderer.DrawText(g, Note, f, new Rectangle(x, 0, w, Height), Enabled ? Ui.Muted : Ui.Dim, How | TextFormatFlags.Right); w -= n + (int)(6 * k);
            TextRenderer.DrawText(g, Text, Fit.Choose(Text, Font, new Size(w, Height), false), new Rectangle(x, 0, w, Height), Enabled ? Ui.Fg : Ui.Dim, How);
        }
    }
}

// Base of the parts of the picker: takes the arrow keys and tells screen readers its value.
abstract class Pad : Control
{
    public Action Changed = () => { };
    protected Pad(string name) { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true); TabStop = true; AccessibleName = L.T(name); }
    class Spoken : ControlAccessibleObject
    {
        readonly Pad p; public Spoken(Pad o) : base(o) { p = o; }
        public override AccessibleRole Role { get { return AccessibleRole.Slider; } }
        public override string Value { get { return p.Say(); } set { } }
    }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }
    protected abstract string Say();
    protected abstract void Point(int x, int y);
    protected abstract bool Step(Keys key, int by);
    protected override bool IsInputKey(Keys k) { var c = k & Keys.KeyCode; return c == Keys.Left || c == Keys.Right || c == Keys.Up || c == Keys.Down || base.IsInputKey(k); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) { Point(e.X, e.Y); Done(); } }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button == MouseButtons.Left) { Point(e.X, e.Y); Done(); } }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (!e.Alt && Step(e.KeyCode, e.Shift || e.Control ? 10 : 1)) { e.Handled = true; Done(); } }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    void Done() { Invalidate(); AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1); Changed(); }
    protected static float In(float v, float max) { return Math.Max(0, Math.Min(max, v)); }
    // The colour under the thumb, with a white and a dark line, so it is visible on every colour.
    protected void Thumb(Graphics g, float x, float y, Color c)
    {
        float k = Fit.K, d = (Focused ? 16 : 14) * k; var r = new RectangleF(x - d / 2, y - d / 2, d, d);
        using (var b = new SolidBrush(c)) g.FillEllipse(b, r); using (var pen = new Pen(Color.FromArgb(150, 0, 0, 0), k)) g.DrawEllipse(pen, r);
        r.Inflate(-1.5f * k, -1.5f * k); using (var pen = new Pen(Color.White, 2 * k)) g.DrawEllipse(pen, r);
    }
}

// Saturation from left to right, brightness from bottom to top.
class ShadeField : Pad
{
    public float Hue, S, V;
    public ShadeField() : base("To'yinganlik va yorqinlik") { }
    RectangleF Area { get { float m = 8 * Fit.K; return new RectangleF(m, m, Width - 2 * m, Height - 2 * m); } }
    protected override string Say() { return Math.Round(S * 100) + "%, " + Math.Round(V * 100) + "%"; }
    protected override void Point(int x, int y) { var r = Area; S = In((x - r.X) / r.Width, 1); V = 1 - In((y - r.Y) / r.Height, 1); }
    protected override bool Step(Keys key, int by)
    {
        float d = by / 100f; if (key == Keys.Left) S = In(S - d, 1); else if (key == Keys.Right) S = In(S + d, 1); else if (key == Keys.Up) V = In(V + d, 1); else if (key == Keys.Down) V = In(V - d, 1); else return false;
        return true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var r = Area; var wide = r; wide.Inflate(1, 1);
        using (var p = Ui.Round(r, 8 * k))
        {
            using (var b = new LinearGradientBrush(wide, Color.White, Hsv.To(Hue, 1, 1), 0f)) g.FillPath(b, p);
            using (var b = new LinearGradientBrush(wide, Color.FromArgb(0, Color.Black), Color.Black, 90f)) g.FillPath(b, p);
            using (var pen = new Pen(Ui.Edge)) g.DrawPath(pen, p);
        }
        if (Focused && ShowFocusCues) Ui.Ring(g, new RectangleF(r.X - 3 * k, r.Y - 3 * k, r.Width + 6 * k, r.Height + 6 * k), 12 * k, k);
        Thumb(g, r.X + S * r.Width, r.Y + (1 - V) * r.Height, Hsv.To(Hue, S, V));
    }
}

class HueBar : Pad
{
    public float Hue;
    public HueBar() : base("Rang tusi") { }
    protected override string Say() { return Math.Round(Hue).ToString(CultureInfo.InvariantCulture); }
    protected override void Point(int x, int y) { float m = 8 * Fit.K; Hue = In((x - m) / (Width - 2 * m), 1) * 359.9f; }
    protected override bool Step(Keys key, int by)
    {
        if (key == Keys.Left || key == Keys.Down) Hue = In(Hue - by, 359.9f); else if (key == Keys.Right || key == Keys.Up) Hue = In(Hue + by, 359.9f); else if (key == Keys.Home) Hue = 0; else if (key == Keys.End) Hue = 359.9f; else return false;
        return true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K, m = 8 * k; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var r = new RectangleF(m, Height / 2f - 6 * k, Width - 2 * m, 12 * k); var wide = r; wide.Inflate(1, 1);
        using (var p = Ui.Round(r, 12 * k)) using (var b = new LinearGradientBrush(wide, Color.Red, Color.Red, 0f))
        {
            b.InterpolationColors = new ColorBlend { Positions = Enumerable.Range(0, 7).Select(i => i / 6f).ToArray(), Colors = Enumerable.Range(0, 7).Select(i => Hsv.To(i * 60 % 360, 1, 1)).ToArray() }; g.FillPath(b, p);
        }
        if (Focused && ShowFocusCues) Ui.Ring(g, new RectangleF(r.X - 3 * k, r.Y - 3 * k, r.Width + 6 * k, r.Height + 6 * k), 16 * k, k);
        Thumb(g, r.X + Hue / 360 * r.Width, Height / 2f, Hsv.To(Hue, 1, 1));
    }
}

// A row of colours: a click takes one; the arrows move along it, Space or Enter takes one.
class Swatches : Pad
{
    readonly IList<Color> list; int at, hot = -1; Color now; public Action<Color> Take = c => { };
    public Swatches(string name, IList<Color> colors) : base(name) { list = colors; }
    public Color Now { set { now = value; Invalidate(); } }
    float Pitch { get { return (Width - 24 * Fit.K - 1) / 8f; } }
    int Hit(int x) { int i = (int)(x / Pitch); return i >= 0 && i < list.Count && x - i * Pitch <= 24 * Fit.K ? i : -1; }
    protected override string Say() { return Hsv.Hex(list[at]); }
    protected override void Point(int x, int y) { int i = Hit(x); if (i >= 0) { at = i; Take(list[i]); } }
    protected override bool Step(Keys key, int by)
    {
        if (key == Keys.Left) at = Math.Max(0, at - 1); else if (key == Keys.Right) at = Math.Min(list.Count - 1, at + 1); else if (key == Keys.Space || key == Keys.Enter) Take(list[at]); else return false;
        return true;
    }
    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || base.IsInputKey(k); }
    protected override void OnMouseMove(MouseEventArgs e) { int i = Hit(e.X); if (i != hot) { hot = i; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K, d = 24 * k; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < list.Count; i++)
        {
            var r = new RectangleF(i * Pitch + 1, 1, d - 2, d - 2); bool mine = list[i].ToArgb() == now.ToArgb(), cue = Focused && ShowFocusCues && i == at; var c = r; if (mine || cue) c.Inflate(-3 * k, -3 * k);
            Ui.Fill(g, list[i], c, 6 * k); Ui.Line(g, i == hot ? Ui.Fg : Ui.Edge, c, 6 * k, k); if (cue) Ui.Line(g, Ui.Fg, r, 9 * k, 1.5f * k); else if (mine) Ui.Ring(g, r, 9 * k, k);
        }
    }
}

// The colour before and after.
class Pair : Control
{
    public Color Old, Now;
    public Pair() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Selectable, false); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float k = Fit.K; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; var r = new RectangleF(1, 1, Width - 3, Height - 3);
        using (var p = Ui.Round(r, 8 * k))
        {
            using (var b = new SolidBrush(Now)) g.FillPath(b, p); var clip = g.Clip; g.SetClip(new RectangleF(0, 0, Width / 2f, Height)); using (var b = new SolidBrush(Old)) g.FillPath(b, p); g.Clip = clip; clip.Dispose();
            using (var pen = new Pen(Ui.Edge)) g.DrawPath(pen, p);
        }
    }
}

// Picks one colour. "live" gets every change at once; closing in any other way than with "Tayyor" gives the old colour back.
class ColorPicker : Form
{
    static readonly Color[] Ready = Hsv.List("FFFFFF,D5DBE3,9AA4B2,101318,FFE45C,5CFF8A,4DD9E6,4DA3FF,FF6FB5").ToArray();
    readonly Color old; readonly Action<Color> live; bool accepted, typing;
    readonly ShadeField shade = new ShadeField(); readonly HueBar hue = new HueBar(); readonly Pair pair = new Pair(); readonly TextBox hex = new TextBox { MaxLength = 9 }; readonly Box box; readonly List<Swatches> rows = new List<Swatches>();
    public Color Value { get; private set; }

    public ColorPicker(string title, Color now, Action<Color> changed)
    {
        old = Value = now; live = changed; var recent = Hsv.List(App.Cfg.Recent).Take(9).ToArray(); int y = 264;
        Ui.Frame(this); Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        Put(shade, 8, 8, 288, 184); Put(hue, 8, 192, 288, 24); pair.AccessibleName = L.T("Eski va yangi rang"); Put(pair, 16, 224, 132, 28); box = new Box(hex); hex.AccessibleName = L.T("Rang kodi (HEX)"); Put(box, 156, 224, 132, 28);
        Action<string, Color[]> row = (name, list) =>
        {
            Put(new Note { Text = L.T(name), ForeColor = Ui.Muted, Font = Fit.F("Segoe UI", 9) }, 16, y, 272, 18); var s = new Swatches(name, list) { Take = c => Set(c, null) }; Put(s, 16, y + 20, 272, 25); rows.Add(s); y += 56;
        };
        row("Tayyor ranglar", Ready); if (recent.Length > 0) row("Oxirgi ranglar", recent);
        var ok = Ui.Button("Tayyor", () => { accepted = true; Remember(); Close(); }); ok.BackColor = Ui.On; Put(ok, 16, y + 4, 132, 34); var no = Ui.Button("Bekor qilish", Close); Put(no, 156, y + 4, 132, 34);
        AcceptButton = ok; CancelButton = no; ClientSize = new Size(304, y + 54);
        shade.Changed = () => Set(Hsv.To(hue.Hue, shade.S, shade.V), shade); hue.Changed = () => { shade.Hue = hue.Hue; shade.Invalidate(); Set(Hsv.To(hue.Hue, shade.S, shade.V), hue); };
        hex.TextChanged += (s, e) => { if (typing) return; Color c; bool good = Hsv.Parse(hex.Text, out c); box.Bad = !good; if (good) Set(c, hex); };
        hex.Leave += (s, e) => { box.Bad = false; Write(); };
        FormClosed += (s, e) => { if (!accepted) live(old); };
        pair.Old = old; Show(now, null);
    }
    void Put(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); Controls.Add(c); }
    void Write() { typing = true; hex.Text = "#" + Hsv.Hex(Value); typing = false; }
    // The part the change came from keeps what it has: grey has no hue, and half-typed text must not jump.
    void Show(Color c, Control from)
    {
        if (from != shade && from != hue) { float h, s, v; Hsv.From(c, out h, out s, out v); if (s > 0) hue.Hue = shade.Hue = h; if (v > 0) shade.S = s; shade.V = v; shade.Invalidate(); hue.Invalidate(); }
        pair.Now = c; pair.Invalidate(); foreach (var r in rows) r.Now = c; if (from != hex) { box.Bad = false; Write(); }
    }
    void Set(Color c, Control from) { bool same = c.ToArgb() == Value.ToArgb(); Value = c; Show(c, from); if (!same) live(c); }
    void Remember()
    {
        if (Value.ToArgb() == old.ToArgb()) return;
        App.Cfg.Recent = string.Join(",", new[] { Value }.Concat(Hsv.List(App.Cfg.Recent)).Select(Hsv.Hex).Distinct().Take(9)); App.Save();
    }
    // Beside the window that asked, so its preview stays visible.
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e); if (Owner == null) return; var o = Owner.Bounds; var a = Screen.FromControl(Owner).WorkingArea; int gap = (int)(8 * Fit.K);
        int x = o.Right + gap + Width <= a.Right ? o.Right + gap : o.Left - gap - Width >= a.Left ? o.Left - gap - Width : a.Right - Width;
        Location = new Point(x, Math.Max(a.Top, Math.Min(o.Top + gap * 4, a.Bottom - Height)));
    }
}
