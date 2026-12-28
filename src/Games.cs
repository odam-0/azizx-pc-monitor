using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

// Frame times of one game in 0.05 ms steps, so hours of play need no more memory than a minute.
class FrameStats
{
    readonly int[] steps = new int[20001];
    double sum; public int Count { get; private set; }
    public void Add(double sec)
    {
        if (sec <= 0 || sec > 1) return; // longer than a second is a pause (loading, Alt+Tab), not a frame
        steps[Math.Min(steps.Length - 1, (int)(sec * 20000))]++; sum += sec; Count++;
    }
    public float Average { get { return Count < 2 ? float.NaN : (float)(Count / sum); } }
    // FPS that only this share of frames was slower than
    public float Low(double share)
    {
        long left = (long)(Count * share); if (left < 1) return float.NaN;
        for (int i = steps.Length - 1; i >= 0; i--) { left -= steps[i]; if (left <= 0) return 20000f / (i + 0.5f); }
        return float.NaN;
    }
}

class Stat
{
    double sum; int n; public float Max = float.NaN;
    public void Add(float v) { if (float.IsNaN(v)) return; sum += v; n++; if (!(Max >= v)) Max = v; }
    public float Average { get { return n == 0 ? float.NaN : (float)(sum / n); } }
}

// One line of sessions.csv; field names are the column names.
class GameReport
{
    public string Game = "", Exe = "", Start = "";
    public int Seconds, Played;                         // from start to exit, and with the game in front
    public float Fps = float.NaN, Low1 = float.NaN, Low01 = float.NaN, Cpu = float.NaN, CpuTemp = float.NaN, CpuTempMax = float.NaN, Gpu = float.NaN, GpuTemp = float.NaN, GpuTempMax = float.NaN,
        Ram = float.NaN, Vram = float.NaN, Watts = float.NaN, Kwh = float.NaN;

    static string FileName { get { return Store.At("sessions.csv"); } }
    static string Quote(string s) { return s.IndexOfAny(new[] { ',', '"' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\""; }
    public static List<string> Split(string line)
    {
        var l = new List<string>(); var s = new StringBuilder(); bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"') { if (q && i + 1 < line.Length && line[i + 1] == '"') { s.Append('"'); i++; } else q = !q; }
            else if (c == ',' && !q) { l.Add(s.ToString()); s.Clear(); }
            else s.Append(c);
        }
        l.Add(s.ToString()); return l;
    }
    public void Append()
    {
        try
        {
            Directory.CreateDirectory(Store.Dir);
            if (!File.Exists(FileName)) File.WriteAllText(FileName, string.Join(",", Store.Names(this)) + Environment.NewLine, new UTF8Encoding(true));
            File.AppendAllText(FileName, string.Join(",", Store.Values(this).Select(Quote)) + Environment.NewLine, Encoding.UTF8);
        }
        catch (Exception e) { Log.Once("report-save", e); }
    }
    public static List<GameReport> History()
    {
        var l = new List<GameReport>();
        try
        {
            if (!File.Exists(FileName)) return l;
            var lines = File.ReadAllLines(FileName, Encoding.UTF8); var names = Split(lines[0]);
            foreach (var line in lines.Skip(1))
            {
                var v = Split(line); if (v.Count < names.Count) continue;
                var r = new GameReport(); for (int i = 0; i < names.Count; i++) Store.Set(r, names[i], v[i]);
                l.Add(r);
            }
        }
        catch (Exception e) { Log.Once("report-load", e); }
        l.Reverse(); return l;
    }
}

// The window in front, as far as deciding "is this a game" needs it.
struct Front { public int Pid; public string Path, Title; public bool Full; }

static class GameRules
{
    static readonly string[] Folders = { @"\steamapps\common\", @"\epic games\", @"\riot games\", @"\gog games\", @"\gog galaxy\games\", @"\xboxgames\", @"\ubisoft game launcher\games\", @"\ea games\", @"\origin games\", @"\rockstar games\", @"\roblox\versions\" };
    // full screen does not make these a game
    static readonly HashSet<string> Never = new HashSet<string>(("explorer dwm searchhost shellexperiencehost startmenuexperiencehost lockapp applicationframehost textinputhost screenclippinghost snippingtool taskmgr pcmonitor " +
        "chrome msedge brave firefox opera vivaldi browser yandex arc zen librewolf waterfox iexplore vlc mpc-hc mpc-hc64 mpc-be64 potplayer potplayermini potplayermini64 mpv kmplayer wmplayer video.ui microsoft.media.player " +
        "obs64 obs32 powerpnt winword excel acrobat code devenv rider64 idea64 pycharm64 unity unityhub unrealeditor blender photoshop afterfx resolve premiere mstsc anydesk teamviewer parsecd zoom teams ms-teams discord telegram whatsapp spotify " +
        "windowsterminal cmd powershell pwsh conhost mintty steam steamwebhelper epicgameslauncher epicwebhelper galaxyclient battle.net eadesktop ubisoftconnect upc riotclientservices riotclientux leagueclient leagueclientux leagueclientuxrender rockstar-games-launcher socialclubhelper wallpaper32 wallpaper64 ui32 ui64 vmware virtualboxvm").Split(' '));
    static readonly string WinDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\";
    static readonly string[] Helpers = { "launcher", "crash", "setup", "unins", "install", "updater", "redist", "helper", "anticheat" };

    // 2 = certainly a game, 1 = only if it fills the screen and draws frames, 0 = no
    public static int Judge(Front f)
    {
        if (string.IsNullOrEmpty(f.Path)) return 0;
        string name = Path.GetFileNameWithoutExtension(f.Path).ToLowerInvariant(), path = f.Path.ToLowerInvariant();
        int kind = App.Rule(name + ".exe").Kind; if (kind != 0) return kind == 1 ? 2 : 0;
        if (Never.Contains(name) || Helpers.Any(name.Contains) || path.StartsWith(WinDir)) return 0;
        if (Folders.Any(path.Contains) || name.EndsWith("-shipping")) return 2;
        if (name.StartsWith("java") && (f.Title ?? "").StartsWith("Minecraft")) return 2;
        try { if (File.Exists(Path.Combine(Path.GetDirectoryName(f.Path), "UnityPlayer.dll"))) return 2; } catch (Exception) { }
        return KnownToWindows(path) ? 2 : f.Full ? 1 : 0;
    }
    static bool KnownToWindows(string path) // the list Windows Game Bar keeps
    {
        try
        {
            using (var all = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
                if (all != null) foreach (var id in all.GetSubKeyNames())
                    using (var k = all.OpenSubKey(id))
                        if (string.Equals(k == null ? null : k.GetValue("MatchedExeFullPath") as string, path, StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch (Exception e) { Log.Once("gameconfigstore", e); }
        return false;
    }
    public static string NameOf(Front f)
    {
        int i = f.Path.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase);
        if (i >= 0) { var rest = f.Path.Substring(i + 18).Split('\\'); if (rest.Length > 1) return rest[0]; }
        try
        {
            var v = FileVersionInfo.GetVersionInfo(f.Path);
            foreach (var s in new[] { v.ProductName, v.FileDescription }) if (!string.IsNullOrWhiteSpace(s) && !s.StartsWith("Unreal") && !s.Contains("BootstrapPackagedGame") && !s.StartsWith("Java")) return s.Trim();
        }
        catch (Exception) { }
        return !string.IsNullOrWhiteSpace(f.Title) && f.Title.Length < 60 ? f.Title.Trim() : Path.GetFileNameWithoutExtension(f.Path);
    }
}

class Session
{
    public int Pid; public string Name, Exe; public DateTime Start; public int Played; public IntPtr Handle;
    public readonly Dictionary<string, FrameStats> Frames = new Dictionary<string, FrameStats>(); // one per swap chain; the busiest is the game
    public readonly Stat Fps = new Stat(), Cpu = new Stat(), CpuTemp = new Stat(), Gpu = new Stat(), GpuTemp = new Stat(), Ram = new Stat(), Vram = new Stat(), Watts = new Stat();

    public void Sample(Readings r)
    {
        Played++;
        Fps.Add(r.Fps); Cpu.Add(r.Cpu); CpuTemp.Add(r.CpuTemp); Gpu.Add(r.Gpu); GpuTemp.Add(r.GpuTemp); Ram.Add(r.RamTotal - r.RamFree); Vram.Add(r.VramTotal - r.VramFree);
        Watts.Add(float.IsNaN(r.CpuPower) ? r.GpuPower : float.IsNaN(r.GpuPower) ? r.CpuPower : r.CpuPower + r.GpuPower);
    }
    public FrameStats Best() { lock (Frames) return Frames.Values.OrderByDescending(f => f.Count).FirstOrDefault() ?? new FrameStats(); }
    public GameReport Finish(DateTime end)
    {
        var f = Best(); float w = Watts.Average;
        return new GameReport
        {
            Game = Name, Exe = Exe, Start = Start.ToString("yyyy-MM-dd HH:mm"), Seconds = (int)(end - Start).TotalSeconds, Played = Played,
            Fps = f.Count > 1 ? f.Average : Fps.Average, Low1 = f.Low(0.01), Low01 = f.Low(0.001),
            Cpu = Cpu.Average, CpuTemp = CpuTemp.Average, CpuTempMax = CpuTemp.Max, Gpu = Gpu.Average, GpuTemp = GpuTemp.Average, GpuTempMax = GpuTemp.Max,
            Ram = Ram.Max, Vram = Vram.Max, Watts = w, Kwh = w * Played / 3600000f
        };
    }
}

// Follows the window in front once a second: a game that stays there becomes a session, and the session ends when its process does.
class GameWatch
{
    public readonly List<Session> Sessions = new List<Session>();
    public Session Now;                                 // the session whose game is in front
    public Action<Session> Started = s => { };
    public Action<Session, GameReport> Ended = (s, r) => { };
    readonly Sensors sensors; int candidate, seconds; Front front; int judged;

    public GameWatch(Sensors s) { sensors = s; }

    public static Front Look(int lastPid, Front last)
    {
        var h = Native.GetForegroundWindow(); uint pid; Native.GetWindowThreadProcessId(h, out pid);
        var f = new Front { Pid = (int)pid, Path = pid == lastPid ? last.Path : PathOf((int)pid) };
        var t = new StringBuilder(200); Native.GetWindowText(h, t, 200); f.Title = t.ToString();
        Native.Rect r;
        if (pid != 0 && Native.GetWindowRect(h, out r))
        {
            var b = Screen.FromHandle(h).Bounds; // a window with a title bar is only maximised
            f.Full = r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom && (Native.GetWindowLong(h, -16) & 0xC00000) != 0xC00000;
        }
        return f;
    }
    static string PathOf(int pid)
    {
        var h = Native.OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return "";
        try { var s = new StringBuilder(1024); int n = 1024; return Native.QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; }
        finally { Native.CloseHandle(h); }
    }
    static DateTime StartOf(IntPtr h)
    {
        long a, b, c, d; return Native.GetProcessTimes(h, out a, out b, out c, out d) ? DateTime.FromFileTime(a) : DateTime.Now;
    }
    static bool Alive(Session s) { int code; return s.Handle != IntPtr.Zero && Native.GetExitCodeProcess(s.Handle, out code) && code == 259; }

    public void Tick()
    {
        if (!App.Cfg.Watch) { while (Sessions.Count > 0) Close(Sessions[0], false); sensors.Record(null); sensors.NeedFps = false; Now = null; return; }
        Step(Look(front.Pid, front), DateTime.Now, Alive, pid => Native.OpenProcess(0x1000, false, pid), StartOf);
    }

    public void Step(Front f, DateTime now, Func<Session, bool> alive, Func<int, IntPtr> open, Func<IntPtr, DateTime> started)
    {
        foreach (var s in Sessions.ToList()) if (!alive(s)) Close(s, true, now);
        Now = Sessions.Find(s => s.Pid == f.Pid);
        if (f.Pid != front.Pid || f.Full != front.Full || f.Title != front.Title) judged = GameRules.Judge(f);
        front = f;
        if (Now == null && judged > 0)
        {
            if (candidate != f.Pid) { candidate = f.Pid; seconds = 0; }
            seconds++; sensors.NeedFps = true;
            // an unknown full-screen program must also draw frames for a while
            if (judged == 2 ? seconds >= 5 : seconds >= 15 && sensors.R.Fps >= 20)
            {
                var h = open(f.Pid);
                Now = new Session { Pid = f.Pid, Handle = h, Exe = Path.GetFileName(f.Path), Name = GameRules.NameOf(f), Start = started(h) };
                Sessions.Add(Now); Started(Now);
            }
        }
        else if (Now == null) { candidate = 0; sensors.NeedFps = false; }
        if (Now != null) { sensors.NeedFps = true; Now.Sample(sensors.R); }
        sensors.Record(Now);
    }
    void Close(Session s, bool report, DateTime now = default(DateTime))
    {
        Sessions.Remove(s); if (s.Handle != IntPtr.Zero) Native.CloseHandle(s.Handle);
        // under a minute it was a launcher or a false start
        Ended(s, report && s.Played >= 30 && (now - s.Start).TotalSeconds >= 60 ? s.Finish(now) : null);
    }
    // The user said this program is not a game.
    public void Forget(string exe) { var r = App.Rule(exe); r.Kind = 2; App.SetRule(r); foreach (var s in Sessions.Where(x => x.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)).ToList()) Close(s, false); judged = 0; }
    public void Rejudge() { front = new Front(); }
}

partial class Sensors
{
    public volatile bool NeedFps;                       // the game watcher needs frames even when no FPS row is shown
    volatile Session recording;
    public void Record(Session s) { recording = s; }
    void Frame(string pid, string chain, double gap)
    {
        var s = recording; if (s == null || pid != s.Pid.ToString()) return;
        lock (s.Frames) { FrameStats f; if (!s.Frames.TryGetValue(chain, out f)) s.Frames[chain] = f = new FrameStats(); f.Add(gap); }
    }
}
