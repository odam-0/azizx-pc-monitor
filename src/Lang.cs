using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Texts are written in Uzbek in the code; lang\*.txt hold the other languages, one "Uzbek<tab>translation" per line. The setup uses it too.
static class L
{
    // The place in this list is what app.ini keeps, so new languages go to the end.
    public static readonly string[] Codes = { "", "uz", "en", "ru", "uk", "kk", "tr", "de", "fr", "es", "pt", "it", "pl", "id", "zh", "ja", "ko" };
    public static readonly string[] Names = { "", "O'zbekcha", "English", "Русский", "Українська", "Қазақша", "Türkçe", "Deutsch", "Français", "Español", "Português", "Italiano", "Polski", "Bahasa Indonesia", "中文", "日本語", "한국어" };
    public static string Code = "uz";
    static Dictionary<string, string> words = new Dictionary<string, string>();
    public static readonly HashSet<string> Missed = new HashSet<string>(); // texts without a translation, for the tests

    // 0 = like Windows; a language that is not in the list becomes English
    public static void Use(int lang)
    {
        string code = lang > 0 && lang < Codes.Length ? Codes[lang] : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Code = Array.IndexOf(Codes, code) > 0 ? code : "en"; words = Read(Code);
    }
    public static Dictionary<string, string> Read(string code)
    {
        var d = new Dictionary<string, string>();
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("lang." + code + ".txt"))
            if (s != null)
                using (var r = new StreamReader(s, Encoding.UTF8))
                    for (string line; (line = r.ReadLine()) != null; ) { int tab = line.IndexOf('\t'); if (tab > 0) d[line.Substring(0, tab)] = line.Substring(tab + 1); }
        return d;
    }
    // Whoever used the program before it had a second language keeps Uzbek.
    public static int Saved(string dir)
    {
        try
        {
            string app = Path.Combine(dir, "app.ini"); int n;
            string line = File.Exists(app) ? File.ReadAllLines(app).FirstOrDefault(l => l.StartsWith("Language=")) : null;
            if (line != null) return int.TryParse(line.Substring(9), out n) ? n : 0;
            return File.Exists(Path.Combine(dir, "settings.ini")) ? 1 : 0;
        }
        catch (Exception) { return 0; } // unreadable: like Windows
    }
    public static string T(string uz)
    {
        string t; if (Code == "uz" || uz.Length < 2) return uz;
        if (words.TryGetValue(uz, out t)) return t;
        if (!words.ContainsValue(uz)) Missed.Add(uz);
        return uz;
    }
    public static string F(string uz, params object[] a) { return string.Format(CultureInfo.InvariantCulture, T(uz), a); }
}

// Sizes. K is the scale of the screen (1.5 = 150 %). It is asked from Windows itself and used for everything, because after the
// scale was changed without signing out WinForms mixes the old scale (windows) with the new one (letters).
// Choose makes a text smaller when a language needs more room than Uzbek does.
static class Fit
{
    [DllImport("user32.dll")] static extern int GetDpiForSystem();
    public static readonly float K = Scale();
    static float Scale()
    {
        try { return GetDpiForSystem() / 96f; } catch (EntryPointNotFoundException) { } // before Windows 10 1607
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
    }
    public static Font F(string name, float points, FontStyle style = FontStyle.Regular) { return new Font(name, points * 96 / 72 * K, style, GraphicsUnit.Pixel); }
    // Positions in the code are for 100 %; the window grows once, when it is loaded.
    public static void Grow(Form f)
    {
        f.AutoScaleMode = AutoScaleMode.None;
        f.Load += (s, e) =>
        {
            if (K == 1) return;
            f.Scale(new SizeF(K, K)); if (f.StartPosition != FormStartPosition.CenterScreen) return;
            var a = Screen.FromControl(f).WorkingArea; f.Location = new Point(a.X + (a.Width - f.Width) / 2, Math.Max(a.Y, a.Y + (a.Height - f.Height) / 2));
        };
    }
    public const float Least = 7;
    static readonly Dictionary<string, Font> made = new Dictionary<string, Font>();
    public static readonly HashSet<string> Clipped = new HashSet<string>(); // did not fit even at the smallest size, for the tests
    // In that mixed state TextRenderer draws letters larger than their font says; R is by how much, normally 1.
    public static readonly float R = Extra();
    static float Extra()
    {
        using (var f = new Font("Segoe UI", 200, GraphicsUnit.Pixel))
        using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
        {
            float r = TextRenderer.MeasureText("H", f, new Size(9999, 9999), TextFormatFlags.NoPadding).Height / g.MeasureString("H", f, PointF.Empty, StringFormat.GenericTypographic).Height;
            return Math.Abs(r - 1) < 0.05f ? 1 : r;
        }
    }
    static Font Made(Font f, float size)
    {
        if (Math.Abs(size - f.Size) < 0.01f) return f;
        string key = f.Name + "|" + f.Style + "|" + size; Font n; if (!made.TryGetValue(key, out n)) made[key] = n = new Font(f.FontFamily, size, f.Style, GraphicsUnit.Pixel); return n;
    }
    // "own" = drawn by one of our controls with TextRenderer; otherwise by Windows Forms, which keeps the real size
    public static Font Choose(string text, Font f, Size room, bool wrap, bool own = true)
    {
        float unit = 96f / 72 * K;
        for (float size = f.Size; ; size -= 0.5f * unit)
        {
            var n = Made(f, size / R);
            var need = TextRenderer.MeasureText(text, n, new Size(wrap ? room.Width : int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | (wrap ? TextFormatFlags.WordBreak : 0));
            bool fits = need.Width <= room.Width && (!wrap || need.Height <= room.Height);
            if (!fits && size - 0.5f * unit < Least * unit) { Clipped.Add(L.Code + ": " + text); fits = true; }
            if (fits) return own ? n : Made(f, size);
        }
    }
}
