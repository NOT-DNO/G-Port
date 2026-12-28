using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch mosaichome": the home page of the Tiles theme; "mosaicpages", "mosaicmore": the others; "mosaicsettings"; "mosaicspeed": how smoothly they move; "mosaicthemes": to other themes and back. "...arabic" in Arabic.</summary>
    static partial class SelfTest
    {
        static int RunMosaic(LibraryStore store, string launch)
        {
            Shell.NotStarted = new List<Game>(); // nothing is really started
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.LivingPictures = false;
            store.Settings.Theme = "Tiles";
            store.Settings.Color = launch.Contains("gold") ? "Gold" : "Aurora";
            store.Settings.TileSize = launch.Contains("small") ? "Small" : launch.Contains("large") ? "Large" : "Medium";
            store.Settings.Language = launch.EndsWith("arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                Ui.After(2600, () =>
                {
                    Check("the starter is as ever", !Ui.Tiled && !Ui.Dusk);
                    shell.Send(Nav.Accept);
                    Ui.After(3000, launch.StartsWith("mosaicpages") ? (Action)MosaicPages : launch.StartsWith("mosaicmore") ? (Action)MosaicMore : launch.StartsWith("mosaicsettings") ? (Action)MosaicSettings : launch.StartsWith("mosaicspeed") ? (Action)MosaicSpeed : launch.StartsWith("mosaicthemes") ? (Action)MosaicThemes : MosaicHome);
                });
            };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void MosaicHome()
        {
            TileGames h = shell.Home.Mosaic;
            Check("the tiles are on", Ui.Tiled && h != null && h.Board.Spots.Count > 5);
            Check("the first game is on the large tile", h.AtMain && shell.Evening.Seen == Shell.PictureOf(shell.Focused) && shell.Evening.Far == shell.Evening.Seen);
            Game first = shell.Focused;
            InTurn(0,
                0, (Action)(() => { Screen("m-01-games"); Tap(Nav.Right); }),
                1500, (Action)(() => { Check("right opens another game", shell.Focused != first && h.On == shell.Focused); Screen("m-02-second"); Tap(Nav.Down); }),
                1200, (Action)(() => { Screen("m-03-down"); Tap(Nav.Down); Tap(Nav.Right); }),
                900, (Action)(() => { Screen("m-04-bottom"); Tap(Nav.Back); }),
                900, (Action)(() => { Check("back goes to the large tile", h.AtMain && shell.Focused == first); Tap(Nav.Up); }),
                400, (Action)(() => { Screen("m-05-bar"); Tap(Nav.Down); Tap(Nav.Options); }),
                700, (Action)(() => { Screen("m-06-menu"); Tap(Nav.Down); }),
                300, (Action)(() => { Tap(Nav.Back); shell.Toast("3 new items in your library"); Tap(Nav.Play); Check("play starts the game shown", Shell.NotStarted.Count == 1 && Shell.NotStarted[0] == first); }),
                900, (Action)(() => { Screen("m-07-toast"); Game g = shell.VisibleGames().Where(x => !x.IsApp).OrderBy(x => x.LastPlayed).First(); shell.Home.Reveal(g); Check("a game without a tile is shown on the large one, others on their own", shell.Focused == g && (h.AtMain || h.On == g)); }),
                1500, (Action)(() => { Screen("m-08-revealed"); shell.Close(); }));
        }

        static void MosaicPages()
        {
            InTurn(0,
                200, (Action)(() => shell.Go("Hub")),
                7000, (Action)(() => { TileHub h = At<TileHub>(); Check("there is news (" + h.Stories + ")", h.Stories > 0); Screen("n-01-hub"); Tap(Nav.Right); }),
                1500, (Action)(() => { Screen("n-02-hub-right"); Tap(Nav.Left); Tap(Nav.Down); Tap(Nav.Left); }),
                1000, (Action)(() => { Check("left goes to your games", ((TileHub)shell.Front).Board.Now.Game != null); Screen("n-03-hub-own"); Tap(Nav.NextTab); }),
                5000, (Action)(() => { Screen("n-04-hub-latest"); shell.Go("Library"); }),
                1800, (Action)(() => { TileLibrary l = At<TileLibrary>(); Check("every game is there (" + l.Count + ")", l.Count == shell.VisibleGames().Count(g => !g.IsApp)); Screen("n-05-library"); Tap(Nav.Right); Tap(Nav.Right); }),
                100, (Action)(() => Screen("n-06-library-moving")),
                1200, (Action)(() => { Screen("n-07-library-third"); Tap(Nav.Down); }),
                1200, (Action)(() => { Screen("n-08-library-down"); Tap(Nav.Last); }),
                1200, (Action)(() => { TileLibrary l = (TileLibrary)shell.Front; Check("the last one", l.Chosen == l.Large.Game); Screen("n-09-library-last"); Tap(Nav.First); Tap(Nav.Up); }),
                600, (Action)(() => { Screen("n-10-library-top"); Tap(Nav.NextTab); }),
                1200, (Action)(() => { Screen("n-11-library-filter"); shell.Go("Store"); }),
                8000, (Action)(() => { TileStore x = At<TileStore>(); Check("there are offers (" + x.Offers + ")", x.Offers > 0); Screen("n-12-store"); Tap(Nav.Right); }),
                1800, (Action)(() => { Screen("n-13-store-right"); Tap(Nav.NextTab); }),
                6000, (Action)(() =>
                {
                    Screen("n-14-store-new");
                    TileStore x = At<TileStore>();
                    int ran = 0;
                    Pane large = x.Board.Spots.First(p => p.Height == Board.Down);
                    Action run = large.Run;
                    large.Run = () => ran++;
                    Button(large, System.Windows.Input.Mouse.MouseDownEvent);
                    Button(large, System.Windows.Input.Mouse.MouseUpEvent);
                    large.Run = run;
                    Check("one click on the large offer opens it once (" + ran + ")", ran == 1);
                    shell.Close();
                }));
        }

        static void MosaicMore()
        {
            InTurn(0,
                200, (Action)(() => shell.Go("Apps")),
                1700, (Action)(() => { TileApps a = At<TileApps>(); Check("there are apps", a.Count > 1); Screen("n-15-apps"); Tap(Nav.Down); Tap(Nav.Right); }),
                1200, (Action)(() => { Screen("n-16-apps-second"); Tap(Nav.Right); }),
                1000, (Action)(() => { Screen("n-17-apps-third"); Tap(Nav.Up); Tap(Nav.Right); }),
                1000, (Action)(() => { Screen("n-18-apps-game"); shell.Go("Search"); }),
                1700, (Action)(() => { At<TileSearch>(); Screen("n-19-search"); foreach (char c in "er") shell.SendText(c.ToString()); }),
                1700, (Action)(() => { TileSearch x = At<TileSearch>(); Check("what is found fits", x.Found.Count > 0 && x.Found.All(g => Titles.Key(g.Title).Contains("er"))); Screen("n-20-search-er"); Check("no keyboard yet", !x.Board2.Open); Tap(Nav.Up); Tap(Nav.Accept); }),
                170, (Action)(() => Screen("n-21-search-pops")),
                700, (Action)(() => { TileSearch x = At<TileSearch>(); Check("the keyboard is out", x.Board2.Open); Screen("n-21-search-keys"); int had = x.Found.Count; Tap(Nav.Right); Tap(Nav.Down); Tap(Nav.Accept); Check("n is typed", x.Board2.At == 13 && x.Found.Count != had); Tap(Nav.Options); Check("and gone again", x.Found.Count == had); Tap(Nav.Back); Check("closed", !x.Board2.Open); }),
                500, (Action)(() => { Screen("n-21-search-closed"); shell.SendText("zzz"); }),
                1000, (Action)(() => { TileSearch x = (TileSearch)shell.Front; Check("nothing fits: the latest games", x.Plain && x.Found.Count > 3); Screen("n-22-search-none"); Tap(Nav.Back); Tap(Nav.Back); shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x1 => !x1.IsApp).OrderByDescending(x1 => x1.LastPlayed).First())); }),
                3500, (Action)(() => { GameScreen g = At<GameScreen>(); Check("its picture is there", shell.Evening.Seen == Shell.PictureOf(g.Game) && shell.Evening.Shape == Vista.TilePage); Screen("n-23-game"); Tap(Nav.Down); Tap(Nav.Right); }),
                400, (Action)(() => { Screen("n-24-game-more"); Game g = shell.VisibleGames().FirstOrDefault(x => Achievements.Known(x) != null); if (g != null) shell.Push(new GameScreen(shell, g)); }),
                3500, (Action)(() => { Screen("n-25-game-won"); shell.OpenAchievements(((GameScreen)shell.Front).Game); }),
                1300, (Action)(() => { Screen("n-26-achievements"); Tap(Nav.Back); shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => x.Title.Length).First())); }),
                2500, (Action)(() => { Screen("n-27-game-long"); shell.Close(); }));
        }

        static void MosaicSettings()
        {
            List<object> steps = new List<object> { 200, (Action)(() => shell.OpenSettings()), 1500, (Action)(() => { At<SettingsScreen>(); Screen("o-00-settings"); }) };
            for (int i = 1; i < 9; i++)
            {
                int n = i;
                steps.Add(200);
                steps.Add((Action)(() => Tap(Nav.NextTab)));
                steps.Add(1000);
                steps.Add((Action)(() => { Check("part " + n, ((SettingsScreen)shell.Front).Part == n); Screen("o-0" + n + "-settings"); }));
            }
            steps.AddRange(new object[] {
                200, (Action)(() => { Tap(Nav.NextTab); Tap(Nav.Accept); }),
                200, (Action)(() => Screen("o-10-opening")),
                700, (Action)(() => { Check("the first part, open", ((SettingsScreen)shell.Front).Part == 0); Screen("o-11-open"); Tap(Nav.Down); Tap(Nav.Back); }),
                160, (Action)(() => Screen("o-12-back")),
                700, (Action)(() => { Tap(Nav.Right); Screen("o-12-parts"); shell.GoBack(); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                900, (Action)(() => { Screen("o-12-theme"); ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Background").Value[0].Change(-1); }),
                1800, (Action)(() => { Check("the theme before it (" + shell.Store.Settings.Theme + ")", shell.Store.Settings.Theme == "Sky" && !Ui.Tiled && shell.Front is SettingsScreen); Screen("o-13-other"); shell.Close(); }) });
            InTurn(0, steps.ToArray());
        }

        static void MosaicSpeed()
        {
            int d = 0;
            Func<Nav, Nav, int, Action> there = (a, b, n) => () => Tap(d++ % (2 * n) < n ? a : b);
            Nav[] round = { Nav.Right, Nav.Right, Nav.Down, Nav.Down, Nav.Left, Nav.Down, Nav.Right, Nav.Back };
            InTurn(0, 500, (Action)(() => Pace("home, calm moves", 24, 260, () => Tap(round[d++ % 8]), () => Pace("home, a key held down", 40, 70, () => Tap(round[d++ % 8]), () =>
            {
                shell.Go("Library"); d = 0; Ui.After(1800, () => Pace("library, calm moves", 16, 260, there(Nav.Right, Nav.Left, 8), () => Pace("library, a key held down", 40, 70, there(Nav.Right, Nav.Left, 20), () => Pace("library, down and up", 12, 260, there(Nav.Down, Nav.Up, 3), () =>
                {
                    shell.Go("Apps"); d = 0; Ui.After(1500, () => { Tap(Nav.Down); Pace("apps", 12, 300, there(Nav.Right, Nav.Left, 3), () =>
                    {
                        shell.Go("Search"); d = 0; Ui.After(1500, () => Pace("search, writing", 16, 160, () => shell.SendText(d++ % 8 < 4 ? "need"[(d - 1) % 8].ToString() : "\b"), () =>
                        {
                            shell.Go("Store"); d = 0; Ui.After(5000, () => Pace("store", 12, 260, there(Nav.Right, Nav.Down, 2), () =>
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

        static void MosaicThemes()
        {
            List<object> steps = new List<object>();
            foreach (string look in new[] { "Classic", "Tiles", "Horizon", "Tiles", "Still water", "Tiles", "Sky", "Tiles" })
            {
                string name = look;
                steps.Add(300);
                steps.Add((Action)(() => { shell.Store.Settings.Theme = name; shell.ApplyTheme(); shell.Go("Games"); }));
                steps.Add(2400);
                steps.Add((Action)(() =>
                {
                    bool mine = name == "Tiles", dusk = name == "Horizon";
                    Check(name + " is whole", Ui.Tiled == mine && Ui.Dusk == (mine || dusk) && (shell.Home.Mosaic != null) == mine && (shell.Home.Dusk != null) == dusk && (shell.Evening.Visibility == Visibility.Visible) == (mine || dusk) && (shell.Backdrop.Visibility == Visibility.Visible) == !(mine || dusk || name == "Sky"));
                    Screen("u-" + (100 + steps.Count) + "-" + name + "-" + Environment.TickCount % 100000);
                }));
            }
            steps.Add(300);
            steps.Add((Action)(() => shell.Close()));
            InTurn(0, steps.ToArray());
        }
    }
}