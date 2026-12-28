using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch row-Classic" (or another theme; "-Arabic"): the Games page with its limit and without, with the user's games and with 200, each with a cover file of its own.</summary>
    static partial class SelfTest
    {
        static int RunRow(LibraryStore store, string launch)
        {
            store.Load();
            allLook = launch.Split('-')[1].Replace('_', ' ');
            Settings s = store.Settings;
            s.Theme = allLook;
            s.OnlineMusic = s.OnlineArt = s.Fullscreen = false;
            s.SetUp = true;
            s.Upscaler = "Off";
            s.RowLimit = true;
            s.Language = launch.EndsWith("-Arabic") ? "Arabic" : "English";
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { Ui.After(2600, () => { shell.Send(Nav.Accept); Ui.After(2500, () => One(RowJobs(), 0)); }); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static string rowBefore;
        static double Opened(string what)
        {
            Stopwatch w = Stopwatch.StartNew();
            shell.RefreshAll();
            shell.UpdateLayout();
            double ms = w.Elapsed.TotalMilliseconds;
            report.AppendLine("note  " + what + ": " + shell.Row().Count + " games, filled in " + ms.ToString("0") + " ms, memory " + Process.GetCurrentProcess().PrivateMemorySize64 / 1048576 + " MB");
            return ms;
        }

        static List<Action<Action>> RowJobs()
        {
            Settings s = shell.Settings;
            Func<List<Game>> real = () => shell.VisibleGames().Where(g => !g.IsApp).ToList();
            List<Action<Action>> j = new List<Action<Action>>();
            j.Add(Do1(() =>
            {
                List<Game> r = shell.Row();
                Check("with the limit " + r.Count + " of " + real().Count, r.Count == Math.Min(20, real().Count));
                rowBefore = string.Join("|", r.Select(g => g.Id));
                shell.Push(new SettingsScreen(shell, "Look", 3));
            }, 900));
            j.Add(Do1(() => { Screen("r-1-setting"); Setting x = ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Look").Value.First(v => v.Name == Lang.T("Limit the Games page")); x.Change(0); Check("switched off", !s.RowLimit); }, 100));
            j.Add(Do1(() => { shell.Go("Games"); }, 1200));
            j.Add(Do1(() =>
            {
                List<Game> r = shell.Row();
                Check("without it all " + real().Count, r.Count == real().Count && r.Distinct().Count() == r.Count);
                shell.Home.Reveal(r.Last());
            }, 900));
            j.Add(Do1(() => { Check("the last one can be reached", shell.Focused == shell.Row().Last()); Screen("r-2-last"); }, 50));
            // A game added now, whose name comes last of all.
            j.Add(Do1(() =>
            {
                s.RowLimit = true;
                Game n = Json.New().Deserialize<Game>(Json.New().Serialize(real().Last()));
                n.Id = "user_new"; n.Title = "Zzz new"; n.Source = Scanner.Manual; n.LastPlayed = 0; n.Favorite = false; n.Added = Clock.Now;
                lock (shell.Store.Gate) shell.Store.Games.Add(n);
                shell.RefreshAll();
                List<Game> r = shell.Row();
                int at = r.IndexOf(n), played = Math.Min(4, r.Count(g => g.LastPlayed > 0));
                Check("a new game is near the front, place " + (at + 1), at == played);
                Check("the others keep their order", rowBefore.StartsWith(string.Join("|", r.Where(g => g != n).Take(15).Select(g => g.Id))));
                shell.Home.Reveal(n);
            }, 1200));
            j.Add(Do1(() => { Check("it is on the page", shell.Focused != null && shell.Focused.Id == "user_new"); Screen("r-3-new"); Game n = shell.Focused; n.LastPlayed = Clock.Now + 1; Check("once played it is first", shell.Row()[0] == n); }, 50));
            j.Add(Do1(() =>
            {
                string dir = Path.Combine(Paths.Data, "many");
                Directory.CreateDirectory(dir);
                List<Game> some = real().Where(g => g.CoverPath != null && File.Exists(g.CoverPath)).ToList();
                Check("there are covers", some.Count > 0);
                if (some.Count == 0) return;
                lock (shell.Store.Gate)
                    for (int i = shell.VisibleGames().Count(g => !g.IsApp); i < 200; i++)
                    {
                        Game g = Json.New().Deserialize<Game>(Json.New().Serialize(some[i % some.Count]));
                        g.Id = "many_" + i; g.Title += " " + i; g.LastPlayed = 0; g.Favorite = false; g.Music = null;
                        string f = Path.Combine(dir, i + Path.GetExtension(g.CoverPath));
                        File.Copy(g.CoverPath, f, true);
                        g.CustomCover = f;
                        shell.Store.Games.Add(g);
                    }
                shell.Go("Games");
            }, 700));
            j.Add(Do1(() => Opened("200, limit on"), 4000));
            j.Add(Do1(() => Opened("200, limit on, again"), 1500));
            j.Add(next => Held("200, limit on", 40, 60, next));
            j.Add(Do1(() => { s.RowLimit = false; Opened("200, limit off"); }, 5000));
            j.Add(Do1(() => Opened("200, limit off, again"), 2500));
            j.Add(Do1(() => { Check("all 200 are there", shell.Row().Count == 200); Screen("r-4-many"); }, 50));
            j.Add(next => Held("200, limit off", 40, 60, next));
            j.Add(next => Pace(allLook + ", 200, one way", 60, 60, () => shell.Send(allLook == "Horizon" ? Nav.Down : Lang.Rtl ? Nav.Left : Nav.Right), next));
            j.Add(Do1(() => { shell.Home.Reveal(shell.Row().Last()); }, 1200));
            j.Add(Do1(() => { Check("the 200th can be reached", shell.Focused == shell.Row().Last()); Screen("r-5-end"); }, 50));
            return j;
        }
    }
}