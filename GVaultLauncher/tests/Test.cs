using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>
    /// "G-Port.exe --selftest folder" scans this PC into a throwaway library, walks through the screens
    /// with simulated input and writes pictures and a report. It never starts a game.
    /// Adding "--launch program.exe" instead tests starting, timing and closing that program.
    /// </summary>
    static partial class SelfTest
    {
        static Shell shell;
        static string dir;
        static readonly StringBuilder report = new StringBuilder();
        static int failures;

        static void Check(string what, bool ok)
        {
            report.AppendLine((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failures++;
        }

        /// <summary>Selects a game on the home row. The row holds the 14 played last, so an older one counts as just played, in the copied data only.</summary>
        static void Reveal(Game g)
        {
            List<Game> newer = shell.VisibleGames().Where(x => x != g && !x.IsApp && x.LastPlayed >= g.LastPlayed).ToList();
            if (!g.IsApp && newer.Count >= 14) g.LastPlayed = newer.Max(x => x.LastPlayed) + 1;
            shell.Home.Reveal(g);
        }
        public static int Run(string folder, string launch)
        {
            dir = folder;
            Directory.CreateDirectory(dir);
            Paths.Data = Path.Combine(dir, "data");
            LibraryStore store = new LibraryStore();
            if (launch != null && launch.StartsWith("look-")) return RunLook(store, launch);
            if (launch != null && launch.StartsWith("parts-")) return RunParts(store, launch);
            if (launch != null && launch.StartsWith("keys-")) return RunKeys(store, launch);
            if (launch != null && launch.StartsWith("shots-")) return RunShots(store, launch);
            if (launch != null && launch.StartsWith("night")) return RunNight(store, launch);
            if (launch != null && launch.StartsWith("waves-")) return RunWaves(store, launch);
            if (launch != null && launch.StartsWith("social-")) return RunSocial(store, launch);
            if (launch != null && launch.StartsWith("idle-")) return RunIdle(store, launch);
            if (launch != null && launch.StartsWith("safe")) return RunSafe(store, launch);
            if (launch == "music") return RunMusic(store);
            if (launch != null && launch.StartsWith("row-")) return RunRow(store, launch);
            if (launch != null && launch.StartsWith("songs-")) return RunSongs(store, launch);
            if (launch != null && launch.StartsWith("emulators")) return RunEmulators(store, launch);
            if (launch != null && launch.StartsWith("switch")) return RunSwitch(store, launch);
            if (launch != null && (launch.StartsWith("themes") || launch.StartsWith("lists"))) return RunSwitch(store, launch);
            if (launch == "levels") return RunLevels();
            if (launch != null && launch.StartsWith("controls")) return RunControls(store, launch);
            if (launch != null && launch.StartsWith("background")) return RunBackgrounds(store, launch);
            if (launch == "achievements") return RunAchievements(store);
            if (launch == "memory") { Program.Quicker(); return RunMemory(store); }
            if (launch != null && launch.StartsWith("startup")) { if (launch == "startup") Program.Quicker(); return RunStartup(store); }
            if (launch != null && launch.StartsWith("weak")) return RunWeak(store, launch);
            if (launch == "tiles") return RunTiles(store);
            if (launch != null && launch.StartsWith("colours")) return RunColours(store, launch);
            if (launch != null && launch.StartsWith("sharp-")) return RunSharp(store, launch);
            if (launch != null && launch.StartsWith("ram-")) return RunRam(store, launch);
            if (launch != null && (launch.StartsWith("all-") || launch.StartsWith("hop-") || launch.StartsWith("laps-") || launch.StartsWith("leaks-"))) return RunAll(store, launch);
            if (launch != null && launch.StartsWith("sizes-")) return RunSizes(store, launch);
            if (launch != null && launch.StartsWith("nogap")) return RunNoGap(store, launch);
            if (launch == "startersound") return RunStarterSound();
            if (launch != null && launch.StartsWith("starter")) return RunStarter(store, launch);
            if (launch != null && launch == "pictures") return RunPictures(store);
            if (launch != null && launch.StartsWith("sky")) return RunSky(store, launch);
            if (launch != null && launch.StartsWith("horizon")) return RunHorizon(store, launch);
            if (launch != null && launch.StartsWith("water")) return RunWater(store, launch);
            if (launch != null && launch.StartsWith("mosaic")) return RunMosaic(store, launch);
            if (launch != null && launch.StartsWith("classic")) return RunClassic(store, launch);
            if (launch == "newuser") return RunNewUser(store);
            if (launch == "fifty" || launch == "fiftyarabic") return RunFifty(store, launch == "fiftyarabic");
            if (launch != null && launch.StartsWith("finder")) return RunFinder(store, launch);
            if (launch == "loop") return RunLoop(store);
            if (launch == "living") return RunLiving(store);
            if (launch == "snap") return RunSnap(store);
            if (launch == "move") return RunMove();
            if (launch == "arabic") return RunArabic(store);
            if (launch == "start" || launch == "startarabic") return RunStart(store, launch == "startarabic");
            if (launch != null) return RunLaunch(store, launch);
            Units();
            store.Load();
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            ScanResult r = Scanner.Run(store.Settings, null);
            report.AppendLine("scan took " + w.ElapsedMilliseconds + " ms, failed sources: " + string.Join(",", r.FailedSources));
            store.Merge(r);
            int count = store.Games.Count;
            Check("second scan adds nothing", store.Merge(Scanner.Run(store.Settings, null)) == 0 && store.Games.Count == count);
            Emulators.Found = r.Emulators;
            foreach (Emulator e in r.Emulators) report.AppendLine("emulator " + e.Def.Name + " = " + e.Exe);

            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => Check("no UI exception: " + e.Exception, false);
            shell = new Shell(store, true);
            shell.WindowStyle = WindowStyle.None;
            shell.ShowActivated = false;
            shell.Left = -6000; // beside the screen
            shell.Top = 0;
            shell.Width = 1920;
            shell.Height = 1080;
            shell.ShowInTaskbar = false;
            shell.Art.QueueMissing();
            shell.Loaded += delegate { WaitForArt(0); };
            app.Run(shell);
            Check("sound device accepted audio (" + shell.Audio.Delivered + " buffers)", shell.Audio.Delivered > 50);

            foreach (Game g in store.Games)
            {
                report.AppendLine(string.Format("{0} | {1} | {2} | {3} | app={4} | serial={5} | {6} | cover={7} hero={8} logo={9}", g.Title, g.Source, g.Platform, g.Launch, g.IsApp, g.Serial, g.PlayTimeText, Name(g.CoverPath), Name(g.HeroPath), Name(g.Logo)));
                if (g.Launch != "rom") continue;
                Emulator e = Emulators.Choose(g);
                report.AppendLine("    " + (e == null ? "NO EMULATOR" : e.Exe + " " + Emulators.BuildArgs(e, g)));
            }
            return Finish();
        }

        static int Finish()
        {
            report.AppendLine(failures == 0 ? "PASSED" : failures + " FAILED");
            File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
            return failures;
        }

        /// <summary>Finds, loads and (muted) plays the music of every game here.</summary>
        static int RunMusic(LibraryStore store)
        {
            Check("album: exact", MusicService.IsSoundtrackOf("Crash Bandicoot: The Wrath of Cortex (Soundtrack)", "Crash Bandicoot: The Wrath of Cortex"));
            Check("album: film with the same name is refused", !MusicService.IsSoundtrackOf("Sleeping Dogs (Original Motion Picture Soundtrack)", "Sleeping Dogs"));
            Check("album: film whose music the game uses", MusicService.IsSoundtrackOf("The Warriors (The Original Motion Picture Soundtrack)", "The Warriors"));
            Check("album: song with the same name is refused", !MusicService.IsSoundtrackOf("Skate 3 - Single", "Skate 3"));
            Check("album: sequel is refused", !MusicService.IsSoundtrackOf("God of War: Ghost of Sparta (Original Soundtrack)", "God of War"));
            Check("fan music: theme of the part after the colon", MusicService.IsFanMusicOf("GTA San Andreas Theme (Piano Cover)", "Grand Theft Auto: San Andreas"));
            Check("fan music: something else is refused", !MusicService.IsFanMusicOf("Skate 3 Theme Park Dreams", "Skate 3") && !MusicService.IsFanMusicOf("San Andreas", "Grand Theft Auto: San Andreas"));
            Check("menu song by name", MenuSongs.Score("Audio/MUS_MainMenu.uasset") >= 100 && MenuSongs.Score("Main_Theme") >= 100 && MenuSongs.Score("Audio/UI/MainMenu/main_menu_select.wav") == 0 && MenuSongs.Score("Music/level3.ogg") == 30);
            store.Load();
            store.Settings.GameMusicVolume = 10; // the gain is checked, whatever volume the copied settings have
            store.Settings.OnlineMusic = store.Settings.GameMusic = true;
            store.Merge(Scanner.Run(store.Settings, null));
            foreach (Game g in store.Games) { g.MusicVersion = 0; g.Music = null; }
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => Check("no UI exception: " + e.Exception, false);
            shell = new Shell(store, true) { Width = 1280, Height = 720, Left = -6000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false };
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                shell.Art.QueueMissing();
                shell.Music.QueueMissing();
                WaitForMusic(w);
            };
            app.Run(shell);
            return Finish();
        }

        static void WaitForMusic(System.Diagnostics.Stopwatch w)
        {
            if (!shell.Music.Ready && w.Elapsed.TotalSeconds < 50) { Ui.After(300, () => WaitForMusic(w)); return; }
            report.AppendLine("looking up all music took " + (int)w.Elapsed.TotalSeconds + " s");
            Hear(shell.VisibleGames().Where(g => !g.IsApp).ToList(), 0);
        }

        static void Hear(List<Game> games, int n)
        {
            if (n >= games.Count) { shell.Focus((Game)null); Ui.After(1500, () => { Check("game music stops when leaving games", shell.Audio.PlayingFile == null); shell.Close(); }); return; }
            Game g = games[n];
            shell.Focus(g);
            Ui.After(2600, () =>
            {
                AudioEngine a = shell.Audio;
                string line = g.Title + ": " + (g.MusicName ?? "no track") + " [" + (g.Music ?? "-").Split(':')[0] + "] at " + a.PlayingSeconds.ToString("0.0") + " s, gain " + a.PlayingGain.ToString("0.00");
                if (g.Music == null) { report.AppendLine("note  " + line); Check("falls back to menu music", a.PlayingFile == null); }
                else Check(line, a.PlayingFile != null && a.PlayingSeconds > 0.5 && a.PlayingGain > 0.2);
                Hear(games, n + 1);
            });
        }

        /// <summary>Reads made-up files with known answers, then the real ones, and walks through the pages.</summary>
        static int RunAchievements(LibraryStore store)
        {
            byte[] schema = Encoding.UTF8.GetBytes("\0" + "7\0\0stats\0\0" + "1\0\0bits\0"
                + "\0" + "0\0\u0001name\0A\0\0display\0\0name\0\u0001english\0First\0\u0008\u0001icon\0a.jpg\0\u0001icon_gray\0b.jpg\0\u0008\u0008"
                + "\0" + "5\0\u0001name\0B\0\0display\0\u0001name\0Second\0\u0001hidden\0" + "1\0\u0001icon_gray\0c.jpg\0\u0008\u0008"
                + "\u0008\u0008\u0008\u0008\u0008");
            byte[] user = Encoding.UTF8.GetBytes("\0cache\0\0" + "1\0\u0002data\0\u0001\0\0\0\0AchievementTimes\0\u0002" + "0\0\u0010\0\0\0\u0008\u0008\u0008\u0008");
            AchievementSet s = Achievements.FromSteam("7", schema, user);
            Check("steam: one of two", s.All.Count == 2 && s.Done == 1 && s.All[0].Done && s.All[0].Name == "First" && s.All[0].Icon.EndsWith("/7/a.jpg"));
            Check("steam: hidden and locked", s.All[1].Secret && !s.All[1].Done && s.All[1].Name == "Second" && s.All[1].Icon.EndsWith("c.jpg"));
            Check("steam: never played", Achievements.FromSteam("7", schema, null).Done == 0);
            bool refused = false;
            try { Achievements.FromSteam("7", new byte[] { 0, 65, 66 }, null); } catch (InvalidDataException) { refused = true; }
            Check("steam: damaged file is refused", refused);

            // One table with two rows: trophy 0 is locked, trophy 1 was unlocked on 24 December 2026 at noon.
            byte[] state = new byte[0x50 + 2 * 0x70];
            state[11] = 1; state[0x33] = 6; state[0x37] = 0x60; state[0x3F] = 2; state[0x47] = 0x50;
            state[0xC0 + 19] = 1; state[0xC0 + 23] = 1;
            byte[] at = BitConverter.GetBytes(new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc).Ticks / 10);
            Array.Reverse(at);
            at.CopyTo(state, 0xC0 + 40);
            s = Achievements.FromPs3(Encoding.UTF8.GetBytes("\0\0<trophyconf><trophy id=\"000\" hidden=\"yes\" ttype=\"P\"><name>All</name></trophy><trophy id=\"001\" hidden=\"no\" ttype=\"G\"><name>One</name><detail>Do it</detail></trophy></trophyconf>\0"), state, "C:\\x");
            Check("ps3: one of two, with its date", s.All.Count == 2 && s.Done == 1 && s.All[0].Secret && !s.All[0].Done && s.All[1].Done && s.All[1].Grade == "Gold" && s.All[1].When.ToUniversalTime() == new DateTime(2026, 12, 24, 12, 0, 0));

            store.Load();
            ScanResult r = Scanner.Run(store.Settings, null);
            store.Merge(r);
            Emulators.Found = r.Emulators;
            foreach (Game g in store.Games.Where(x => x.Installed))
            {
                AchievementSet a = Achievements.Read(g, null);
                report.AppendLine("      " + g.Title + ": " + (a == null ? "none" : a.Done + " / " + a.All.Count + ", no name: " + a.All.Count(x => string.IsNullOrEmpty(x.Name)) + ", last: " + (a.Done == 0 ? "-" : a.All.Where(x => x.Done).OrderByDescending(x => x.When).Select(x => x.Name + " " + x.When.ToString("yyyy-MM-dd HH:mm")).First())));
                if (a != null) Check("unchanged files are not read again: " + g.Title, Achievements.Read(g, a.Stamp) == null);
            }
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(1000, () => { shell.Send(Nav.Accept); Ui.After(900, () => Tour(0)); }); };
            app.Run(shell);
            return Finish();
        }

        static readonly string[] Wanted = { "Enshrouded", "Skate 3", "The Warriors" };

        static void Tour(int n)
        {
            if (n == Wanted.Length) { shell.Close(); return; }
            Game g = shell.VisibleGames().FirstOrDefault(x => x.Title == Wanted[n]);
            if (g == null) { report.AppendLine("note  not on this PC: " + Wanted[n]); Tour(n + 1); return; }
            Reveal(g);
            Ui.After(1500, () =>
            {
                string tag = "ach" + n;
                Shot(tag + "-home");
                shell.Send(Nav.Down);
                shell.Send(Nav.Right); shell.Send(Nav.Right);
                bool fav = g.Favorite;
                shell.Send(Nav.Accept);
                Check("heart button works", g.Favorite != fav);
                shell.Send(Nav.Accept);
                Check("and again", g.Favorite == fav);
                shell.Send(Nav.Right);
                Ui.After(600, () =>
                {
                    Shot(tag + "-buttons");
                    if (Achievements.Known(g) == null)
                    {
                        shell.Send(Nav.Left); shell.Send(Nav.Accept);
                        Check("no trophy button without achievements", shell.Front is GameScreen);
                        Ui.After(700, () => { Shot(tag + "-details"); shell.Send(Nav.Back); shell.Send(Nav.Back); Tour(n + 1); });
                        return;
                    }
                    shell.Send(Nav.Accept);
                    Check("trophy button opens the list", shell.Front is AchievementsScreen);
                    Ui.After(2500, () =>
                    {
                        Shot(tag + "-list");
                        shell.Send(Nav.Last);
                        Ui.After(1500, () =>
                        {
                            Shot(tag + "-end");
                            shell.Send(Nav.NextTab);
                            Ui.After(900, () =>
                            {
                                Shot(tag + "-unlocked");
                                shell.Send(Nav.Back);
                                Check("Back returns home", shell.Front is HomeScreen);
                                shell.Send(Nav.Up);
                                shell.Send(Nav.Accept);
                                Check("Up then Select opens details", shell.Front is GameScreen);
                                Ui.After(900, () => { Shot(tag + "-details"); shell.Send(Nav.Back); Tour(n + 1); });
                            });
                        });
                    });
                });
            });
        }

        /// <summary>Presses every key and mouse button. Play is only checked by meaning, so no game starts.</summary>
        static int RunControls(LibraryStore store, string launch)
        {
            store.Load();
            if (launch.IndexOf('-') > 0) store.Settings.Theme = launch.Split('-')[1]; // "controls-Sky"
            store.Settings.Language = "English"; // in Arabic the next game is on the left
            Lang.Use("English");
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(1200, ControlSteps); };
            app.Run(shell);
            return Finish();
        }

        static bool Tap(System.Windows.Input.Key k) { return shell.Press(k, System.Windows.Input.ModifierKeys.None, false); }
        static bool Ctrl(System.Windows.Input.Key k) { return shell.Press(k, System.Windows.Input.ModifierKeys.Control, false); }

        static void ControlSteps()
        {
            System.Windows.Input.ModifierKeys none = System.Windows.Input.ModifierKeys.None, alt = System.Windows.Input.ModifierKeys.Alt;
            foreach (PadKind d in new[] { PadKind.Mouse, PadKind.Xbox, PadKind.PlayStation, PadKind.Keyboard }) { shell.SetDevice(d); shell.UpdateLayout(); Shot("welcome-" + d); }
            Check("Alt+F4 is left to Windows", !shell.Press(System.Windows.Input.Key.F4, alt, false));
            Tap(System.Windows.Input.Key.Enter);
            Ui.After(900, () =>
            {
                Check("Enter leaves the welcome screen", shell.Front is HomeScreen);
                Game first = shell.Focused;
                Tap(shell.Horizon ? System.Windows.Input.Key.Down : System.Windows.Input.Key.Right); // there the games stand one below the other
                Check("the next game", shell.Focused != first);
                Tap(System.Windows.Input.Key.End);
                Check("End goes last" + (shell.Focused == null ? "" : ": " + shell.Focused.Title), shell.Focused == null || ((shell.Evened || shell.Airy) && shell.Focused != first));
                Tap(System.Windows.Input.Key.Home);
                Check("Home goes first", shell.Focused == first);
                Check("Space means Play", Shell.KeyNav(System.Windows.Input.Key.Space, none, false) == Nav.Play);
                Check("Space types while typing", Shell.KeyNav(System.Windows.Input.Key.Space, none, true) == Nav.None);
                bool fav = first.Favorite;
                Ctrl(System.Windows.Input.Key.D);
                Check("Ctrl+D changes favorite", first.Favorite != fav);
                Ctrl(System.Windows.Input.Key.D);
                Card c = Cards(shell.Home).FirstOrDefault(x => x.Game == shell.Focused);
                if (c != null) Check("middle click on the game means Play", shell.MouseNav(System.Windows.Input.MouseButton.Middle, c) == Nav.Play);
                Check("middle click elsewhere does nothing", shell.MouseNav(System.Windows.Input.MouseButton.Middle, null) == Nav.None);
                Check("right click means Options", shell.MouseNav(System.Windows.Input.MouseButton.Right, c) == Nav.Options);
                Check("side button means Back", shell.MouseNav(System.Windows.Input.MouseButton.XButton1, null) == Nav.Back);

                Tap(System.Windows.Input.Key.F2);
                Check("F2 opens options", shell.Front is Sheet);
                Check("F1 waits while a menu is open", !Tap(System.Windows.Input.Key.F1) && shell.Front is Sheet);
                Tap(System.Windows.Input.Key.Escape);
                Check("Esc closes it", shell.Front is HomeScreen);
                Tap(System.Windows.Input.Key.F10);
                Check("F10 opens the menu", shell.Front is Sheet);
                Tap(System.Windows.Input.Key.Escape);
                string[] pages = { "Hub", "Home", "Home", "Library", "Store", "Search" }; // each theme has pages of its own, named alike
                bool prompt = false;
                for (int i = 0; i < 6; i++)
                {
                    Ctrl(System.Windows.Input.Key.D1 + i);
                    prompt = i == 5 && shell.Front is TextPrompt;
                    Check("Ctrl+" + (i + 1) + " opens " + shell.Front.GetType().Name, prompt || shell.Front.GetType().Name.Contains(pages[i]) || (i == 2 && (shell.Front is HorizonApps || shell.Front is SkyApps || shell.Front is TileApps || shell.Front is WaterApps)));
                }
                if (!prompt) { Rest(); return; } // a page to type in; its own tests write there
                shell.SendText("cra");
                Tap(System.Windows.Input.Key.F2);
                Check("F2 does nothing while typing", shell.Front is TextPrompt);
                Tap(System.Windows.Input.Key.Back);
                Ctrl(System.Windows.Input.Key.Back);
                shell.SendText("sleep");
                Tap(System.Windows.Input.Key.Enter);
                Check("typed search finds the game: " + (shell.Focused == null ? "-" : shell.Focused.Title), shell.Focused != null && shell.Focused.Title.StartsWith("Sleep"));
                Tap(System.Windows.Input.Key.Escape);
                Rest();
            });
        }

        static void Rest()
        {
                shell.Press(System.Windows.Input.Key.Left, System.Windows.Input.ModifierKeys.Alt, false);
                Check("Alt+Left goes back", shell.Front is HomeScreen);
                Tap(System.Windows.Input.Key.F4);
                Check("F4 opens the hub", shell.Front.GetType().Name.Contains("Hub"));
                if (shell.Evened || shell.Airy) { Tap(System.Windows.Input.Key.Escape); Check("Esc goes back", shell.Front is HomeScreen); } // no such hint on that page
                else Check("clicking the Back hint works", ClickHint(Nav.Back) && shell.Front is HomeScreen);
                Tap(System.Windows.Input.Key.F1);
                Check("F1 opens Controls", shell.Front is SettingsScreen);
                Tap(System.Windows.Input.Key.F1);
                Tap(System.Windows.Input.Key.Escape);
                if (shell.Tiled && shell.Front is SettingsScreen) Tap(System.Windows.Input.Key.Escape); // the first one goes from the page to its tile
                Check("F1 twice does not stack up", shell.Front is HomeScreen);
                Devices(0);
        }

        static readonly PadKind[] Kinds = { PadKind.Keyboard, PadKind.Mouse, PadKind.Xbox, PadKind.PlayStation };

        static void Devices(int i)
        {
            if (i == Kinds.Length)
            {
                shell.OpenControls();
                Ui.After(700, () => { Shot("controls"); shell.Close(); });
                return;
            }
            shell.SetDevice(Kinds[i]);
            Ui.After(900, () => { Shot("home-" + Kinds[i]); Devices(i + 1); });
        }

        static bool ClickHint(Nav n)
        {
            Border b = Borders(shell).FirstOrDefault(x => x.Tag is Nav && (Nav)x.Tag == n);
            if (b == null) return false;
            b.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            return true;
        }

        static IEnumerable<Border> Borders(DependencyObject o)
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(o); i++)
            {
                DependencyObject k = System.Windows.Media.VisualTreeHelper.GetChild(o, i);
                if (k is Border) yield return (Border)k;
                foreach (Border b in Borders(k)) yield return b;
            }
        }

        /// <summary>Rests a pretend mouse on the second tile and expects it to become the selected game.</summary>
        static void HoverSecond()
        {
            Card c = Cards(shell.Home).Skip(1).First();
            Shell.MouseMoved = true;
            c.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
            Check("hovering selects " + c.Game.Title, shell.Focused == c.Game);
            shell.Audio.Muted = true;
            Ui.After(3500, () => report.AppendLine("music on hover: " + (shell.Audio.PlayingFile == null ? "nothing yet" : c.Game.MusicName)));
        }

        static IEnumerable<Card> Cards(DependencyObject o)
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(o); i++)
            {
                DependencyObject k = System.Windows.Media.VisualTreeHelper.GetChild(o, i);
                if (k is Card) yield return (Card)k;
                else foreach (Card c in Cards(k)) yield return c;
            }
        }

        static int RunLaunch(LibraryStore store, string exe)
        {
            store.Load();
            store.Settings.Fullscreen = false; // it comes back after the game, and not over anyone's screen
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => Check("no UI exception: " + e.Exception, false);
            shell = new Shell(store, true) { Width = 1280, Height = 720, Left = -6000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                Game g = shell.AddFile(exe, false);
                Check("added as a game", g != null && !g.IsApp && g.Installed);
                Check("adding twice is refused", shell.AddFile(exe, false) == null && store.Games.Count == 1);
                shell.Launch(g);
                Check("session started", shell.IsRunning(g));
                Ui.After(6000, () =>
                {
                    Check("process seen", shell.Sessions.Current != null && shell.Sessions.Current.Running);
                    Check("launcher moved out of the way", shell.WindowState == WindowState.Minimized);
                });
                // The dummy ends by itself after 9 s; the watcher needs 6 s of silence to call it over.
                Ui.After(21000, () =>
                {
                    Check("session ended by itself", shell.Sessions.Current == null);
                    Check("launcher came back", shell.WindowState != WindowState.Minimized);
                    Check("playtime counted: " + g.PlaySeconds + " s", g.PlaySeconds >= 5 && g.PlaySeconds <= 11);
                    long before = g.PlaySeconds;
                    shell.Launch(g);
                    Ui.After(4000, () => shell.Sessions.Close());
                    Ui.After(14000, () =>
                    {
                        Check("closed on request", shell.Sessions.Current == null);
                        Check("launches=" + g.Launches + " total=" + g.PlaySeconds, g.Launches == 2 && g.PlaySeconds > before);
                        Game bad = new Game { Id = "bad", Title = "Missing", Launch = "rom", Platform = "PlayStation 2", Target = exe, Source = Scanner.Emulated };
                        string message = null;
                        try { shell.Sessions.Start(bad); } catch (LaunchException e) { message = e.Message; }
                        Check("no emulator gives a clear message: " + message, message != null && shell.Sessions.Current == null);
                        shell.Close();
                    });
                });
            };
            app.Run(shell);
            LibraryStore again = new LibraryStore();
            again.Load();
            Check("playtime survives a restart", again.Games.Count == 1 && again.Games[0].PlaySeconds == store.Games[0].PlaySeconds);
            return Finish();
        }

        static string Name(string p) { return p == null ? "-" : Path.GetFileName(p); }

        static void Units()
        {
            Check("title: article", Titles.FromFileName("Warriors, The (Europe) (En,Fr)") == "The Warriors");
            Check("title: subtitle", Titles.FromFileName("God of War - Ghost of Sparta (USA)") == "God of War: Ghost of Sparta");
            Check("title: dots", Titles.FromFileName("Some.Game.Name") == "Some Game Name");
            Check("key: trademark and edition", Titles.Key("The Witcher\u00AE 3: Gold Edition") == Titles.Key("Witcher 3"));
            string f = Path.Combine(dir, "t.vdf");
            File.WriteAllText(f, "\"a\" { \"p\" \"C:\\\\x\\\\y\" // note\n \"b\" { \"k\" \"v\" } }");
            Vdf v = Vdf.Load(f);
            Check("vdf", v["A"]["p"].Value == "C:\\x\\y" && v["a"]["b"]["k"].Value == "v" && v["no"]["way"].Value == null);

            // Merge must keep what the user did, and must not drop games when a store could not be read.
            LibraryStore s = new LibraryStore();
            ScanResult one = new ScanResult();
            one.Games.Add(new Game { Id = "x", Title = "Old", Source = "Steam", Platform = "PC", Launch = "uri" });
            s.Merge(one);
            s.Games[0].Favorite = true;
            s.Games[0].PlaySeconds = 90;
            ScanResult two = new ScanResult();
            two.Games.Add(new Game { Id = "x", Title = "New", Source = "Steam", Platform = "PC", Launch = "uri" });
            s.Merge(two);
            Check("merge keeps user data", s.Games.Count == 1 && s.Games[0].Title == "New" && s.Games[0].Favorite && s.Games[0].PlaySeconds == 90);
            ScanResult broken = new ScanResult();
            broken.FailedSources.Add("Steam");
            s.Merge(broken);
            Check("failed store keeps its games", s.Games[0].Installed);
            s.Merge(new ScanResult());
            Check("removed game is kept as uninstalled", s.Games.Count == 1 && !s.Games[0].Installed);

            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            foreach (Theme t in Theme.All)
            {
                short[] m = Synth.Ambient(t);
                double sum = 0;
                foreach (short x in m) sum += (double)x * x;
                double rms = Math.Sqrt(sum / m.Length);
                int seam = Math.Abs(m[0] - m[m.Length - 2]);
                Check("music " + t.Name + " rms=" + (int)rms + " peak=" + m.Max(x => Math.Abs((int)x)) + " seam=" + seam, rms > 1000 && seam < 1200);
                if (t == Theme.All[0]) WriteWav(Path.Combine(dir, "midnight.wav"), m);
            }
            report.AppendLine("music for all themes took " + w.ElapsedMilliseconds + " ms");
        }

        static void WriteWav(string file, short[] m)
        {
            using (BinaryWriter b = new BinaryWriter(File.Create(file)))
            {
                b.Write(Encoding.ASCII.GetBytes("RIFF")); b.Write(36 + m.Length * 2); b.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                b.Write(16); b.Write((short)1); b.Write((short)2); b.Write(44100); b.Write(176400); b.Write((short)4); b.Write((short)16);
                b.Write(Encoding.ASCII.GetBytes("data")); b.Write(m.Length * 2);
                byte[] raw = new byte[m.Length * 2];
                Buffer.BlockCopy(m, 0, raw, 0, raw.Length);
                b.Write(raw);
            }
        }

        static void WaitForArt(int tries)
        {
            if (shell.Art.Pending > 0 && tries < 90) { Ui.After(1000, () => WaitForArt(tries + 1)); return; }
            report.AppendLine("artwork took about " + tries + " s");
            shell.RefreshAll();
            Step(0);
        }

        static readonly object[][] Script =
        {
            new object[] { "welcome", "wait" }, new object[] { "home", Nav.Accept }, new object[] { "home-2", "hover", "wait" }, new object[] { "home-end", Nav.Right, Nav.Right, Nav.Right, Nav.Right, Nav.Right, Nav.Right },
            new object[] { "home-bar", Nav.Up, Nav.Right }, new object[] { "home-menu", Nav.Down, Nav.Back, Nav.Options }, new object[] { null, Nav.Back },
            new object[] { "home-apps", Nav.NextTab }, new object[] { null, Nav.PrevTab },
            new object[] { "hub", Nav.Hub, "wait" }, new object[] { "hub-library", Nav.NextTab, "wait" }, new object[] { "hub-latest", Nav.NextTab, "wait" }, new object[] { null, Nav.Hub },
            new object[] { "store", "store", "wait" }, new object[] { "store-row", Nav.Down, Nav.Right }, new object[] { "store-popular", Nav.NextTab, Nav.NextTab, "wait" }, new object[] { null, Nav.Back },
            new object[] { "library", "lib" }, new object[] { "library-moved", Nav.Down, Nav.Right, Nav.Right },
            new object[] { "library-filter", Nav.NextTab, Nav.NextTab }, new object[] { "library-search", Nav.Search, "text:cr" },
            new object[] { null, Nav.Back, Nav.Back, Nav.PrevTab, Nav.PrevTab }, new object[] { "game", Nav.Accept }, new object[] { null, Nav.Back, Nav.Back },
            new object[] { "settings-profile", "set" }, new object[] { "settings-theme", Nav.Down, Nav.Right, Nav.Accept },
            new object[] { "settings-sound", Nav.Back, Nav.Back, Nav.Down }, new object[] { "settings-controls", Nav.Down }, new object[] { "settings-library", Nav.Down }, new object[] { "settings-emulators", Nav.Down },
            new object[] { null, Nav.Back }, new object[] { "power", "power" }, new object[] { null, Nav.Back }, new object[] { "main-menu", Nav.Menu }, new object[] { null, Nav.Back },
            new object[] { "home-ember" }
        };

        static void Step(int n)
        {
            if (n >= Script.Length) { shell.Close(); return; }
            bool wait = false;
            foreach (object o in Script[n].Skip(1))
            {
                if (o is Nav) shell.Send((Nav)o);
                else if ((string)o == "wait") wait = true;
                else if ((string)o == "store") shell.Go("Store");
                else if ((string)o == "hover") HoverSecond();
                else if ((string)o == "lib") shell.OpenLibrary(false);
                else if ((string)o == "set") shell.OpenSettings();
                else if ((string)o == "power") shell.PowerMenu();
                else foreach (char c in ((string)o).Substring(5)) shell.SendText(c.ToString());
            }
            Ui.After(wait ? 3800 : 750, () =>
            {
                if (Script[n][0] != null) Shot((string)Script[n][0]);
                Step(n + 1);
            });
        }

        static void Shot(string name)
        {
            FrameworkElement e = (FrameworkElement)shell.Content;
            FrameworkElement host = (FrameworkElement)VisualTreeHelper.GetParent(e);
            RenderTargetBitmap b = new RenderTargetBitmap((int)host.ActualWidth, (int)host.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            b.Render(host);
            JpegBitmapEncoder j = new JpegBitmapEncoder { QualityLevel = 88 };
            j.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(Path.Combine(dir, name + ".jpg"))) j.Save(f);
        }
    }
}
