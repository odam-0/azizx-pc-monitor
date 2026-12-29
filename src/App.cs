using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

// Public fields of any object as "Name=value" lines in %APPDATA%\PC Monitor.
static class Store
{
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PC Monitor");
    public static string At(string file) { return Path.Combine(Dir, file); }

    static FieldInfo[] Fields(object o) { return o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance); }
    public static string Text(object v)
    {
        if (v is bool) return (bool)v ? "1" : "0";
        if (v is Color) return ((Color)v).ToArgb().ToString(CultureInfo.InvariantCulture);
        if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
        if (v is float) return float.IsNaN((float)v) ? "" : ((float)v).ToString("0.###", CultureInfo.InvariantCulture);
        return (Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Replace("\r", " ").Replace("\n", " ");
    }
    public static void Set(object o, string name, string v)
    {
        var f = Array.Find(Fields(o), x => x.Name == name); if (f == null) return;
        int n; bool whole = int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n); float d; double e;
        if (f.FieldType == typeof(string)) f.SetValue(o, v);
        else if (f.FieldType == typeof(float)) f.SetValue(o, float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : float.NaN);
        else if (f.FieldType == typeof(double)) { if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out e)) f.SetValue(o, e); }
        else if (!whole) return;
        else if (f.FieldType == typeof(int)) f.SetValue(o, n);
        else if (f.FieldType == typeof(bool)) f.SetValue(o, n != 0);
        else if (f.FieldType == typeof(Color)) f.SetValue(o, Color.FromArgb(255, Color.FromArgb(n)));
    }
    public static string[] Names(object o) { return Fields(o).Select(f => f.Name).ToArray(); }
    public static string[] Values(object o) { return Fields(o).Select(f => Text(f.GetValue(o))).ToArray(); }

    public static void Load(object o, string path)
    {
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadAllLines(path)) { int eq = line.IndexOf('='); if (eq > 0) Set(o, line.Substring(0, eq), line.Substring(eq + 1).Trim()); }
    }
    public static void Save(object o, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var v = Values(o); File.WriteAllLines(path, Names(o).Select((n, i) => n + "=" + v[i]));
    }
}

// Settings of the program itself; how the panel looks is in Settings and can differ between profiles.
class AppSettings
{
    public bool Watch = true, Report = true;            // notice games by itself, show a report when one is closed
    public string Games = "";                           // what the user said about single programs: exe|kind|profile;...
    public int Screen;                                  // 0 main monitor, 1 the one with the window in front, 2.. a certain one
    public int KeyToggle = 0x30079, KeySettings = 0x3007A; // Ctrl+Shift+F10 / F11, as System.Windows.Forms.Keys
    public bool Sound, Updates = true;
    public int Csv;                                     // 0 off, 1 always, 2 only in games
    public string PingHost = "1.1.1.1";
    public float KwhPrice = 0;                          // so'm for one kWh, 0 = show kWh
    public string Gpu = "";                             // video card to show, empty = automatic
    public int Language, Theme;                         // 0 like Windows; 1 Uzbek, 2 English; 1 dark, 2 light
    public int KeyMini = 0x30078;                       // Ctrl+Shift+F9
    public bool Mini, MiniRight;                        // the panel is shrunk; it shrinks towards its right edge
    public int PanelW;                                  // how wide the panel was before that
    public string Recent = "";                          // colours picked last, newest first: FFFFFF,1F6FD0,...
    public int Bugs;                                    // error reports: 0 not asked yet, 1 yes, 2 no
    public string Own = "";                             // the user's own colours, kept while a theme is in use; see Theme
}

class GameRule { public string Exe; public int Kind, Profile; } // Kind: 0 decide by itself, 1 a game, 2 not a game; Profile: 0 none, 1..3

static class App
{
    public static AppSettings Cfg = new AppSettings();
    public static void Load()
    {
        int lang = L.Saved(Store.Dir);
        try { Store.Load(Cfg, Store.At("app.ini")); } catch (Exception e) { Log.Once("app-load", e); }
        Cfg.Language = lang; L.Use(lang); Ui.Look(Cfg.Theme);
    }
    public static void Save() { try { Store.Save(Cfg, Store.At("app.ini")); } catch (Exception e) { Log.Once("app-save", e); } }

    public static List<GameRule> Rules()
    {
        var l = new List<GameRule>();
        foreach (var s in Cfg.Games.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = s.Split('|'); int k, n;
            if (p.Length == 3 && int.TryParse(p[1], out k) && int.TryParse(p[2], out n)) l.Add(new GameRule { Exe = p[0], Kind = k, Profile = n });
        }
        return l;
    }
    public static GameRule Rule(string exe) { return Rules().Find(r => r.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)) ?? new GameRule { Exe = exe.ToLowerInvariant() }; }
    public static void SetRule(GameRule rule)
    {
        var l = Rules(); l.RemoveAll(r => r.Exe.Equals(rule.Exe, StringComparison.OrdinalIgnoreCase)); l.Add(rule);
        Cfg.Games = string.Join(";", l.Select(r => r.Exe.ToLowerInvariant() + "|" + r.Kind + "|" + r.Profile)); Save();
    }
}
