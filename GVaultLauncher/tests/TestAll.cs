using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch all-Tiles" (or another theme; "all-Tiles-Arabic"): everything of one theme. Every colour, every setting, every page slowly and
    /// with a key held down, opening games, starting one, and six long rounds after which the memory must not have grown. Silent and beside the screen.
    /// A silent program "quietgame.exe" beside the data is started as the game; without it that part is left out.
    /// </summary>
    static partial class SelfTest
    {
        static readonly string[] AllPages = { "Hub", "Games", "Apps", "Library", "Store", "Search" };
        static readonly Nav[] Wander = { Nav.Right, Nav.Right, Nav.Down, Nav.Right, Nav.Left, Nav.Up, Nav.Left, Nav.Down, Nav.Right, Nav.Up };
        static string allLook;
        static bool allHops, allLaps, allLeaks;
        static int wandered, allLogged;

        static int RunAll(LibraryStore store, string launch)
        {
            Program.Quicker();
            string before = Path.Combine(Paths.Data, "log.txt");
            allLogged = File.Exists(before) ? File.ReadAllLines(before).Length : 0;
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; };
            allLook = launch.Split('-')[1].Replace('_', ' ');
            allHops = launch.StartsWith("hop-");
            allLeaks = launch.StartsWith("leaks-"); // every kind of page a dozen times: is a closed one let go?
            allLaps = launch.StartsWith("laps-"); // only the rounds, twice as many: does the memory really grow?
            Settings s = store.Settings;
            s.Theme = allLook;
            s.Color = "White";
            s.Motion = s.GameMusic = true;
            s.OnlineMusic = s.OnlineArt = false; // nothing is fetched for a test
            s.Fullscreen = false;
            s.TileSize = "Medium";
            s.Language = launch.EndsWith("-Arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(2600, () => { shell.Send(Nav.Accept); Ui.After(2600, () => One(AllJobs(), 0)); }); };
            Watch();
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            string log = Path.Combine(Paths.Data, "log.txt");
            if (File.Exists(log)) foreach (string line in File.ReadAllLines(log).Skip(allLogged).Where(l => l.IndexOf("Exception", StringComparison.Ordinal) >= 0).Distinct().Take(12)) report.AppendLine("note  log: " + line);
            return Finish();
        }

        static volatile int stage, beat;

        /// <summary>When a step does not end for 45 seconds, writes to stuck.txt which one it is and what the window's thread is doing.</summary>
        static void Watch()
        {
            System.Threading.Thread ui = System.Threading.Thread.CurrentThread;
            System.Windows.Threading.Dispatcher at = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            System.Threading.Thread w = new System.Threading.Thread(() =>
            {
                int was = -1, same = 0, wrote = 0;
                while (wrote < 3)
                {
                    int b = beat;
                    at.BeginInvoke((Action)(() => beat++));
                    System.Threading.Thread.Sleep(1000);
                    if (stage != was) { was = stage; same = 0; continue; }
                    if (++same < 45 || same % 5 != 0) continue;
                    string trace;
#pragma warning disable 618
                    ui.Suspend();
                    try { trace = new System.Diagnostics.StackTrace(ui, false).ToString(); } catch (Exception e) { trace = e.Message; }
                    finally { ui.Resume(); }
#pragma warning restore 618
                    wrote++;
                    File.AppendAllText(Path.Combine(dir, "stuck.txt"), "step " + was + ", the window " + (beat == b ? "does not answer" : "answers") + "\r\n" + trace + "\r\n");
                }
            }) { IsBackground = true };
            w.Start();
        }

        /// <summary>One after another; each says itself when it is done.</summary>
        static void One(List<Action<Action>> jobs, int n)
        {
            if (n >= jobs.Count) { shell.Close(); return; }
            stage = n;
            jobs[n](() => Ui.After(1, () => One(jobs, n + 1)));
        }

        static Action<Action> Do1(Action a, int wait) { return next => { a(); Ui.After(wait, next); }; }

        static List<Action<Action>> AllJobs()
        {
            List<Action<Action>> j = new List<Action<Action>>();
            j.Add(Do1(() => Check("the theme is on", Theme.LookOf(shell.Settings.Theme) == allLook), 100));
            if (allLeaks) { AllLeaks(j); return j; }
            if (allLaps) { AllRounds(j); return j; }
            if (allHops) { AllPages.Skip(5).ToList().ForEach(p => { j.Add(Do1(() => { wandered = 0; shell.Go(p); }, 1500)); j.Add(next => Pace(allLook + ", writing fast", 24, 90, () => shell.SendText(wandered++ % 6 < 3 ? "gre"[(wandered - 1) % 6].ToString() : "\b"), next)); }); AllHops(j); AllGames(j); return j; }
            AllColours(j);
            AllSettings(j);
            AllPaces(j);
            AllGames(j);
            AllStart(j);
            AllRounds(j);
            return j;
        }

        static void AllColours(List<Action<Action>> j)
        {
            foreach (Theme t in Theme.Colours)
            {
                string c = t.Name;
                j.Add(Do1(() => { shell.Settings.Color = c; shell.ApplyTheme(); shell.Go("Games"); }, 1500));
                j.Add(Do1(() => { Check("colour " + c, Theme.Get(shell.Settings).Colour == c && Theme.Get(shell.Settings).Name == allLook && shell.Front == shell.Home); Screen("c-" + c + "-games"); shell.Go("Library"); }, 1100));
                j.Add(Do1(() => { Screen("c-" + c + "-library"); shell.OpenSettings(); }, 500));
                j.Add(Do1(() => shell.Go("Games"), 200));
            }
            j.Add(Do1(() => { shell.Settings.Color = "White"; shell.ApplyTheme(); }, 500));
        }

        /// <summary>Every setting that is not a window of its own: to every value and back. Left out: what reaches the screen, Windows or the web.</summary>
        static void AllSettings(List<Action<Action>> j)
        {
            string[] not = { "Full screen", "Start with Windows", "Find game music online", "Download artwork", "Language", "Theme" };
            j.Add(Do1(() => shell.Push(new SettingsScreen(shell)), 500));
            j.Add(next =>
            {
                List<Action<Action>> all = new List<Action<Action>>();
                List<KeyValuePair<string, List<Setting>>> parts = ((SettingsScreen)shell.Front).Every;
                for (int p = 0; p < parts.Count; p++)
                {
                    string part = parts[p].Key;
                    all.Add(Do1(() => { shell.Go("Games"); shell.Push(new SettingsScreen(shell, part)); }, 350));
                    all.Add(Do1(() => { Screen("s-" + part); for (int i = 0; i < 6; i++) shell.Send(Nav.Down); for (int i = 0; i < 6; i++) shell.Send(Nav.Up); }, 150));
                    foreach (Setting x in parts[p].Value)
                    {
                        Setting s = x;
                        if (not.Any(k => s.Name == Lang.T(k)) || (s.Is == null && s.Set == null && !s.Turns)) continue;
                        string was = null;
                        if (s.Is != null)
                        {
                            all.Add(Do1(() => { was = s.Value(); s.Change(0); Check("setting " + s.Name + " changes", s.Value() != was); }, 250));
                            all.Add(Do1(() => { s.Change(0); Check("setting " + s.Name + " goes back", s.Value() == was); }, 250));
                        }
                        else if (s.Set != null)
                        {
                            all.Add(Do1(() => { was = s.Value(); s.Set(0); Check("setting " + s.Name + " at 0", s.Value() == Lang.T("Off")); }, 200));
                            all.Add(Do1(() => { for (int i = 1; i <= 10; i++) s.Change(1); Check("setting " + s.Name + " at 10", s.Value() == new string('\u25CF', 10)); }, 300));
                            all.Add(Do1(() => { s.Set(was == Lang.T("Off") ? 0 : was.Count(c => c == '\u25CF')); Check("setting " + s.Name + " goes back", s.Value() == was); }, 200));
                        }
                        else
                        {
                            HashSet<string> seen = new HashSet<string>();
                            all.Add(Do1(() => { was = s.Value(); seen.Add(was); }, 1));
                            for (int i = 0; i < 9; i++) all.Add(Do1(() => { if (seen.Count > 1 && s.Value() == was) return; s.Change(1); seen.Add(s.Value()); }, 60));
                            all.Add(Do1(() => Check("setting " + s.Name + ": " + string.Join(", ", seen), seen.Count > 1 && s.Value() == was), 60));
                        }
                    }
                }
                One2(all, 0, next);
            });
            foreach (string size in new[] { "Small", "Large", "Medium" })
            {
                string z = size;
                j.Add(Do1(() => { shell.Settings.TileSize = z; shell.Go("Games"); shell.RefreshAll(); }, 900));
                j.Add(next => { Screen("z-" + z); Held("games, tiles " + z, 20, 70, next); });
            }
            // On the page of settings itself, with the keys, slowly and fast.
            j.Add(Do1(() => shell.Push(new SettingsScreen(shell)), 500));
            j.Add(next => Pace(allLook + ", settings, from part to part", 9, 260, () => shell.Send(Nav.NextTab), next));
            j.Add(Do1(() => shell.Go("Games"), 500));
        }

        static void One2(List<Action<Action>> jobs, int n, Action done)
        {
            if (n >= jobs.Count) { done(); return; }
            jobs[n](() => Ui.After(1, () => One2(jobs, n + 1, done)));
        }

        static void Held(string what, int moves, int apart, Action next) { Pace(allLook + ", " + what, moves, apart, () => shell.Send(Wander[wandered++ % Wander.Length]), next); }

        static void AllPaces(List<Action<Action>> j)
        {
            foreach (string page in AllPages)
            {
                string p = page;
                j.Add(Do1(() => { wandered = 0; shell.Go(p); }, p == "Store" || p == "Hub" ? 4000 : 1500));
                j.Add(next => { Screen("p-" + p); Held(p + " slowly", 10, 320, next); });
                j.Add(next => Held(p + " fast", 40, 60, next));
                if (p == "Search")
                    j.Add(next => Pace(allLook + ", writing fast", 24, 90, () => shell.SendText(wandered++ % 6 < 3 ? "gre"[(wandered - 1) % 6].ToString() : "\b"), next));
                j.Add(Do1(() => { }, 700));
                j.Add(Do1(() => { Check(p + " is still there", shell.Front != null); Screen("q-" + p); }, 100));
            }
            AllHops(j);
        }

        /// <summary>Also by itself: "hop-Tiles", or another theme.</summary>
        static void AllHops(List<Action<Action>> j)
        {
            int k = 0;
            j.Add(next => Pace(allLook + ", from page to page slowly", 12, 1000, () => shell.Go(AllPages[k++ % 6]), next));
            j.Add(next => Pace(allLook + ", from page to page fast", 24, 220, () => shell.Go(AllPages[(k++ * 5) % 6]), next));
        }

        static void AllGames(List<Action<Action>> j)
        {
            int k = 0;
            j.Add(Do1(() => { shell.Go("Games"); shell.Home.Reveal(PlayGames()[0]); }, 1200)); // not on "Add a game", which would open a window of Windows
            Action step = () =>
            {
                if (shell.Front is GameScreen) shell.Send(Nav.Back); else if (k++ % 2 == 0) shell.Send(Nav.Accept); else { shell.Send(Nav.Back); shell.Go("Games"); Reveal(PlayGames()[k / 2 % PlayGames().Count]); }
            };
            j.Add(next => Pace(allLook + ", opening games slowly", 18, 800, step, next));
            j.Add(Do1(() => shell.Go("Games"), 900));
            j.Add(next => Pace(allLook + ", opening games fast", 30, 170, step, next));
            j.Add(Do1(() => { shell.Go("Games"); shell.Push(new GameScreen(shell, PlayGames()[0])); }, 1200));
            j.Add(Do1(() => { Check("a game's page", shell.Front is GameScreen); Screen("g-game"); shell.GameMenu(PlayGames()[0]); }, 600));
            j.Add(Do1(() => { Screen("g-menu"); shell.Send(Nav.Back); shell.Send(Nav.Back); }, 600));
        }

        static List<Game> PlayGames() { return shell.VisibleGames().Where(g => !g.IsApp && g.Id != "quiet").ToList(); }

        static void AllStart(List<Action<Action>> j)
        {
            string exe = Path.Combine(dir, "quietgame.exe");
            if (!File.Exists(exe)) { j.Add(Do1(() => report.AppendLine("note  no quietgame.exe: starting a game was not checked"), 1)); return; }
            Game g = new Game { Id = "quiet", Title = "Quiet Game", Launch = "exe", Platform = "PC", Source = Scanner.Manual, Target = exe, InstallDir = dir, Installed = true };
            j.Add(Do1(() => { shell.Go("Games"); shell.Launch(g); }, 1200));
            j.Add(Do1(() => { Check("the game is starting", shell.Sessions.Current != null && shell.IsRunning(g)); Screen("g-starting"); }, 100));
            j.Add(next => WaitFor(() => shell.WindowState == WindowState.Minimized, 12, ok => { Check("the launcher goes out of the way", ok); next(); }));
            j.Add(next => WaitFor(() => shell.Sessions.Current == null && shell.WindowState != WindowState.Minimized, 40, ok => { Check("and comes back when the game ends", ok); Ui.After(1500, next); }));
            j.Add(Do1(() => { Check("the time was counted (" + g.Launches + " start)", g.Launches == 1 && g.LastPlayed > 0); Check("home again", shell.Front == shell.Home); Screen("g-back"); }, 300));
        }

        static void AllLeaks(List<Action<Action>> j)
        {
            Dictionary<string, Action> kinds = new Dictionary<string, Action>();
            foreach (string page in AllPages) { string p = page; if (p != "Games") kinds[p] = () => shell.Go(p); }
            int turn = 0;
            kinds["a game"] = () => { List<Game> l = PlayGames(); shell.Push(new GameScreen(shell, l[turn++ % 4])); };
            kinds["settings"] = () => shell.OpenSettings();
            foreach (KeyValuePair<string, Action> kind in kinds)
            {
                string name = kind.Key;
                Action open = kind.Value;
                List<WeakReference> all = new List<WeakReference>();
                long before = 0;
                Action clean = () => { for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } };
                for (int i = 0; i < 14; i++)
                {
                    int n = i;
                    j.Add(Do1(open, 330));
                    j.Add(Do1(() => { shell.Send(Nav.Right); shell.Send(Nav.Down); if (n > 1) all.Add(new WeakReference(shell.Front)); }, 60));
                    j.Add(Do1(() => shell.Go("Games"), n == 1 ? 1400 : 120));
                    if (n == 1) j.Add(Do1(() => { clean(); before = Memory(); }, 50));
                }
                j.Add(Do1(clean, 1500));
                j.Add(Do1(() => { clean(); int held = all.Select(w => w.Target).Where(x => x != null && x != shell.Front).Distinct().Count(); /* a page that is used again is one, and no leak */ Check(name + ": of 12 closed ones " + held + " are still held, memory " + before + " to " + Memory() + " MB", held < 4); }, 50));
            }
        }

        static void AllRounds(List<Action<Action>> j)
        {
            List<long> after = new List<long>();
            int Rounds = allLaps ? 14 : 6;
            for (int r = 0; r <= Rounds; r++)
            {
                int round = r;
                if (r > 0)
                {
                    foreach (string page in AllPages) { string p = page; j.Add(Do1(() => shell.Go(p), 650)); for (int i = 0; i < 5; i++) j.Add(Do1(() => shell.Send(Wander[wandered++ % Wander.Length]), 130)); }
                    for (int i = 0; i < 8; i++)
                    {
                        int n = i;
                        j.Add(Do1(() => { shell.Go("Games"); List<Game> l = PlayGames(); shell.Push(new GameScreen(shell, l[(n + round * 3) % l.Count])); }, 420));
                    }
                    j.Add(Do1(() => { shell.Go("Games"); shell.OpenSettings(); }, 300));
                }
                j.Add(Do1(() => shell.Go("Games"), 2500));
                j.Add(Do1(() =>
                {
                    for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
                    long m = Memory();
                    after.Add(m);
                    int handles; using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess()) handles = me.HandleCount;
                    report.AppendLine("mem   " + allLook + (round == 0 ? " before the rounds: " : " after round " + round + ": ") + m + " MB, of it .NET " + GC.GetTotalMemory(false) / 1048576 + ", covers " + Images.Held / 1048576 + ", handles " + handles);
                }, 100));
            }
            if (allLaps) { j.Add(Do1(() => { double a = after.Skip(1).Take(5).Average(), b = after.Skip(10).Average(); Check("the first five rounds " + a.ToString("0") + " MB, the last five " + b.ToString("0") + " MB", b - a < 25); }, 1)); return; }
            j.Add(Do1(() => Check("the memory does not keep growing (" + string.Join(", ", after) + " MB)", after.Skip(4).Min() - after.Skip(1).Take(3).Min() < 40), 1)); // the least of the last three against the least of the first three: it goes up and down with what is being drawn
        }
    }
}
