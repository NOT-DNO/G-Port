using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch sky": the Sky theme. "skyarabic" does it in Arabic, "skygold" and so on in another colour.</summary>
    static partial class SelfTest
    {
        static int skyFrames, skyWrong;
        static string skyLaunch;

        static int RunSky(LibraryStore store, string launch)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.LivingPictures = true;
            store.Settings.Theme = "Sky";
            store.Settings.Color = "White";
            foreach (Theme c in Theme.Colours) if (launch.EndsWith(c.Name.ToLowerInvariant())) store.Settings.Color = c.Name;
            skyLaunch = launch;
            store.Settings.Language = launch.EndsWith("arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                Ui.After(2600, () =>
                {
                    Screen("s-00-welcome");
                    Check("the starter stays dark", !Ui.Airy && Ui.White.Color == Colors.White);
                    shell.Send(Nav.Accept);
                    Ui.After(2600, launch == "sky" ? (Action)SkyHome : launch.StartsWith("skypages") ? SkyPages : launch == "skyspeed" ? (Action)SkySpeed : SkyShort);
                });
            };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>The painting on the sky may only be the selected game's.</summary>
        static void SkyRight(object o, EventArgs e)
        {
            if (!(shell.Front == shell.Home || shell.Front is SkyLibrary || shell.Front is SkySearch) || shell.Painting.Seen == null || shell.Focused == null) return;
            skyFrames++;
            if (shell.Painting.Seen != shell.Focused.HeroPath && shell.Painting.Seen != shell.Focused.CoverPath) skyWrong++;
        }


        /// <summary>Every page of the Sky, one after the other: "skypages" and "skypagesarabic".</summary>
        static void SkyPages()
        {
            Game was = null;
            int part = 0;
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            then(200, () => shell.Go("Hub"));
            then(4500, () => { SkyHub h = At<SkyHub>(); Check("there is news (" + h.Stories + ")", h.Stories > 0); Check("their pictures are there", h.Painted); Check("the first is behind the page", shell.Painting.Seen != null && shell.Painting.Shape == null); Screen("p-01-hub"); Tap(Nav.Right); });
            then(170, () => Screen("p-01-hub-moving"));
            then(2200, () => { Check("right opens the next", ((SkyHub)shell.Front).At == 1); Screen("p-02-hub-second"); for (int i = 0; i < 5; i++) Tap(Nav.Right); });
            then(1700, () => { Screen("p-02-hub-further"); Tap(Nav.Down); });
            then(700, () => { Check("down goes to your games", ((SkyHub)shell.Front).AtGames); Tap(Nav.Right); });
            then(500, () => { Screen("p-03-hub-games"); Tap(Nav.NextTab); });
            then(2800, () => { Screen("p-04-hub-latest"); Tap(Nav.Down); Tap(Nav.Accept); });
            then(1800, () => { At<GameScreen>(); Tap(Nav.Back); });
            then(600, () => { At<SkyHub>(); shell.Go("Library"); });
            then(1900, () => { SkyLibrary l = At<SkyLibrary>(); Check("the horizon is the chosen game", shell.Painting.Seen == Shell.PictureOf(l.Chosen) && shell.Painting.Shape == Canvass.Library); Screen("p-05-library"); Tap(Nav.Right); Tap(Nav.Right); });
            then(1700, () => { Screen("p-06-library-third"); Tap(Nav.Down); });
            then(1700, () => { Screen("p-07-library-row2"); Tap(Nav.First); Tap(Nav.Up); });
            then(400, () => { Screen("p-08-library-filters"); int n = ((SkyLibrary)shell.Front).Count; Tap(Nav.Right); Check("another filter", ((SkyLibrary)shell.Front).Count != n); });
            then(1500, () => { Screen("p-09-library-filtered"); Tap(Nav.Left); Tap(Nav.Left); });
            then(400, () => { Screen("p-10-library-sort"); Tap(Nav.Down); Tap(Nav.Right); Tap(Nav.Accept); });
            then(1900, () => { GameScreen g = At<GameScreen>(); Check("its picture is there", shell.Painting.Seen == Shell.PictureOf(g.Game) && shell.Painting.Shape == Canvass.Game); Screen("p-11-game"); Tap(Nav.Right); });
            then(300, () => { Screen("p-12-game-heart"); Tap(Nav.Options); });
            then(500, () => { Screen("p-13-game-menu"); Tap(Nav.Back); Tap(Nav.Back); });
            then(1300, () => { At<SkyLibrary>(); Check("back in the library with its painting", shell.Painting.Shape == Canvass.Library && shell.Painting.Seen != null); Game g = shell.VisibleGames().FirstOrDefault(x => Achievements.Known(x) != null); if (g != null) shell.Push(new GameScreen(shell, g)); });
            then(1900, () => { Screen("p-14-game-won"); shell.OpenAchievements(((GameScreen)shell.Front).Game); });
            then(1200, () => { Screen("p-15-achievements"); Tap(Nav.Back); shell.Push(new GameScreen(shell, shell.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => x.Title.Length).First())); });
            then(1900, () => { Screen("p-16-game-long"); shell.Go("Store"); });
            int half = steps.Count;
            then(6000, () => { SkyStore x = At<SkyStore>(); Check("there are offers (" + x.Offers + ")", x.Offers > 0); Check("the first is painted", shell.Painting.Seen != null && shell.Painting.Shape == Canvass.Store); Screen("p-17-store"); Tap(Nav.Down); });
            then(2500, () => { Screen("p-18-store-second"); for (int i = 0; i < 6; i++) Tap(Nav.Down); });
            then(2500, () => { Screen("p-19-store-further"); Tap(Nav.NextTab); });
            then(4000, () => { Screen("p-20-store-new"); shell.Go("Apps"); });
            then(1700, () => { SkyApps a = At<SkyApps>(); Check("there are apps", a.Count > 1); was = a.Chosen; Screen("p-21-apps"); Tap(Nav.Right); });
            then(900, () => { Check("right opens another", ((SkyApps)shell.Front).Chosen != was); Screen("p-22-apps-second"); Tap(Nav.Down); });
            then(300, () => { Screen("p-23-apps-open"); if (((SkyApps)shell.Front).Shelf > 0) Tap(Nav.Down); });
            then(500, () => { Screen("p-24-apps-games"); Tap(Nav.Back); for (int i = 0; i < 9 && ((SkyApps)shell.Front).Chosen != null; i++) Tap(Nav.Left); });
            then(900, () => { Screen("p-25-apps-add"); Tap(Nav.PrevTab); Check("the games are before the apps", shell.Front == shell.Home); shell.Go("Search"); });
            then(1900, () => { At<SkySearch>(); Screen("p-26-search"); foreach (char c in "er") shell.SendText(c.ToString()); });
            then(1900, () => { SkySearch x = At<SkySearch>(); Check("what is found fits", x.Found.Count > 0 && x.Found.All(g => Titles.Key(g.Title).Contains("er"))); Check("the best is behind the page", shell.Painting.Seen == Shell.PictureOf(x.Chosen)); Screen("p-27-search-er"); Tap(Nav.Right); });
            then(1700, () => { Screen("p-28-search-next"); shell.SendText("zzz"); });
            then(900, () => { Screen("p-29-search-none"); Tap(Nav.Back); Check("back clears the letters", shell.Front is SkySearch && ((SkySearch)shell.Front).Found.Count > 3); Tap(Nav.Up); Tap(Nav.Accept); });
            then(700, () => { At<TextPrompt>(); Screen("p-30-search-keys"); Tap(Nav.Back); shell.Go("Games"); shell.OpenSettings(); });
            then(1500, () => { At<SettingsScreen>(); Screen("p-31-settings"); });
            for (int i = 1; i < 9; i++) then(450, () => { Tap(Nav.Right); part++; });
            // Each one is looked at just before the next: the steps above and these are woven below.
            List<object> woven = new List<object>();
            int at = steps.Count - 16;
            woven.AddRange(steps.Take(at));
            for (int i = at; i < steps.Count; i += 2)
            {
                int k = (i - at) / 2 + 1;
                woven.Add(steps[i]);
                woven.Add(steps[i + 1]);
                woven.Add(500);
                woven.Add((Action)(() => { Check("part " + k, ((SettingsScreen)shell.Front).Part == k); Screen("p-32-settings-" + k); }));
            }
            if (skyLaunch.StartsWith("skypagesone")) { InTurn(0, woven.Take(half).Concat(new object[] { 500, (Action)(() => shell.Close()) }).ToArray()); return; }
            if (skyLaunch.StartsWith("skypagestwo")) woven = new object[] { 200, (Action)(() => shell.Go("Store")) }.Concat(woven.Skip(half)).ToList();
            InTurn(0, woven.Concat(new object[] {
                300, (Action)(() => { for (int i = 0; i < 7; i++) Tap(Nav.Left); Tap(Nav.Down); }),
                500, (Action)(() => { Screen("p-41-look"); shell.GoBack(); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                400, (Action)(() => { Screen("p-42-theme"); ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Background").Value[0].Change(1); }),
                1500, (Action)(() => { Check("another theme, dark settings", !shell.Airy && !Ui.Airy && shell.Front is SettingsScreen); Screen("p-45-classic"); shell.Store.Settings.Theme = "Sky"; shell.ApplyTheme(); shell.Go("Games"); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                1500, (Action)(() => { Check("back in the sky", shell.Airy && Ui.Airy && shell.Front is SettingsScreen); Screen("p-46-sky-again"); Tap(Nav.Accept); Tap(Nav.Back); Tap(Nav.Back); Tap(Nav.Back); }),
                1500, (Action)(() => { Check("home again", shell.Front == shell.Home && shell.Painting.Shape == Canvass.Home && shell.Painting.Seen != null); Screen("p-47-home"); shell.Close(); }) }).ToArray());
        }

        /// <summary>How smoothly the pages move.</summary>
        static void SkySpeed()
        {
            CompositionTarget.Rendering += SkyRight;
            InTurn(0, 200, (Action)(() => shell.Go("Library")), 1500, (Action)(() => Pace("library, calm moves", 14, 230, BackAndForth(7), () => Pace("library, a key held down", 40, 70, BackAndForth(7), () =>
            {
                int d = 0;
                Pace("library, rows", 12, 300, () => Tap(d++ % 2 == 0 ? Nav.Down : Nav.Up), () => { shell.Go("Apps"); Ui.After(1300, () => Pace("apps", 12, 260, () => Tap(Nav.Right), () => { shell.Go("Search"); Ui.After(1300, () => Pace("search", 12, 260, () => Tap(Nav.Right), () => { shell.Go("Store"); Ui.After(5000, () => Pace("store", 12, 260, () => Tap(Nav.Down), () => { shell.Go("Hub"); Ui.After(3500, () => Pace("hub", 10, 300, () => Tap(Nav.Right), () =>
                {
                    CompositionTarget.Rendering -= SkyRight;
                    Check("no other game's picture beside a name (" + skyWrong + " of " + skyFrames + " frames)", skyWrong == 0 && skyFrames > 100);
                    shell.Close();
                })); })); })); })); });
            }))));
        }
        static void SkyShort()
        {
            InTurn(0,
                0, (Action)(() => { Screen("s-01-home"); shell.Send(Nav.Right); }),
                1500, (Action)(() => { Screen("s-02-second"); shell.Send(Nav.Down); }),
                400, (Action)(() => { Screen("s-03-buttons"); shell.Send(Nav.Up); shell.Go("Apps"); }),
                1500, (Action)(() => { Screen("s-04-apps"); shell.Send(Nav.Left); }),
                1200, (Action)(() => { Screen("s-05-add"); shell.Close(); }));
        }

        static void SkyHome()
        {
            SkyWall w = shell.Home.Wall;
            int n = w.Tiles.Count;
            Check("the games are a wall", shell.Home.Airy && n > 5);
            Check("words are dark now", Ui.Airy && Ui.White.Color != Colors.White);
            Check("every cover in sight has its picture", w.Tiles.Where(t => t.Cover != null && t.Place.Width > 0).All(t => t.HasPicture));
            Check("the game is behind the page", shell.Painting.Page.Last != null && shell.Painting.Page.Opacity > 0.9);
            Check("the first game is painted", shell.Painting.Seen != null && shell.Painting.Seen == shell.Focused.HeroPath);
            Screen("s-01-home");
            Game first = shell.Focused;
            CompositionTarget.Rendering += SkyRight;
            InTurn(0,
                0, (Action)(() => shell.Send(Nav.Right)),
                90, (Action)(() => Screen("s-02-moving")),
                330, (Action)(() => Screen("s-02b-ink")),
                330, (Action)(() => Screen("s-02c-ink")),
                1400, (Action)(() => { Check("right opens another game", shell.Focused != first); Screen("s-03-second"); shell.Send(Nav.Left); }),
                500, (Action)(() => { Check("left goes back", shell.Focused == first); shell.Send(Nav.Left); }),
                900, (Action)(() => { Screen("s-04-around"); Check("before the first comes the last", w.Tiles[n - 1].Of == shell.Focused); shell.Send(Nav.First); }),
                600, (Action)(() => shell.Send(Nav.Down)),
                400, (Action)(() => { Screen("s-05-play"); shell.Send(Nav.Right); }),
                400, (Action)(() => { Screen("s-06-details"); shell.Send(Nav.Up); shell.Send(Nav.Up); }),
                400, (Action)(() => { Screen("s-07-bar"); shell.Send(Nav.Down); shell.Send(Nav.Options); }),
                700, (Action)(() => { Screen("s-08-menu"); shell.Send(Nav.Back); shell.Toast("3 new items in your library"); }),
                600, (Action)(() => { Screen("s-09-toast"); shell.Send(Nav.First); }),
                600, (Action)(() => Pace("home, 24 calm moves", 24, 230, BackAndForth(n - 1), () => { shell.Send(Nav.First); Ui.After(700, () => Pace("home, a key held down", 40, 70, BackAndForth(n - 1), SkyOn)); })));
        }

        static void SkyOn()
        {
            InTurn(0,
                900, (Action)(() =>
                {
                    CompositionTarget.Rendering -= SkyRight;
                    Check("no other game's picture beside a name (" + skyWrong + " of " + skyFrames + " frames)", skyWrong == 0 && skyFrames > 100);
                    int d = 0;
                    foreach (Game g in shell.VisibleGames().Where(x => !x.IsApp && x.HeroPath != null).OrderBy(x => x.Title).Take(4))
                    {
                        Game me = g;
                        int k = d++;
                        Ui.After(k * 1100, () => shell.Home.Reveal(me));
                        Ui.After(k * 1100 + 1000, () => Screen("s-1" + k + "-game"));
                    }
                }),
                4700, (Action)(() => shell.Go("Apps")),
                1500, (Action)(() => { Screen("s-20-apps"); shell.Store.Settings.Theme = "Classic"; shell.ApplyTheme(); shell.Go("Games"); }),
                1800, (Action)(() => { Check("another theme is dark again", !Ui.Airy && Ui.White.Color == Colors.White && !shell.Home.Airy && shell.Backdrop.Visibility == Visibility.Visible && shell.Painting.Visibility != Visibility.Visible); Screen("s-21-orbit"); shell.Store.Settings.Theme = "Sky"; shell.ApplyTheme(); shell.Go("Games"); }),
                1800, (Action)(() => { Check("and back to the sky", Ui.Airy && shell.Home.Airy && shell.Painting.Seen != null); Screen("s-22-back"); shell.Close(); }));
        }
    }
}
