using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Error reports to the author, only after the user said yes (App.Cfg.Bugs == 1). What is in them: PRIVACY.md.
static class Bugs
{
    public const string Url = "https://azizx-bugs.pages.dev/report", Terms = "https://github.com/odam-0/azizx-pc-monitor/blob/main/TERMS.md";
    const int Most = 5; // in one run
    static int sent; static readonly object gate = new object();
    static string Kept { get { return Store.At("crash.txt"); } }
    public static Func<string, bool> Post = Web; // replaced by the tests

    static bool Web(string body)
    {
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(Url); r.Method = "POST"; r.ContentType = "application/json"; r.UserAgent = "PC-Monitor"; r.Timeout = r.ReadWriteTimeout = 30000;
            var b = Encoding.UTF8.GetBytes(body); using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); using (r.GetResponse()) return true;
        }
        // refused as wrong: sending it again would not help; anything else may work later
        catch (WebException e) { var a = e.Response as HttpWebResponse; return a != null && (int)a.StatusCode >= 400 && (int)a.StatusCode < 429; }
        catch (Exception) { return false; }
    }

    // Takes out everything that could tell whose computer it is: paths, names in quotes, programs, addresses, the names of user and computer.
    public static string Clean(string t)
    {
        t = Regex.Replace(t ?? "", "\"[^\"\r\n]*\"|«[^»\r\n]*»|[„“][^”“\r\n]*[”“]|(?<!\\w)['‘][^'’\r\n]*['’]", "<...>");
        t = Regex.Replace(t, @"(?:[A-Za-z]:|\\\\[^\s\\]+)[\\/][^\r\n:*?""<>|]*", "<path>"); t = Regex.Replace(t, @"https?://\S+", "<link>");
        t = Regex.Replace(t, @"[\w.+-]+@[\w-]+\.[\w.-]+", "<email>"); t = Regex.Replace(t, @"\S+\.(exe|dll)\b", "<file>", RegexOptions.IgnoreCase); t = Regex.Replace(t, @"\b(?:\d{1,3}\.){3}\d{1,3}\b", "<ip>");
        foreach (var own in new[] { Environment.UserName, Environment.MachineName, Environment.UserDomainName }) if (own.Length > 2) t = Regex.Replace(t, Regex.Escape(own), "<name>", RegexOptions.IgnoreCase);
        return t;
    }
    static string Cut(string t, int n) { return t.Length > n ? t.Substring(0, n) : t; }
    static string Quote(string t)
    {
        var b = new StringBuilder("\""); foreach (char c in t) if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < ' ') b.Append(c == '\n' ? "\\n" : c == '\r' ? "" : " "); else b.Append(c);
        return b.Append('"').ToString();
    }
    static string System_()
    {
        using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) { int n; int.TryParse(k == null ? "" : k.GetValue("CurrentBuildNumber") as string, out n); return "Windows " + (n >= 22000 ? "11" : "10") + " (" + n + ")"; }
    }
    public static string Body(Exception e, bool crash)
    {
        var what = new List<string>(); for (var x = e; x != null && what.Count < 4; x = x.InnerException) what.Add(x.GetType().FullName + " 0x" + x.HResult.ToString("X8") + ": " + Clean(x.Message));
        var last = e; while (last.InnerException != null) last = last.InnerException;
        return "{\"app\":\"pc-monitor\",\"version\":" + Quote(Updates.Mine.ToString(3)) + ",\"system\":" + Quote(System_()) + ",\"crash\":" + (crash ? "true" : "false") + ",\"error\":" + Quote(Cut(string.Join("\n", what), 500)) + ",\"stack\":" + Quote(Cut(Clean(last.StackTrace ?? e.StackTrace ?? ""), 1800)) + "}";
    }
    static Thread Go(Action a) { var t = new Thread(() => { try { a(); } catch (Exception) { } }, 262144) { IsBackground = true }; t.Start(); return t; }

    // An error the program got over. No connection is not an error of the program.
    public static void Error(Exception e)
    {
        if (App.Cfg.Bugs != 1 || e is WebException || Interlocked.Increment(ref sent) > Most) return;
        string body = Body(e, false); Go(() => Post(body));
    }
    // The program is about to end: written down first, then a short try. What did not get through goes at the next start.
    public static void Crash(Exception e)
    {
        if (App.Cfg.Bugs != 1 || e == null) return;
        try { string body = Body(e, true); Directory.CreateDirectory(Store.Dir); File.WriteAllText(Kept, body); Go(SendKept).Join(4000); } catch (Exception) { }
    }
    static void SendKept() { lock (gate) if (App.Cfg.Bugs == 1 && File.Exists(Kept) && Post(File.ReadAllText(Kept))) File.Delete(Kept); }
    public static Thread Start() { return Go(SendKept); }
    public static void Allow(bool yes) { App.Cfg.Bugs = yes ? 1 : 2; App.Save(); if (!yes) try { File.Delete(Kept); } catch (Exception) { } }

    public static void Watch()
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { var x = e.ExceptionObject as Exception; Log.Once("crash", "" + x); Crash(x); };
        Application.ThreadException += (s, e) => { Log.Once("window", e.Exception); using (var d = new ThreadExceptionDialog(e.Exception)) if (d.ShowDialog() == DialogResult.Abort) Application.Exit(); };
        Start();
    }
}

// Asked once. Closing the window without an answer means no.
class ReportQuestion : Form
{
    void Put(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); Controls.Add(c); }
    public ReportQuestion()
    {
        Ui.Frame(this); Text = "Azizx PC Monitor"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(440, 262); bool yes = false;
        Put(new Note { Text = L.T("Xato bo'lsa, hisobot yuborilsinmi?"), Font = Fit.F("Segoe UI Semibold", 15) }, 20, 16, 400, 32);
        Put(new Note { Text = L.T("Yuboriladi: xato matni, dastur va Windows versiyasi."), ForeColor = Ui.Muted }, 20, 56, 400, 40);
        Put(new Note { Text = L.T("Yuborilmaydi: isming, fayllar, o'yinlar ro'yxati, ekran rasmi."), ForeColor = Ui.Muted }, 20, 96, 400, 40);
        Put(new Note { Text = L.T("Keyin \"Umumiy\" sahifasida o'zgartirsa bo'ladi."), ForeColor = Ui.Muted, Font = Fit.F("Segoe UI", 9) }, 20, 136, 400, 22);
        Put(Ui.Button("Shartlar va maxfiylik", () => Updates.Open(Bugs.Terms)), 20, 166, 400, 34);
        Put(Ui.Button("Ha, yubor", () => { yes = true; Close(); }), 20, 208, 195, 38); Put(Ui.Button("Yo'q, yuborma", Close), 225, 208, 195, 38);
        FormClosed += (s, e) => Bugs.Allow(yes);
    }
}
