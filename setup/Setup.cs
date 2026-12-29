using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Azizx PC Monitor Setup")]
[assembly: AssemblyProduct("Azizx PC Monitor")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

// One file that installs, updates and removes PC Monitor. The program itself is inside as payload.zip.
//   PCMonitor-Setup.exe                 window
//   PCMonitor-Setup.exe /silent         install without questions; PawnIO only with /pawnio
//   uninstall.exe /uninstall [/silent]  remove
static class Work
{
    public const string Task = "PC Monitor", PawnUrl = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe",
        PawnHash = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032", UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PC Monitor";
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PC Monitor");
    static string Shortcut { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Azizx PC Monitor.lnk"); } }
    static string OldShortcut { get { return Path.Combine(Path.GetDirectoryName(Shortcut), "PC Monitor.lnk"); } } // its name up to 1.1

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformation(IntPtr server, int session, int what, out IntPtr buf, out int n);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
    static string Ask(int what)
    {
        IntPtr p; int n; if (!WTSQuerySessionInformation(IntPtr.Zero, Process.GetCurrentProcess().SessionId, what, out p, out n)) return "";
        try { return Marshal.PtrToStringUni(p); } finally { WTSFreeMemory(p); }
    }
    // Who is signed in; not always the account whose password was typed into the administrator prompt.
    public static string User()
    {
        string name = Ask(5), domain = Ask(7);
        return name == "" ? Environment.UserDomainName + "\\" + Environment.UserName : domain == "" ? name : domain + "\\" + name;
    }

    public static bool NetReady()
    {
        using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")) return k != null && Convert.ToInt32(k.GetValue("Release", 0)) >= 461808; // 4.7.2
    }
    public static bool HasPawn() { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO")) return k != null; }

    static dynamic Scheduler(out dynamic root) { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); root = s.GetFolder("\\"); return s; }
    public static bool AutoStart()
    {
        try { dynamic root; Scheduler(out root); return root.GetTask(Task).Definition.Triggers[1].Enabled; } catch (Exception) { return true; } // not installed yet
    }
    static void MakeTask(bool auto)
    {
        dynamic root, s = Scheduler(out root), d = s.NewTask(0); string user = User();
        d.Principal.UserId = user; d.Principal.LogonType = 3; d.Principal.RunLevel = 1; // the sensors need the highest rights the user has
        d.Settings.DisallowStartIfOnBatteries = false; d.Settings.StopIfGoingOnBatteries = false; d.Settings.ExecutionTimeLimit = "PT0S"; d.Settings.Priority = 7;
        d.Settings.RestartCount = 3; d.Settings.RestartInterval = "PT1M";
        dynamic t = d.Triggers.Create(9); t.UserId = user; t.Enabled = auto;
        dynamic a = d.Actions.Create(0); a.Path = Path.Combine(Dir, "PCMonitor.exe"); a.WorkingDirectory = Dir;
        root.RegisterTaskDefinition(Task, d, 6, null, null, 3);
    }
    static void StopRunning()
    {
        try { dynamic root; Scheduler(out root); root.GetTask(Task).Stop(0); } catch (Exception) { } // no task yet
        foreach (var name in new[] { "PCMonitor", "PresentMon" })
            foreach (var p in Process.GetProcessesByName(name))
                try { if (p.MainModule.FileName.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); } } catch (Exception) { } // already gone
    }
    static int Exec(string file, string args)
    {
        using (var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); return p.ExitCode; }
    }

    public static List<string> Unpack(Stream zip, string to)
    {
        var names = new List<string>(); string root = Path.GetFullPath(to).TrimEnd('\\') + "\\";
        using (var z = new ZipArchive(zip))
            foreach (var e in z.Entries.Where(x => x.Name != ""))
            {
                string path = Path.GetFullPath(Path.Combine(root, e.FullName)); if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(e.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(path)); names.Add(path);
                using (var from = e.Open()) using (var f = File.Create(path)) from.CopyTo(f);
            }
        return names;
    }
    public static Stream Payload() { return Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"); }

    // Returns a remark for the user, or "" when everything went well.
    public static string Install(bool auto, bool pawn, Action<string> say)
    {
        if (!NetReady()) throw new InvalidOperationException(L.T(".NET Framework 4.7.2 yoki yangirog'i kerak. Windows'ni yangilang."));
        string note = "";
        say("Eski nusxa to'xtatilmoqda..."); StopRunning();
        say("Fayllar yozilmoqda..."); using (var z = Payload()) Unpack(z, Dir);
        string me = Assembly.GetExecutingAssembly().Location, un = Path.Combine(Dir, "uninstall.exe");
        if (!string.Equals(me, un, StringComparison.OrdinalIgnoreCase)) File.Copy(me, un, true);
        if (pawn && !HasPawn())
        {
            say("PawnIO yuklanmoqda...");
            try { InstallPawn(); } catch (Exception e) { note = L.F("PawnIO o'rnatilmadi, CPU harorati ko'rinmaydi: {0}", e.Message); }
        }
        say("Sozlanmoqda...");
        MakeTask(auto);
        dynamic link = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(Shortcut);
        link.TargetPath = Path.Combine(Dir, "PCMonitor.exe"); link.WorkingDirectory = Dir; link.Save(); File.Delete(OldShortcut);
        using (var k = Registry.LocalMachine.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", "Azizx PC Monitor"); k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3)); k.SetValue("Publisher", "Aziz Works");
            k.SetValue("DisplayIcon", Path.Combine(Dir, "PCMonitor.exe")); k.SetValue("InstallLocation", Dir); k.SetValue("URLInfoAbout", "https://github.com/odam-0/azizx-pc-monitor");
            k.SetValue("UninstallString", "\"" + un + "\" /uninstall"); k.SetValue("QuietUninstallString", "\"" + un + "\" /uninstall /silent"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
        try { Exec(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "ngen.exe"), "install \"" + Path.Combine(Dir, "PCMonitor.exe") + "\" /silent"); } catch (Exception) { } // only makes the start faster
        dynamic root; Scheduler(out root); root.GetTask(Task).Run(null);
        return note;
    }
    public static bool HashIs(string file, string hash)
    {
        using (var f = File.OpenRead(file)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").Equals(hash, StringComparison.OrdinalIgnoreCase);
    }
    static void InstallPawn()
    {
        string file = Path.Combine(Dir, "PawnIO_setup.exe"); // in a folder only administrators can write to, so nobody can swap it after the check
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        try
        {
            using (var w = new WebClient()) w.DownloadFile(PawnUrl, file);
            if (!HashIs(file, PawnHash)) throw new InvalidDataException(L.T("yuklangan fayl kutilganidek emas"));
            int code = Exec(file, "-install -silent"); if (code != 0 && code != 3010) throw new InvalidOperationException("kod " + code);
        }
        finally { File.Delete(file); }
    }

    public static void Uninstall()
    {
        StopRunning();
        try { dynamic root; Scheduler(out root); root.DeleteTask(Task, 0); } catch (Exception) { }
        try { Exec(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "ngen.exe"), "uninstall \"" + Path.Combine(Dir, "PCMonitor.exe") + "\" /silent"); } catch (Exception) { }
        File.Delete(Shortcut); File.Delete(OldShortcut); Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
        // this very file is in the folder, so the folder goes a moment after it has closed
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c ping -n 4 127.0.0.1 >nul & rmdir /s /q \"" + Dir + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory });
    }
}

class SetupWindow : Form
{
    static readonly Color Bg = Color.FromArgb(0x1B, 0x1E, 0x24), Fg = Color.FromArgb(0xEC, 0xEF, 0xF3), Muted = Color.FromArgb(0xA3, 0xAC, 0xB8), Btn = Color.FromArgb(0x2C, 0x31, 0x3A), On = Color.FromArgb(0x1F, 0x5F, 0xA8);
    readonly Label state; readonly Button go, close;
    void Put(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); Controls.Add(c); }
    Button Make(string text, Color back) { var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = Fg }; b.FlatAppearance.BorderSize = 0; return b; }

    public SetupWindow(bool remove)
    {
        Fit.Grow(this);
        Text = L.T(remove ? "Azizx PC Monitor'ni o'chirish" : "Azizx PC Monitor o'rnatish"); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg; ForeColor = Fg; Font = Fit.F("Segoe UI", 10); ClientSize = new Size(460, remove ? 210 : 420);
        Put(new Label { Text = "Azizx PC Monitor " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3), Font = Fit.F("Segoe UI Semibold", 15) }, 17, 14, 426, 32);
        Put(new Label { ForeColor = Muted, Text = L.T(remove ? "Dastur va uning avtomatik ishga tushishi o'chiriladi. Sozlamalaringiz va o'yinlar tarixi qoladi." : "GPU, CPU, RAM, harorat va FPS ekran burchagida. O'yin yopilganda hisobot chiqaradi.") }, 20, 50, 420, 44);
        int y = 106; CheckBox auto = null, pawn = null;
        if (!remove)
        {
            auto = new CheckBox { Text = L.T("Kompyuter yonganda o'zi ishga tushsin"), Checked = Work.AutoStart() }; Put(auto, 20, y, 420, 26);
            bool has = Work.HasPawn();
            pawn = new CheckBox { Text = L.T(has ? "PawnIO drayveri bor" : "PawnIO drayverini ham o'rnatish (tavsiya qilinadi)"), Checked = true, Enabled = !has }; Put(pawn, 20, y + 34, 420, 26);
            Put(new Label { ForeColor = Muted, Font = Fit.F("Segoe UI", 9), Text = L.T("CPU harorati, vatti va ventilyatorlarni o'qish uchun kerak. Bu ochiq kodli alohida dastur (pawnio.eu), rasmiy sahifasidan yuklanadi (internet kerak). Usiz qolgan hamma narsa ishlaydi.") }, 38, y + 62, 402, 56);
            y += 134;
        }
        state = new Label { ForeColor = Muted, Text = remove ? "" : L.F("Joyi: {0}", Work.Dir) }; Put(state, 20, y, 420, 46);
        go = Make(L.T(remove ? "O'chirish" : "O'rnatish"), On); Put(go, 20, y + 52, 280, 38); AcceptButton = go;
        close = Make(L.T("Yopish"), Btn); Put(close, 310, y + 52, 130, 38); close.Click += (s, e) => Close();
        if (!remove)
        {
            Put(new Label { ForeColor = Muted, Font = Fit.F("Segoe UI", 9), Text = L.T("O'rnatish bilan foydalanish shartlariga rozi bo'lasiz. Xato hisoboti faqat keyin \"Ha\" desangiz yuboriladi.") }, 20, y + 98, 420, 40);
            var terms = new LinkLabel { Text = L.T("Shartlar va maxfiylik"), Font = Fit.F("Segoe UI", 9), LinkColor = Color.FromArgb(0x7D, 0xB8, 0xFF), ActiveLinkColor = Fg }; Put(terms, 20, y + 140, 420, 22);
            terms.LinkClicked += (s, e) => { try { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"https://github.com/odam-0/azizx-pc-monitor/blob/main/TERMS.md\""); } catch (Exception) { } }; // through Explorer: without administrator rights
        }
        Load += (o, x) => { foreach (Control c in Controls) if (c.Text != "") c.Font = Fit.Choose(c.Text, c.Font, new Size(c.Width - (c is CheckBox ? 20 : c is Button ? 10 : 0), c.Height), c is Label && c.Height > 34 * Fit.K, false); }; // after the window was scaled for the screen
        bool busy = false; FormClosing += (s, e) => e.Cancel = busy;
        go.Click += (s, e) =>
        {
            bool a = auto != null && auto.Checked, p = pawn != null && pawn.Checked && pawn.Enabled;
            busy = true; go.Enabled = close.Enabled = false; Action<string> say = t => BeginInvoke(new Action(() => state.Text = L.T(t)));
            var th = new Thread(() =>
            {
                string end;
                try { if (remove) { Work.Uninstall(); end = L.T("O'chirildi."); } else { string note = Work.Install(a, p, say); end = note == "" ? L.T("Tayyor. Panel ekranning o'ng tepasida.") : L.F("O'rnatildi. {0}", note); } }
                catch (Exception x) { end = L.F("Bo'lmadi: {0}", x.Message); BeginInvoke(new Action(() => go.Enabled = true)); }
                BeginInvoke(new Action(() => { busy = false; state.Text = end; state.ForeColor = Fg; close.Enabled = true; close.Focus(); }));
            }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA); th.Start();
        };
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        L.Use(L.Saved(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PC Monitor")));
        Func<string, bool> has = a => args.Any(x => x.Equals(a, StringComparison.OrdinalIgnoreCase));
        if (has("/silent"))
            try { if (has("/uninstall")) Work.Uninstall(); else if (Work.Install(Work.AutoStart(), has("/pawnio"), t => { }) != "") return 2; return 0; }
            catch (Exception e) { try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "PCMonitor-Setup.log"), e.ToString()); } catch (Exception) { } return 1; }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(Fit.R != 1);
        Application.Run(new SetupWindow(has("/uninstall")));
        return 0;
    }
}
