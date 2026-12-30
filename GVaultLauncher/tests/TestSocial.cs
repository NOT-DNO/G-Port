using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch social-Tiles", "social-Sky-Arabic", ...: the Steam status, the bell and the clock with the date. "social-logic": how they decide.</summary>
    static partial class SelfTest
    {
        static NewsItem Story(string title, double hours) { return new NewsItem { Title = title, Link = "link of " + title, From = "Eurogamer", When = DateTime.UtcNow.AddHours(-hours) }; }

        static int RunSocial(LibraryStore store, string launch)
        {
            store.Load();
            string[] p = launch.Split('-'); if (p[1] == "Still") p[1] = "Still water"; // a name with a space would be cut
            bool live = p[1] == "live", logic = p[1] == "logic" || live;
            Settings o = store.Settings;
            o.SetUp = true; o.Theme = logic ? "Tiles" : p[1]; o.Color = "Gold"; o.Language = p.Contains("Arabic") ? "Arabic" : "English"; o.PlayerName = "Player";
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { shell.Send(Nav.Accept); Ui.After(1500, () => { Check("the theme " + p[1], logic || Theme.LookOf(shell.Settings.Theme) == p[1]); if (live) Asked(); else if (logic) { Decide(); shell.Close(); } else SocialPages(); }); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void SocialPages()
        {
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            then(100, () => { SteamStatus.Online = false; shell.TickFront(); });
            then(500, () => { Screen("s-1-offline"); Check("nothing rings yet", !shell.Bell.Any); SteamStatus.Online = true;
                shell.Bell.News("latest", new List<NewsItem> { Story("A large open world is shown for the first time, and it looks better than anyone thought", 2), Story("The best games of the winter", 5), Story("Old news", 40) });
                shell.Bell.Shop("specials", new List<StoreItem> { new StoreItem { Id = "1", Name = "Baldur's Gate 3", Price = "$38.99", Discount = 35 } });
                shell.Bell.Shop("specials", new List<StoreItem> { new StoreItem { Id = "1", Name = "Baldur's Gate 3", Price = "$38.99", Discount = 35 }, new StoreItem { Id = "2", Name = "ELDEN RING", Price = "$38.99", Discount = 35 } });
                shell.TickFront(); });
            then(500, () => { Screen("s-2-online"); shell.Bell.Open(); });
            {
                then(700, () => { Sheet m = shell.Front as Sheet; Check("the bell opens the messages: " + (m == null ? 0 : m.Items.Count), m != null && m.Items.Count == 3 && m.Items.All(x => x.Value == Lang.T("New"))); Check("and they are read", !shell.Bell.Any); Screen("s-3-messages"); shell.Send(Nav.Accept); });
                then(1500, () => { Check("a message leads to its page: " + shell.Front.GetType().Name, shell.Front.GetType().Name.EndsWith("Hub") || shell.Front.GetType().Name.EndsWith("Store") || shell.Front.GetType().Name == "StoreScreen"); Screen("s-4-page"); });
            }
            foreach (string at in new[] { "Hub", "Library", "Store" }) { string place = at; then(100, () => shell.Go(place)); then(1300, () => Screen("s-5-" + place)); }
            then(100, () => { shell.Go("Games"); shell.OpenSettings(); });
            then(1300, () => { Screen("s-6-settings"); shell.GoBack(); shell.Push(new GameScreen(shell, shell.VisibleGames().First(x => !x.IsApp))); });
            then(1500, () => { Screen("s-7-game"); shell.Close(); });
            InTurn(0, steps.ToArray());
        }

        /// <summary>"social-live": the bell asks the real feeds by itself.</summary>
        static void Asked()
        {
            string f = Path.Combine(Paths.Data, "notices.json");
            Check("nothing kept yet", !File.Exists(f));
            shell.Bell.Ask();
            WaitFor(() => File.Exists(f) && new[] { "latest", "specials", "new_releases" }.All(File.ReadAllText(f).Contains), 30, ok =>
            {
                Check("the news, the offers and the new releases came", ok);
                report.AppendLine("note  messages from today: " + shell.Bell.All.Count + ", all from the hub: " + shell.Bell.All.All(n => n.Page == "Hub") + "; seen: " + new System.Text.RegularExpressions.Regex("specials |new_releases |http").Matches(File.ReadAllText(f)).Count);
                shell.Close();
            });
        }

        static void Decide()
        {
            Check("who had Shizuka Night gets Classic", Theme.LookOf("Shizuka Night") == "Classic" && Theme.Looks.Length == 5);
            // Steam: a program with its name that really runs, one with another name, one that has gone, and the offline mode.
            string exe = Path.Combine(dir, "steam.exe"), folder = Path.Combine(dir, "steam folder");
            File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe, true);
            Directory.CreateDirectory(Path.Combine(folder, "config"));
            using (Process s = Process.Start(new ProcessStartInfo(exe, "-n 60 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }))
            {
                Check("signed in and running: online", SteamStatus.Is(5, s.Id, null) && SteamStatus.Is(5, s.Id, folder));
                Check("running, but nobody signed in", !SteamStatus.Is(0, s.Id, folder));
                File.WriteAllText(Path.Combine(folder, "config", "loginusers.vdf"), "\"users\"\n{\n\t\"76561197960265733\"\n\t{\n\t\t\"PersonaName\"\t\t\"x\"\n\t\t\"WantsOfflineMode\"\t\t\"1\"\n\t}\n}\n");
                Check("in the offline mode", !SteamStatus.Is(5, s.Id, folder));
                Check("somebody else's offline mode does not matter", SteamStatus.Is(6, s.Id, folder));
                int id = s.Id; s.Kill(); s.WaitForExit();
                Check("Steam closed, its note still there: not online", !SteamStatus.Is(5, id, null));
            }
            Check("another program with that number", !SteamStatus.Is(5, Process.GetCurrentProcess().Id, null));

            // The bell
            Notices b = shell.Bell;
            b.News("latest", new List<NewsItem> { Story("today", 3), Story("two days old", 48) });
            Check("the first time only what is from today", b.All.Count == 1 && b.Any && b.All[0].Title == "today");
            b.News("latest", new List<NewsItem> { Story("today", 3) });
            Check("nothing twice", b.All.Count == 1);
            b.News("latest", null); b.News("latest", new List<NewsItem>()); b.Shop("specials", null);
            Check("without internet nothing happens", b.All.Count == 1);
            b.Read("Store"); Check("the store was opened: the news is still new", b.Any);
            b.Read("Hub"); Check("the hub was opened: read", !b.Any && b.All.Count == 1);
            b.News("latest", new List<NewsItem> { Story("fresh", 1), Story("today", 3) });
            Check("a new story rings", b.Any && b.All.Count(n => n.New) == 1 && b.All[0].Title == "fresh");
            Func<string, int, StoreItem> offer = (id, less) => new StoreItem { Id = id, Name = "Game " + id, Price = "$5", Discount = less };
            b.Shop("specials", new List<StoreItem> { offer("1", 20), offer("2", 30) });
            Check("the offers that are there at first do not ring", b.All.All(n => n.Page == "Hub"));
            b.Shop("specials", new List<StoreItem> { offer("1", 20), offer("2", 60) });
            Check("a better price rings", b.All.Count(n => n.Page == "Store") == 1 && b.All.First(n => n.Page == "Store").From.StartsWith("-60%"));
            shell.Go("Store"); Check("going to the store reads its messages", !b.All.Any(n => n.New && n.Page == "Store") && b.Any);
            Notices again = new Notices(shell);
            Check("all of it is kept for the next start", again.All.Count == b.All.Count && again.Any);
            again.News("latest", new List<NewsItem> { Story("fresh", 1) }); Check("and nothing rings twice then", again.All.Count == b.All.Count);
            for (int i = 0; i < 40; i++) again.News("latest", new List<NewsItem> { Story("many " + i, 1) });
            Check("never more than twenty", again.All.Count == 20);
        }
    }
}
