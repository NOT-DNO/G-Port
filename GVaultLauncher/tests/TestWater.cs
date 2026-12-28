using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch waterhome": the home page of the Still water theme; "waterpages", "watermore": the others; "watersettings"; "waterspeed": how smoothly they move; "waterthemes": to other themes and back. "...arabic" in Arabic.</summary>
    static partial class SelfTest
    {
        static int RunWater(LibraryStore store, string launch)
        {
            Shell.NotStarted = new List<Game>(); // nothing is really started
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.LivingPictures = false;
            store.Settings.Theme = "Still water";
            store.Settings.Color = launch.Contains("mint") ? "Aurora" : "Gold";
            store.Settings.TileSize = launch.Contains("small") ? "Small" : launch.Contains("large") ? "Large" : "Medium";
            store.Settings.Language = launch.EndsWith("arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                Ui.After(2600, () =>
                {
                    Check("the starter is as ever", !Ui.Calm && !Ui.Dusk);
                    shell.Send(Nav.Accept);
                    Ui.After(3000, launch.StartsWith("waterpages") ? (Action)WaterPages : launch.StartsWith("watermore") ? (Action)WaterMore : launch.StartsWith("watersettings") ? (Action)WaterSettings : launch.StartsWith("waterspeed") ? (Action)WaterSpeed : launch.StartsWith("waterthemes") ? (Action)WaterThemes : WaterHome);
                });
            };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>Every shore of the page shows something, and what stands there comes to an end at the line.</summary>
        static void Seas(string page) { Check(page + ": the water works", Living.Works && shell.Evening.Sea.Flows); }

        static void WaterHome()
        {
            WaterGames h = shell.Home.Water;
            Check("the water is on", Ui.Calm && h != null && h.Count > 5 && shell.Evening.Shape == Vista.WaterGames);
            Seas("games");
            Check("the first game is there", shell.Evening.Seen == Shell.PictureOf(shell.Focused));
            Game first = shell.Focused;
            InTurn(0,
                0, (Action)(() => { Screen("w-01-games"); Tap(Nav.Right); }),
                120, (Action)(() => Screen("w-02-moving")),
                1500, (Action)(() => { Check("right goes to the next", shell.Focused != first && h.Chosen == shell.Focused); Screen("w-03-second"); Tap(Nav.Up); Tap(Nav.Right); }),
                600, (Action)(() => { Screen("w-04-buttons"); Tap(Nav.Up); }),
                500, (Action)(() => { Screen("w-05-bar"); Tap(Nav.Down); Tap(Nav.Last); }),
                900, (Action)(() => { Tap(Nav.Right); }),
                900, (Action)(() => { Check("the library is at the end", h.Chosen == null); Screen("w-06-end"); Tap(Nav.Back); }),
                900, (Action)(() => { Check("back goes to the first", shell.Focused == first); Tap(Nav.Options); }),
                700, (Action)(() => { Screen("w-07-menu"); Tap(Nav.Down); }),
                300, (Action)(() => { Screen("w-08-menu-down"); Tap(Nav.Back); shell.Toast("3 new items in your library"); Tap(Nav.Play); Check("play starts the game shown", Shell.NotStarted.Count == 1 && Shell.NotStarted[0] == first); }),
                900, (Action)(() => { Screen("w-09-toast"); Game g = shell.VisibleGames().Where(x => !x.IsApp).OrderBy(x => x.LastPlayed).First(); shell.Home.Reveal(g); Check("a game that is not in the row comes into it", shell.Focused == g && h.Chosen == g); }),
                1500, (Action)(() => { Screen("w-10-revealed"); shell.Close(); }));
        }

        static void WaterPages()
        {
            InTurn(0,
                200, (Action)(() => shell.Go("Hub")),
                7000, (Action)(() => { WaterHub h = At<WaterHub>(); Check("there is news (" + h.Stories + ")", h.Stories > 0); Seas("hub"); Screen("x-01-hub"); Tap(Nav.Right); }),
                1500, (Action)(() => { WaterHub h = At<WaterHub>(); Check("right goes to the next news", h.Number == 1); Screen("x-02-hub-right"); Tap(Nav.Left); Tap(Nav.Down); }),
                1000, (Action)(() => { Check("down goes to your games", At<WaterHub>().AtOwn); Screen("x-03-hub-own"); Tap(Nav.NextTab); }),
                5000, (Action)(() => { Screen("x-04-hub-latest"); shell.Go("Library"); }),
                1800, (Action)(() => { WaterLibrary l = At<WaterLibrary>(); Check("every game is there (" + l.Count + ")", l.Count == shell.VisibleGames().Count(g => !g.IsApp) && l.InSight > 5); Screen("x-05-library"); Tap(Nav.Right); Tap(Nav.Right); }),
                900, (Action)(() => { Screen("x-06-library-third"); Tap(Nav.Down); Tap(Nav.Down); Tap(Nav.Down); Tap(Nav.Down); }),
                1200, (Action)(() => { Screen("x-07-library-down"); Tap(Nav.Last); }),
                1200, (Action)(() => { Screen("x-08-library-last"); Tap(Nav.First); Tap(Nav.Up); }),
                600, (Action)(() => { Screen("x-09-library-top"); Tap(Nav.NextTab); }),
                1200, (Action)(() => { Screen("x-10-library-filter"); shell.Go("Store"); }),
                8000, (Action)(() => { WaterStore x = At<WaterStore>(); Check("there are offers (" + x.Offers + ")", x.Offers > 0); Seas("store"); Screen("x-11-store"); Tap(Nav.Right); }),
                1800, (Action)(() => { Check("right goes to the next offer", At<WaterStore>().Number == 1); Screen("x-12-store-right"); Tap(Nav.NextTab); }),
                6000, (Action)(() => { Screen("x-13-store-new"); shell.Close(); }));
        }

        static void WaterMore()
        {
            InTurn(0,
                200, (Action)(() => shell.Go("Apps")),
                1700, (Action)(() => { WaterApps a = At<WaterApps>(); Check("there are apps", a.Count > 1); Seas("apps"); Screen("x-14-apps"); Tap(Nav.Right); }),
                1200, (Action)(() => { Screen("x-15-apps-second"); WaterApps a = At<WaterApps>(); for (int i = 0; i < a.Count && a.Games == 0; i++) Tap(Nav.Right); Tap(Nav.Down); }),
                1200, (Action)(() => { WaterApps a = At<WaterApps>(); Check("down goes to its games", a.Games == 0 || a.Zone == 2); Screen("x-16-apps-games"); Tap(Nav.Left); }),
                700, (Action)(() => { Screen("x-17-apps-buttons"); shell.Go("Search"); }),
                1700, (Action)(() => { At<WaterSearch>(); Seas("search"); Screen("x-18-search"); foreach (char c in "er") shell.SendText(c.ToString()); }),
                1700, (Action)(() => { WaterSearch x = At<WaterSearch>(); Check("what is found fits", x.Found.Count > 0 && x.Found.All(g => Titles.Key(g.Title).Contains("er"))); Screen("x-19-search-er"); Tap(Nav.Right); }),
                900, (Action)(() => { Screen("x-20-search-second"); Tap(Nav.Up); Check("up goes to the line, without a keyboard yet", !At<WaterSearch>().AtHits && !At<WaterSearch>().Board2.Open); Tap(Nav.Accept); }),
                170, (Action)(() => Screen("x-21-search-pops")),
                700, (Action)(() => { WaterSearch x = At<WaterSearch>(); Check("the keyboard is out", x.Board2.Open); Screen("x-21-search-keys"); int had = x.Found.Count; Tap(Nav.Right); Tap(Nav.Down); Tap(Nav.Accept); Check("n is typed", x.Board2.At == 13 && x.Found.Count != had); Tap(Nav.Options); Tap(Nav.Back); Check("closed", !x.Board2.Open && x.Found.Count == had); }),
                500, (Action)(() => { Screen("x-21-search-closed"); shell.SendText("zzz"); }),
                1000, (Action)(() => { WaterSearch x = At<WaterSearch>(); Check("nothing fits: the latest games", x.Plain && x.Found.Count > 3); Screen("x-22-search-none"); Tap(Nav.Back); Tap(Nav.Back); shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x1 => !x1.IsApp).OrderByDescending(x1 => x1.LastPlayed).First())); }),
                3500, (Action)(() => { GameScreen g = At<GameScreen>(); Check("its picture is there", shell.Evening.Seen == Shell.PictureOf(g.Game) && shell.Evening.Shape == Vista.WaterPage); Seas("game"); Screen("x-23-game"); Tap(Nav.Right); Tap(Nav.Right); }),
                400, (Action)(() => { Screen("x-24-game-right"); Game g = shell.VisibleGames().FirstOrDefault(x => Achievements.Known(x) != null); if (g != null) shell.Push(new GameScreen(shell, g)); }),
                3500, (Action)(() => { Screen("x-25-game-won"); shell.OpenAchievements(((GameScreen)shell.Front).Game); }),
                1300, (Action)(() => { Screen("x-26-achievements"); Tap(Nav.Back); shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => x.Title.Length).First())); }),
                2500, (Action)(() => { Screen("x-27-game-long"); shell.Close(); }));
        }

        static void WaterSettings()
        {
            List<object> steps = new List<object> { 200, (Action)(() => shell.OpenSettings()), 1500, (Action)(() => { At<SettingsScreen>(); Screen("y-00-settings"); }) };
            for (int i = 1; i < 9; i++)
            {
                int n = i;
                steps.Add(200);
                steps.Add((Action)(() => Tap(Nav.NextTab)));
                steps.Add(1000);
                steps.Add((Action)(() => { Check("part " + n, ((SettingsScreen)shell.Front).Part == n); Screen("y-0" + n + "-settings"); }));
            }
            steps.AddRange(new object[] {
                200, (Action)(() => { Tap(Nav.Down); Tap(Nav.Down); }),
                700, (Action)(() => { Screen("y-10-row"); shell.GoBack(); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                900, (Action)(() => { Screen("y-12-theme"); ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Background").Value[0].Change(-1); }),
                1800, (Action)(() => { Check("the theme before it (" + shell.Store.Settings.Theme + ")", shell.Store.Settings.Theme == "Tiles" && !Ui.Calm && shell.Front is SettingsScreen); Screen("y-14-other"); shell.Close(); }) });
            InTurn(0, steps.ToArray());
        }
        static void WaterSpeed()
        {
            int d = 0;
            Func<Nav, Nav, int, Action> there = (a, b, n) => () => Tap(d++ % (2 * n) < n ? a : b);
            Nav[] round = { Nav.Right, Nav.Right, Nav.Right, Nav.Right, Nav.Left, Nav.Left, Nav.Down, Nav.Back };
            InTurn(0, 500, (Action)(() => Pace("home, calm moves", 24, 260, () => Tap(round[d++ % 8]), () => Pace("home, a key held down", 40, 70, () => Tap(round[d++ % 8]), () =>
            {
                shell.Go("Library"); d = 0; Ui.After(1800, () => Pace("library, calm moves", 16, 260, there(Nav.Right, Nav.Left, 8), () => Pace("library, a key held down", 40, 70, there(Nav.Right, Nav.Left, 20), () => Pace("library, down and up", 12, 260, there(Nav.Down, Nav.Up, 3), () =>
                {
                    shell.Go("Apps"); d = 0; Ui.After(1500, () => { Pace("apps", 12, 300, there(Nav.Right, Nav.Left, 3), () =>
                    {
                        shell.Go("Search"); d = 0; Ui.After(1500, () => Pace("search, writing", 16, 160, () => shell.SendText(d++ % 8 < 4 ? "need"[(d - 1) % 8].ToString() : "\b"), () =>
                        {
                            shell.Go("Store"); d = 0; Ui.After(5000, () => Pace("store", 12, 260, there(Nav.Right, Nav.Left, 4), () =>
                            {
                                shell.Go("Hub"); d = 0; Ui.After(5000, () => Pace("hub", 10, 300, there(Nav.Right, Nav.Left, 2), () =>
                                {
                                    string[] places = { "Library", "Games", "Store", "Search", "Apps", "Hub" };
                                    d = 0;
                                    Pace("from page to page", 12, 900, () => shell.Go(places[d++ % 6]), () => shell.Close());
                                }));
                            }));
                        }));
                    }); });
                }))));
            }))));
        }

        static void WaterThemes()
        {
            List<object> steps = new List<object>();
            foreach (string look in new[] { "Classic", "Still water", "Tiles", "Still water", "Horizon", "Still water", "Sky", "Still water" })
            {
                string name = look;
                steps.Add(300);
                steps.Add((Action)(() => { shell.Store.Settings.Theme = name; shell.ApplyTheme(); shell.Go("Games"); }));
                steps.Add(2400);
                steps.Add((Action)(() =>
                {
                    bool mine = name == "Still water", dusk = name == "Horizon", tiles = name == "Tiles";
                    Check(name + " is whole", Ui.Calm == mine && Ui.Tiled == tiles && (shell.Home.Water != null) == mine && (shell.Home.Mosaic != null) == tiles && (shell.Home.Dusk != null) == dusk && (shell.Evening.Visibility == Visibility.Visible) == (mine || dusk || tiles) && (shell.Backdrop.Visibility == Visibility.Visible) == !(mine || dusk || tiles || name == "Sky"));
                    Screen("u-" + (100 + steps.Count) + "-" + name + "-" + Environment.TickCount % 100000);
                }));
            }
            steps.Add(300);
            steps.Add((Action)(() => shell.Close()));
            InTurn(0, steps.ToArray());
        }
    }
}