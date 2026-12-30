using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch finder", on a folder without data: games with bad file names, made up here, get their real names,
    /// covers, backgrounds and music, on the last page of the first setup. Then the user says which game one of them is.
    /// "finderarabic", "findersky" and so on: in Arabic, or with another theme. Nothing can be heard.
    /// </summary>
    static partial class SelfTest
    {
        static void PlainNames()
        {
            Check("plain: joined words", NameFinder.Plain(Titles.FromFileName("GodOfWar2.v1.0.2-NTSC")) == "God Of War 2");
            Check("plain: marks of a file name", NameFinder.Plain("Hades_II v0.9 [Some Words]") == "Hades II" && NameFinder.Plain("Hades_II-GROUP") == "Hades II" && NameFinder.Plain("Portal") == "Portal");
            Check("plain: real names stay", new[] { "Rune", "Spider-Man", "X-COM", "WALL-E", "SUPERHOT", "PAC-MAN", "Empress of the Deep" }.All(n => NameFinder.Plain(n) == n));
        }

        static int RunFinder(LibraryStore store, string launch)
        {
            Check("nothing can be heard", AudioEngine.NoSound);
            PlainNames();
            Check("nearly the same", NameFinder.Alike("thewitcher3", "thewicher3") > 0.86 && NameFinder.Alike("skate", "stalker") < 0.6);
            Check("numbers", NameFinder.Numbers("Hades II") == "2" && NameFinder.Numbers("Final Fantasy VII") == NameFinder.Numbers("Final Fantasy 7") && NameFinder.Numbers("Skate 3") != NameFinder.Numbers("Skate 2"));
            Check("lists of songs", MusicService.IsListOf("Skate 3 Soundtrack", "Skate 3") && !MusicService.IsListOf("Skate 3 party mix", "Skate 3") && !MusicService.IsListOf("NBA Live 06", "NBA 06"));
            Check("series", MusicService.SeriesOf("Crash Bandicoot: The Wrath of Cortex") == "Crash Bandicoot" && MusicService.SeriesOf("Skate 3") == null && MusicService.SeriesOf("The Warriors") == null);
            Check("consoles", GamesDb.SamePlatform("Sony Playstation 2", "PlayStation 2") && !GamesDb.SamePlatform("Sony Playstation 2", "PlayStation"));

            store.Load();
            store.Games.Clear(); // only the ones below
            string look = launch.Substring(6);
            store.Settings.Language = look == "arabic" ? "Arabic" : "English";
            store.Settings.Theme = Theme.Looks.FirstOrDefault(t => t.Equals(look, StringComparison.OrdinalIgnoreCase)) ?? "Classic";
            store.Settings.Fullscreen = false;
            store.Settings.SetUp = true;
            ScanResult r = new ScanResult();
            Action<string, string, string> add = (name, platform, serial) => r.Games.Add(new Game { Id = "rom_t" + r.Games.Count, Title = Titles.FromFileName(Path.GetFileNameWithoutExtension(name)), Platform = platform, Source = Scanner.Emulated, Launch = "rom", Target = "x:\\none\\" + name, Serial = serial });
            add("TOTK [0100F2C0115B6000][v0](some.site).xci", "Nintendo Switch", "0100F2C0115B6000");
            add("GTA SA.iso", "PlayStation 2", null);
            add("GodOfWar2.NTSC.iso", "PlayStation 2", null);
            add("Skate 3 (Europe, Australia) (En,Fr,De,Es,It,Nl).iso", "PlayStation 3", "BLES00760");
            add("FIFA Street 2 (Europe) (Demo).iso", "PlayStation 2", null);
            add("NBA 06 (USA).iso", "PlayStation 2", null);
            add("Disney G-Force (Europe) (De,It).iso", "PlayStation 2", null);
            r.Games.Add(new Game { Id = "user_1", Title = "RDR2", Platform = "PC", Source = Scanner.Manual, Launch = "uri", Target = "x:" });
            r.Games.Add(new Game { Id = "user_2", Title = "Zxqv Nothing", Platform = "PC", Source = Scanner.Manual, Launch = "uri", Target = "x:" });
            store.Merge(r);

            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            shell.Loaded += delegate
            {
                shell.Art.QueueMissing();
                shell.Music.QueueMissing();
                shell.Send(Nav.Accept);
                shell.SetupStep(null, 5);
                Ui.After(2500, () => Screen("f-1-looking"));
                WaitFor(() => shell.Front is ReadySetup && ((ReadySetup)shell.Front).Finished, 100, ok =>
                {
                    Check("all looked for in " + w.Elapsed.TotalSeconds.ToString("0") + " s", ok);
                    Func<int, Game> at = i => store.Games[i];
                    foreach (Game g in store.Games) report.AppendLine("note  " + (g.FileTitle ?? "=") + " > " + g.Title + " | cover " + Path.GetFileName(g.CoverPath ?? "none") + " | wide " + Path.GetFileName(g.HeroPath ?? "none") + " | music " + (g.MusicName ?? "none") + " <" + (g.Music ?? "").Split(':')[0] + ">");
                    Check("TOTK by its id", at(0).Title == "The Legend of Zelda: Tears of the Kingdom");
                    Check("GTA SA by what it stands for", Titles.Key(at(1).Title) == Titles.Key("Grand Theft Auto: San Andreas"));
                    Check("joined words", Titles.Key(at(2).Title).StartsWith("godofwar") && NameFinder.Numbers(at(2).Title) == "2");
                    Check("a good name stays", at(3).Title == "Skate 3" && at(3).FileTitle == null);
                    Check("RDR2", at(7).Title == "Red Dead Redemption 2");
                    Check("nobody knows this one, so it keeps its name", at(8).Title == "Zxqv Nothing");
                    Check("every game has a cover", store.Games.All(g => g.CoverPath != null));
                    Check("a real one if there is one", File.ReadAllText(Path.Combine(Paths.Data, "log.txt")).Contains("ERROR Online art") || store.Games.Take(8).All(g => !g.CoverPath.EndsWith("_madecover.jpg")));
                    Check("every game has a background", store.Games.All(g => g.HeroPath != null));
                    Check("music for the well known", new[] { 0, 1, 2, 3, 4, 7 }.All(i => at(i).Music != null));
                    ScanResult again = new ScanResult();
                    again.Games.Add(new Game { Id = "rom_t0", Title = "TOTK", Platform = "Nintendo Switch", Source = Scanner.Emulated, Launch = "rom", Target = at(0).Target });
                    again.FailedSources.Add(Scanner.Emulated);
                    store.Merge(again);
                    Check("the next scan keeps the real name", at(0).Title == "The Legend of Zelda: Tears of the Kingdom");
                    foreach (Game g in store.Games) g.Installed = true;
                    Screen("f-2-ready");
                    System.Diagnostics.Stopwatch waits = System.Diagnostics.Stopwatch.StartNew();
                    Check("it says that it goes on: " + ((ReadySetup)shell.Front).TimeLeft, ((ReadySetup)shell.Front).TimeLeft.Any(char.IsDigit));
                    Check("the games go round", ((ReadySetup)shell.Front).Celebrates);
                    foreach (int ms in new[] { 700, 1400, 3500, 6000 }) { int at1 = ms; Ui.After(ms, () => Screen("f-2-round-" + at1)); }
                    WaitFor(() => shell.Front is HomeScreen, 16, gone =>
                    {
                        Check("the games come by themselves, after " + waits.Elapsed.TotalSeconds.ToString("0.0") + " s, and the setup is over", gone && waits.Elapsed.TotalSeconds > 8 && waits.Elapsed.TotalSeconds < 14 && store.Settings.SetUp);
                        Reveal(at(8));
                        Ui.After(1500, () => { Screen("f-3-made"); Say(at(8)); });
                    });
                });
            };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>The user says which game it is, with a short name.</summary>
        static void Say(Game g)
        {
            shell.GameMenu(g);
            Ui.After(500, () =>
            {
                Screen("f-4-options");
                shell.Send(Nav.Back);
                shell.FixMenu(g);
                shell.SendText("\0");
                shell.SendText("BOTW");
                shell.Send(Nav.Accept);
                WaitFor(() => shell.Front is FixGame, 25, came =>
                {
                    Check("there are games to choose from", came);
                    if (!came) { shell.Close(); return; }
                    FixGame f = (FixGame)shell.Front;
                    for (int i = 0; i < f.Count; i++) report.AppendLine("note  choice: " + f.At(i).Name + " | " + f.At(i).Platform + " | " + f.At(i).Year);
                    Check("the right one is first", f.At(0).Name == "The Legend of Zelda: Breath of the Wild");
                    Ui.After(3500, () =>
                    {
                        Screen("f-5-which");
                        string cover = g.CoverPath, hero = g.HeroPath;
                        shell.Send(Nav.Down); shell.Send(Nav.Down); shell.Send(Nav.Down); shell.Send(Nav.Right); shell.Send(Nav.Up);
                        for (int i = 0; i < 20; i++) shell.Send(i < 10 ? Nav.Up : Nav.Left);
                        shell.Send(Nav.Accept);
                        Check("it has the name at once", g.Title == "The Legend of Zelda: Breath of the Wild" && shell.Front is HomeScreen);
                        WaitFor(() => !shell.Finding(g), 60, done =>
                        {
                            Check("and then the rest: " + Path.GetFileName(g.CoverPath ?? "none") + ", " + Path.GetFileName(g.HeroPath ?? "none") + ", " + (g.MusicName ?? "none"), done && g.CoverPath != null && g.CoverPath != cover && g.HeroPath != null && g.HeroPath != hero && g.Music != null);
                            Ui.After(2500, () =>
                            {
                                Screen("f-6-fixed");
                                shell.FindMissing();
                                WaitFor(() => shell.StillFinding == 0, 40, all => Ui.After(900, () => { Check("everything missing was looked for again", all); Screen("f-7-missing"); shell.Push(new SettingsScreen(shell, "Library", 2)); Ui.After(1200, () => { Screen("f-8-settings"); shell.Close(); }); }));
                            });
                        });
                    });
                });
            });
        }
    }
}
