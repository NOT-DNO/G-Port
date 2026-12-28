using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch horizon": the home page. "horizonpages": the others, "horizonspeed": how smoothly they move, "horizonthemes": to other themes and back. "...arabic" in Arabic.</summary>
    static partial class SelfTest
    {
        static int duskFrames, duskWrong;

        static T At<T>() where T : View { Check("the page is there: " + typeof(T).Name, shell.Front is T); return shell.Front as T; }
        static void Tap(Nav n) { shell.Send(n); }

        static int RunHorizon(LibraryStore store, string launch)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.Theme = "Horizon";
            store.Settings.Color = "Gold";
            store.Settings.TileSize = "Medium";
            store.Settings.Language = launch.EndsWith("arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                Ui.After(2600, () =>
                {
                    Screen("h-00-welcome");
                    Check("the starter is as ever", !Ui.Dusk);
                    shell.Send(Nav.Accept);
                    Ui.After(3000, launch.StartsWith("horizonpagesa") ? (Action)DuskPages : launch.StartsWith("horizonpagesb") ? (Action)DuskPagesMore : launch.StartsWith("horizonspeed") ? (Action)DuskSpeed : launch.StartsWith("horizonthemes") ? (Action)DuskThemes : DuskHome);
                });
            };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>The picture behind the page may only be the selected game's.</summary>
        static void DuskRight(object o, EventArgs e)
        {
            if (!(shell.Front == shell.Home || shell.Front is HorizonLibrary || shell.Front is HorizonSearch) || shell.Evening.Seen == null || shell.Focused == null) return;
            duskFrames++;
            if (shell.Evening.Seen != Shell.PictureOf(shell.Focused)) duskWrong++;
        }

        /// <summary>No arc of light over the picture.</summary>
        static bool Unlit { get { Ray r = shell.Evening.Light.Goal; return r == null || r.Strong.All(x => x == 0); } }

        static string SizeOf(string file, out int wide)
        {
            wide = 0;
            if (file == null) return "none";
            using (System.IO.FileStream m = System.IO.File.OpenRead(file))
            {
                System.Windows.Media.Imaging.BitmapFrame f = System.Windows.Media.Imaging.BitmapDecoder.Create(m, System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
                wide = f.PixelWidth;
                return f.PixelWidth + " x " + f.PixelHeight;
            }
        }

        /// <summary>How large the pictures of all the news are, before and after looking for a sharper one.</summary>
        static void NewsSizes()
        {
            foreach (string part in new[] { "library", "latest" })
                foreach (NewsItem n in Feeds.Known(part) ?? new List<NewsItem>())
                {
                    int w, was;
                    string best = Sharp.Find(n), first = SizeOf(Net.Kept(n.Image), out was), now = SizeOf(best, out w);
                    report.AppendLine("note  " + part + ": " + first + " -> " + now + (best != null && best == Net.Kept(n.Hero) ? " (the game's own)" : "") + "  " + n.Title + "  " + best);
                }
        }

        static void HubSharp()
        {
            int w;
            string size = SizeOf(shell.Evening.Seen, out w);
            Check("the picture of the story is sharp (" + size + ")", w >= 1200);
            Check("no line over the hub", Unlit);
        }

        static System.Diagnostics.Stopwatch hubSince;
        static string hubSeen;
        static void HubWatch(object o, EventArgs e)
        {
            if (hubSince.ElapsedMilliseconds > 13000) CompositionTarget.Rendering -= HubWatch;
            if (shell.Evening.Seen == hubSeen || shell.Evening.Shape != Vista.Hub) return;
            hubSeen = shell.Evening.Seen;
            int w;
            if (hubSeen != null) report.AppendLine("note  a picture on the hub at " + hubSince.ElapsedMilliseconds + " ms, " + SizeOf(hubSeen, out w));
        }

        static void DuskHome()
        {
            HorizonGames h = shell.Home.Dusk;
            Check("the evening is on", Ui.Dusk && h != null && h.Count > 5);
            Check("the first game is behind the page", shell.Evening.Seen != null && shell.Evening.Seen == Shell.PictureOf(shell.Focused));
            Check("no line over the games", Unlit);
            Game first = shell.Focused;
            CompositionTarget.Rendering += DuskRight;
            InTurn(0,
                0, (Action)(() => { Screen("h-01-games"); Tap(Nav.Down); }),
                120, (Action)(() => Screen("h-02-moving")),
                1500, (Action)(() => { Check("down opens another game", shell.Focused != first); Screen("h-03-second"); Tap(Nav.Left); }),
                400, (Action)(() => { Check("left goes to the buttons", h.Low); Screen("h-04-play"); Tap(Nav.Right); }),
                400, (Action)(() => { Screen("h-05-details"); Tap(Nav.Up); }),
                400, (Action)(() => { Screen("h-06-bar"); Tap(Nav.Down); Tap(Nav.Options); }),
                700, (Action)(() => { Screen("h-07-menu"); Tap(Nav.Back); shell.Toast("3 new items in your library"); Tap(Nav.Last); }),
                900, (Action)(() => { Check("the last one", h.Index == h.Count - 1); Screen("h-08-last"); Tap(Nav.Down); }),
                900, (Action)(() => { Check("after the last comes the first", h.Index == 0); Game g = shell.VisibleGames().First(x => x.Title.Contains("Most Wanted")); shell.Home.Reveal(g); }),
                1500, (Action)(() => { Screen("h-09-no-logo"); Tap(Nav.First); }),
                900, (Action)(() =>
                {
                    int d = 0;
                    Pace("home, 24 calm moves", 24, 230, () => Tap(d++ % 16 < 8 ? Nav.Down : Nav.Up), () => Pace("home, a key held down", 40, 70, () => Tap(d++ % 20 < 10 ? Nav.Down : Nav.Up), () => Ui.After(900, () =>
                    {
                        CompositionTarget.Rendering -= DuskRight;
                        Check("no other game's picture beside a name (" + duskWrong + " of " + duskFrames + " frames)", duskWrong == 0 && duskFrames > 60);
                        shell.Close();
                    })));
                }));
        }

        static void DuskPages()
        {
            InTurn(0,
                200, (Action)(() => { hubSince = System.Diagnostics.Stopwatch.StartNew(); CompositionTarget.Rendering += HubWatch; shell.Go("Hub"); }),
                4500, (Action)(() => { HorizonHub h = At<HorizonHub>(); Check("there is news (" + h.Stories + ")", h.Stories > 0); HubSharp(); Screen("q-01-hub"); Tap(Nav.Down); }),
                2200, (Action)(() => { Check("down opens the next", ((HorizonHub)shell.Front).At == 1); Screen("q-02-hub-second"); Tap(Nav.Left); }),
                500, (Action)(() => { Check("left goes to your games", ((HorizonHub)shell.Front).AtGames); Screen("q-03-hub-games"); Tap(Nav.NextTab); }),
                2800, (Action)(() => { HubSharp(); Screen("q-04-hub-latest"); NewsSizes(); shell.Go("Library"); }),
                350, (Action)(() => Screen("q-05-arc-on-its-way")),
                1600, (Action)(() => { HorizonLibrary l = At<HorizonLibrary>(); Check("every game stands there", l.Count == shell.VisibleGames().Count(g => !g.IsApp) + shell.HiddenGames().Count()); Screen("q-06-library"); Tap(Nav.Right); Tap(Nav.Down); }),
                1500, (Action)(() => { Screen("q-07-library-second"); Tap(Nav.NextTab); }),
                1500, (Action)(() => { Screen("q-08-library-platform"); Tap(Nav.Last); }),
                1500, (Action)(() => { Screen("q-09-library-last"); Tap(Nav.First); Tap(Nav.Up); Tap(Nav.Up); Tap(Nav.Up); }),
                600, (Action)(() => { Screen("q-10-library-sort"); shell.Go("Store"); }),
                6000, (Action)(() => { HorizonStore x = At<HorizonStore>(); Check("there are offers (" + x.Offers + ")", x.Offers > 0); Screen("q-11-store"); Tap(Nav.Right); }),
                2500, (Action)(() => { Screen("q-12-store-second"); for (int i = 0; i < 6; i++) Tap(Nav.Right); }),
                2500, (Action)(() => { Screen("q-13-store-further"); Tap(Nav.NextTab); }),
                3500, (Action)(() => { Screen("q-14-store-new"); shell.Close(); }));
        }

        static void DuskPagesMore()
        {
            InTurn(0,
                200, (Action)(() => shell.Go("Apps")),
                1700, (Action)(() => { HorizonApps a = At<HorizonApps>(); Check("there are apps", a.Count > 1); Screen("q-15-apps"); Tap(Nav.Down); }),
                900, (Action)(() => { Screen("q-16-apps-second"); Tap(Nav.Right); Tap(Nav.Right); }),
                500, (Action)(() => { Screen("q-17-apps-game"); Tap(Nav.Last); }),
                900, (Action)(() => { Check("the last adds an app", ((HorizonApps)shell.Front).Chosen == null); Screen("q-18-apps-add"); shell.Go("Search"); }),
                1700, (Action)(() => { At<HorizonSearch>(); Screen("q-19-search"); foreach (char c in "er") shell.SendText(c.ToString()); }),
                1700, (Action)(() => { HorizonSearch x = At<HorizonSearch>(); Check("what is found fits", x.Found.Count > 0 && x.Found.All(g => Titles.Key(g.Title).Contains("er"))); Screen("q-20-search-er"); Tap(Nav.Right); }),
                1200, (Action)(() => { Check("right goes on", ((HorizonSearch)shell.Front).Chosen == ((HorizonSearch)shell.Front).Found[1]); Screen("q-21-search-next"); shell.SendText("zzz"); }),
                1000, (Action)(() => { HorizonSearch x = (HorizonSearch)shell.Front; Check("nothing fits: the latest games", x.Plain && x.Found.Count > 3 && x.Letters.Length == 0); Screen("q-22-search-none"); Tap(Nav.Back); Check("back clears the letters", !x.Plain && x.Found.Count > 9 && x.Shown1 == Math.Min(18, x.Found.Count)); Tap(Nav.Up); }),
                700, (Action)(() => { HorizonSearch x = (HorizonSearch)shell.Front; Check("up goes to the letters", x.Zone == 1); Screen("q-22-search-letters"); int n = x.Found.Count; Tap(Nav.Accept); Check("a letter by key", x.Found.Count < n && !x.Plain); string l = x.Letters; Tap(Nav.Right); Tap(Nav.Accept); Check("only lit letters are chosen", !x.Plain && l.Length > 0); }),
                1100, (Action)(() => { Screen("q-22-search-by-letters"); shell.SendText("\0"); foreach (char c in "need for") shell.SendText(c.ToString()); }),
                1100, (Action)(() => { HorizonSearch x = (HorizonSearch)shell.Front; Check("few are large (" + x.Found.Count + ")", x.Found.Count > 0 && x.Found.Count <= 5 && !x.Plain && x.Shown1 == x.Found.Count); Screen("q-22-search-few"); Tap(Nav.Back); for (int i = 0; i < 3; i++) Tap(Nav.Down); }),
                900, (Action)(() => { Screen("q-22-search-down"); Tap(Nav.First); Tap(Nav.Up); Tap(Nav.Up); Check("above the letters is the field", ((HorizonSearch)shell.Front).Zone == 2); Tap(Nav.Accept); }),
                700, (Action)(() => { At<TextPrompt>(); Screen("q-23-search-keys"); Tap(Nav.Back); Tap(Nav.Down); Tap(Nav.Down); Tap(Nav.Accept); }),
                2200, (Action)(() => { GameScreen g = At<GameScreen>(); Check("its picture is there", shell.Evening.Seen == Shell.PictureOf(g.Game) && shell.Evening.Shape == Vista.Game); Screen("q-24-game"); Tap(Nav.Right); }),
                300, (Action)(() => { Screen("q-25-game-heart"); Game g = shell.VisibleGames().FirstOrDefault(x => Achievements.Known(x) != null); if (g != null) shell.Push(new GameScreen(shell, g)); }),
                2000, (Action)(() => { Screen("q-26-game-won"); shell.OpenAchievements(((GameScreen)shell.Front).Game); }),
                1300, (Action)(() => { Screen("q-27-achievements"); Tap(Nav.Back); shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => x.Title.Length).First())); }),
                2000, (Action)(() => { Screen("q-28-game-long"); shell.Go("Games"); shell.OpenSettings(); }),
                1500, (Action)(() => { At<SettingsScreen>(); Screen("q-30-settings"); Tap(Nav.Down); }),
                900, (Action)(() => { Screen("q-31-settings"); Tap(Nav.Right); Tap(Nav.Down); }),
                500, (Action)(() => { Screen("q-31-settings-row"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-32-settings"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-33-settings"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-34-settings"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-35-settings"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-36-settings"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-37-settings"); Tap(Nav.NextTab); }),
                900, (Action)(() => { Screen("q-38-settings"); Tap(Nav.NextTab); Tap(Nav.Back); Check("round the dial", ((SettingsScreen)shell.Front).Part == 0); Tap(Nav.Back); }),
                1800, (Action)(() => { Check("home again", shell.Front == shell.Home && shell.Evening.Shape == Vista.Games && shell.Evening.Seen != null); Screen("q-39-home"); shell.Close(); }));
        }

        static void DuskSpeed()
        {
            CompositionTarget.Rendering += DuskRight;
            int d = 0;
            Func<Nav, Nav, int, Action> there = (a, b, n) => () => Tap(d++ % (2 * n) < n ? a : b);
            InTurn(0, 200, (Action)(() => shell.Go("Library")), 1800, (Action)(() => Pace("library, calm moves", 14, 230, there(Nav.Right, Nav.Left, 7), () => Pace("library, a key held down", 40, 70, there(Nav.Right, Nav.Left, 8), () =>
            {
                shell.Go("Apps"); d = 0; Ui.After(1500, () => Pace("apps", 12, 300, there(Nav.Down, Nav.Up, 3), () =>
                {
                    shell.Go("Search"); d = 0; Ui.After(1500, () => Pace("search", 12, 260, there(Nav.Right, Nav.Left, 6), () => Pace("search, writing", 16, 160, () => shell.SendText(d++ % 8 < 4 ? "need"[(d - 1) % 8].ToString() : "\b"), () =>
                    {
                        shell.Go("Store"); d = 0; Ui.After(5000, () => Pace("store", 12, 260, there(Nav.Right, Nav.Left, 6), () =>
                        {
                            shell.Go("Hub"); d = 0; Ui.After(3500, () => Pace("hub", 10, 300, there(Nav.Down, Nav.Up, 4), () =>
                            {
                                string[] places = { "Library", "Games", "Store", "Search", "Apps", "Hub" };
                                d = 0;
                                Pace("from page to page", 12, 900, () => shell.Go(places[d++ % 6]), () =>
                                {
                                    CompositionTarget.Rendering -= DuskRight;
                                    Check("no other game's picture beside a name (" + duskWrong + " of " + duskFrames + " frames)", duskWrong == 0 && duskFrames > 60);
                                    shell.Close();
                                });
                            }));
                        }));
                    })));
                }));
            }))));
        }

        static void DuskThemes()
        {
            List<object> steps = new List<object>();
            foreach (string look in new[] { "Classic", "Horizon", "Tiles", "Horizon", "Sky", "Horizon", "Still water", "Horizon" })
            {
                string name = look;
                steps.Add(300);
                steps.Add((Action)(() => { shell.Store.Settings.Theme = name; shell.ApplyTheme(); shell.Go("Games"); }));
                steps.Add(2200);
                steps.Add((Action)(() =>
                {
                    bool mine = name == "Horizon";
                    bool dark = mine || name == "Tiles" || name == "Still water";
                    Check(name + " is whole", Ui.Dusk == dark && (shell.Home.Dusk != null) == mine && (shell.Evening.Visibility == Visibility.Visible) == dark && (shell.Backdrop.Visibility == Visibility.Visible) == (name == "Classic"));
                    if (name == "Classic" || name == "Sky") Check("the buttons have the shape of " + name, shell.Home.First.Height == 68 && shell.Home.First.CornerRadius.Equals(Application.Current.Resources[Pill.Corner]));
                    Screen("t-" + steps.Count + "-" + name + "-" + Environment.TickCount % 100000);
                }));
            }
            steps.Add(300);
            steps.Add((Action)(() => { shell.Push(new SettingsScreen(shell, "Look", 1)); Tap(Nav.Accept); Tap(shell.Store.Settings.Color == "Gold" ? Nav.Down : Nav.Up); Tap(Nav.Accept); }));
            steps.Add(1200);
            steps.Add((Action)(() => { Check("another colour of light (" + shell.Store.Settings.Color + ")", shell.Store.Settings.Color != "Gold" && shell.Front is SettingsScreen); Screen("t-colour"); ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Background").Value[0].Change(1); }));
            steps.Add(1500);
            steps.Add((Action)(() => { Check("another theme in the settings (" + shell.Store.Settings.Theme + ")", !Ui.Dusk && shell.Front is SettingsScreen); Screen("t-settings-other"); shell.Store.Settings.Theme = "Horizon"; shell.ApplyTheme(); shell.Go("Games"); }));
            steps.Add(1800);
            steps.Add((Action)(() => { Check("and back", Ui.Dusk && shell.Evening.Seen != null); Screen("t-home-colour"); shell.Close(); }));
            InTurn(0, steps.ToArray());
        }
    }
}
