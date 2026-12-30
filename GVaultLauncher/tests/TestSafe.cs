using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--launch safe": damaged files, the switch for everything online, and which version is newer. "safe-Tiles", "safe-Sky-Arabic", ...: how
    /// the questions, the settings and the empty pages look then. Nothing here asks a real website, but for the last lines of "safe-live".
    /// </summary>
    static partial class SelfTest
    {
        static int RunSafe(LibraryStore store, string launch)
        {
            string[] p = launch.Split('-');
            if (p.Length == 1) { SafeFiles(); SafeOnline(); SafeVersions(); PlainNames(); return Finish(); }
            if (p[1] == "live") { SafeLive(); return Finish(); }
            string look = p[1] == "Still" ? "Still water" : p[1] == "Shizuka" ? "Shizuka Night" : p[1];
            store.Load();
            Settings o = store.Settings;
            o.SetUp = true; o.Theme = look; o.Language = p.Contains("Arabic") ? "Arabic" : "English"; o.PlayerName = "Player"; o.ToldVersion = null;
            Lang.Use(o.Language);
            Lang.Missing.Clear();
            foreach (string f in Directory.Exists(Paths.Cache) ? Directory.GetFiles(Paths.Cache, "news_*") : new string[0]) File.Delete(f);
            o.Online = Net.Online = false;
            int before = Net.Asked;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            then(1500, () => shell.Go("Hub"));
            then(1800, () => { Screen("1-hub-off"); if (look == "Shizuka Night") Check("the text is beside the picture of her", Within(shell.Studio().note, 340, 1110)); shell.Go("Store"); });
            then(1800, () => { Screen("2-store-off"); shell.Go("Games"); shell.Art.QueueMissing(); shell.Music.QueueMissing(); });
            then(1500, () => { Check("offline, no website was asked: " + (Net.Asked - before), Net.Asked == before); store.Trouble = Lang.F("{0}: G-Port went back to the copy of {1}.", Lang.T("Your library"), Lang.Date(DateTime.Now)) + "\n" + Lang.F("{0}: no good copy was left, so it starts anew.", Lang.T("Your play history")); shell.TellTrouble(); });
            then(700, () => { Screen("3-damaged"); Check("it is told once", store.Trouble == null && shell.Front is Ask); shell.Send(Nav.Back); });
            then(500, () => { Updates.Newer = "4.9.0"; shell.TellUpdate("4.9.0"); });
            then(900, () => { Screen("4-told"); Check("the version is told once", o.ToldVersion == "4.9.0"); shell.MainMenu(); });
            then(700, () => { Sheet m = shell.Front as Sheet; Screen("5-menu"); Check("it is in the menu", m != null && m.Items.Any(x => x.Value == "4.9.0")); Check("the message is beside the menu", shell.toasts.ActualWidth > 0 && Within(shell.toasts, 0, 1200)); shell.Send(Nav.Back); });
            then(500, () => shell.AskUpdate());
            then(700, () => { Screen("6-ask"); Check("a question", shell.Front is Ask); shell.Send(Nav.Back); });
            then(500, () => { if (look == "Shizuka Night") shell.Studio().OpenSettings("System", null); else shell.Push(new SettingsScreen(shell, "System", 0)); });
            then(1700, () => { Screen("7-system"); shell.Close(); });
            shell.Loaded += delegate { shell.Send(Nav.Accept); InTurn(0, steps.ToArray()); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>Is it between these two lines of the 1920 wide window? In Arabic they are counted from the right.</summary>
        static bool Within(FrameworkElement e, double from, double to)
        {
            double wide = shell.PointToScreen(new Point(0, 0)).X - shell.PointToScreen(new Point(shell.ActualWidth, 0)).X;
            double zero = Math.Min(shell.PointToScreen(new Point(0, 0)).X, shell.PointToScreen(new Point(shell.ActualWidth, 0)).X), one = Math.Abs(wide) / 1920;
            double a = (e.PointToScreen(new Point(0, 0)).X - zero) / one, b = (e.PointToScreen(new Point(e.ActualWidth, 0)).X - zero) / one;
            double left = Math.Min(a, b), right = Math.Max(a, b);
            if (Lang.Rtl) { double l = 1920 - right; right = 1920 - left; left = l; }
            report.AppendLine("note  from " + (int)left + " to " + (int)right);
            return left >= from && right <= to;
        }

        static LibraryStore Again() { LibraryStore s = new LibraryStore(); s.Load(); return s; }
        static void Wreck(string f) { File.WriteAllBytes(f, new byte[400]); } // what a power cut leaves: only zeros

        static void SafeFiles()
        {
            Paths.Data = Path.Combine(dir, "safe files");
            if (Directory.Exists(Paths.Data)) Directory.Delete(Paths.Data, true);
            string lib = Paths.Library, bad = Path.Combine(Paths.Data, "damaged"), kept = Path.Combine(Paths.Data, "backups");
            LibraryStore s = Again();
            Check("a new user: nothing to tell", s.Trouble == null && s.Games.Count == 0 && !Directory.Exists(bad) && !Directory.Exists(kept));
            s.Games.Add(new Game { Id = "a", Title = "Game \u0644\u0639\u0628\u0629", PlaySeconds = 1000, Favorite = true });
            s.SaveLibrary(); s.SaveSettings(); s.AddPlay(s.Games[0], 60);
            s = Again();
            string today = Path.Combine(kept, "library " + DateTime.Now.ToString("yyyy-MM-dd") + ".json");
            Check("read again, and a copy of the day is kept", s.Trouble == null && s.Games.Count == 1 && s.Games[0].Title.EndsWith("\u0629") && File.Exists(today));

            s.Games[0].PlaySeconds = 2000; s.SaveLibrary();
            Wreck(lib);
            s = Again();
            Check("library damaged: the copy beside it is used, and it is told", s.Games.Count == 1 && s.Games[0].Favorite && s.Trouble != null);
            Check("the damaged file is kept", Directory.GetFiles(bad).Length == 1 && new FileInfo(Directory.GetFiles(bad)[0]).Length == 400);
            s = Again();
            Check("the next start is quiet", s.Trouble == null && s.Games.Count == 1);

            s.SaveLibrary(); Wreck(lib); File.WriteAllText(lib + ".bak", "[{\"Id\":\"a\",\"Ti");
            s = Again();
            Check("both damaged: the copy of the day is used", s.Games.Count == 1 && s.Games[0].PlaySeconds == 1000 && s.Trouble != null && Directory.GetFiles(bad).Length == 3);
            Check("and it is in its place at once", File.Exists(lib) && Again().Trouble == null);

            File.WriteAllText(Path.Combine(kept, "library 2099-01-01.json"), "{{{");
            Wreck(lib); File.Delete(lib + ".bak");
            Check("a damaged copy is passed over", Again().Games.Count == 1);

            Wreck(lib); File.Delete(lib + ".bak"); foreach (string f in Directory.GetFiles(kept, "library*")) File.Delete(f);
            s = Again();
            Check("nothing good left: told, and the damaged file is still there", s.Games.Count == 0 && s.Trouble != null && Directory.GetFiles(bad).Length == 5);

            Wreck(Paths.Settings); File.Delete(Paths.Settings + ".bak"); foreach (string f in Directory.GetFiles(kept, "settings*")) File.Delete(f);
            s = Again();
            Check("settings lost: the usual ones, and G-Port opens", s.Trouble != null && s.Settings.Theme == "Classic" && s.Settings.ExtraFolders != null);

            s.Games.Add(new Game { Id = "b", Title = "B" }); s.SaveLibrary();
            using (File.Open(lib, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Waited = System.Threading.Tasks.Task.Run(() => Again());
                System.Threading.Thread.Sleep(300);
            }
            s = Waited.Result;
            Check("open in another program for a moment: waited for, not damaged", s.Trouble == null && s.Games.Count == 1);

            for (int i = 1; i < 12; i++) File.WriteAllText(Path.Combine(kept, "library 2020-01-" + i.ToString("00") + ".json"), "[]");
            foreach (string f in Directory.GetFiles(kept, "library " + DateTime.Now.ToString("yyyy") + "*")) File.Delete(f);
            Again();
            string[] left = Directory.GetFiles(kept, "library*").Select(Path.GetFileName).ToArray();
            Check("seven days are kept: " + left.Length, left.Length == 7 && !left.Contains("library 2020-01-01.json"));
            foreach (string f in new[] { lib, lib + ".bak" }) File.Delete(f);
            s = Again();
            Check("taken away by the user: it does not come back", s.Games.Count == 0 && s.Trouble == null);
        }
        static System.Threading.Tasks.Task<LibraryStore> Waited;

        static void SafeOnline()
        {
            Settings o = Json.New().Deserialize<Settings>("{\"OnlineArt\":true,\"OnlineMusic\":false}");
            Check("settings from before: online as it was", o.Online && o.ArtOnline && !o.MusicOnline);
            o.Online = false;
            Check("off is off for all", !o.ArtOnline && !o.MusicOnline && Json.New().Deserialize<Settings>(Json.New().Serialize(o)).Online == false);

            // A website of our own, on this PC.
            TcpListener web = new TcpListener(IPAddress.Loopback, 0);
            web.Start();
            string url = "http://127.0.0.1:" + ((IPEndPoint)web.LocalEndpoint).Port + "/";
            int came = 0;
            System.Threading.Thread t = new System.Threading.Thread(() =>
            {
                try
                {
                    while (true)
                        using (TcpClient c = web.AcceptTcpClient())
                        {
                            came++;
                            c.GetStream().Read(new byte[4000], 0, 4000);
                            byte[] b = System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nhi");
                            c.GetStream().Write(b, 0, b.Length);
                        }
                }
                catch (SocketException) { }
            }) { IsBackground = true };
            t.Start();
            Net.Online = true;
            Check("on: the page comes", Net.Text(url) == "hi" && came == 1);
            Net.Online = false;
            bool refused = false;
            try { Net.Text(url); } catch (WebException) { refused = true; }
            Check("off: nothing leaves this PC", refused && came == 1);
            Check("off: no offers", Feeds.Store("specials").Count == 0);
            Net.Online = true;
            web.Stop();
        }

        static void SafeVersions()
        {
            foreach (string[] x in new[] { new[] { "v4.0.2", "4.0.1", "4.0.2" }, new[] { "4.10.0", "4.9.0", "4.10.0" }, new[] { "v5.0", "4.0.1", "5.0" }, new[] { "v4.0.1", "4.0.1", "" }, new[] { "v4.0", "4.0.0", "" }, new[] { "v4.0.0", "4.0.1", "" }, new[] { "v4.1.0-beta", "4.0.1", "" }, new[] { null, "4.0.1", "" }, new[] { "v99999999999.1", "4.0.1", "" } })
                Check("release " + x[0] + ", mine " + x[1] + ": " + (x[2] == "" ? "nothing new" : x[2]), Updates.Above(x[0], x[1]) == x[2]);
        }

        static void SafeLive()
        {
            Net.Online = true;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string tag = Json.Str(Net.Json("https://api.github.com/repos/NOT-DNO/G-Port/releases/latest"), "tag_name");
            Check("GitHub answers: " + tag, tag != null);
            Check("an older G-Port would hear of it", Updates.Above(tag, "3.0.0") != "");
        }
    }
}
