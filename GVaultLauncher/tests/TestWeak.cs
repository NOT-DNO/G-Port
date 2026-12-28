using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch weak": stores in unusual places, and which PC is spared. "--launch weak-Tiles": the work of the pages on a 4K window, with GPORT_LIGHT=0 or 1.</summary>
    static partial class SelfTest
    {
        static int RunWeak(LibraryStore store, string mode)
        {
            if (mode == "weak") { WeakUnits(); return Finish(); }
            store.Load();
            store.Settings.Theme = mode.Split('-')[1].Replace("_", " ");
            store.Settings.Motion = true;
            store.Settings.LivingPictures = false;
            store.Settings.Upscaler = Environment.GetEnvironmentVariable("GPORT_LIGHT") == "0" ? "4K" : ""; // what a 4K screen got by itself up to 3.9.44
            store.Settings.SetUp = true;
            string cores = Environment.GetEnvironmentVariable("GPORT_CORES");
            if (cores != null) System.Diagnostics.Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)((1L << int.Parse(cores)) - 1);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 3840, Height = 2160, Left = -9000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                WeakPart("welcome", 3, null, () =>
                {
                    Screen("w-welcome");
                    shell.Send(Nav.Accept);
                    Ui.After(3000, () =>
                    {
                        int n = 0;
                        System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                        t.Tick += delegate { shell.Send(n++ % 8 < 4 ? Nav.Right : Nav.Left); };
                        WeakPart("games, going from one to the next", 7, t, () => Ui.After(2500, () => WeakPart("games, resting", 5, null, () =>
                        {
                            Screen("w-games");
                            shell.Push(new SettingsScreen(shell, "Background", 0));
                            Ui.After(1200, () => WeakPart("settings", 3, null, () => { Screen("w-settings"); shell.Close(); }));
                        })));
                    });
                });
            };
            app.Run(shell);
            return Finish();
        }

        static void WeakPart(string name, int seconds, System.Windows.Threading.DispatcherTimer moving, Action then)
        {
            System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess();
            double cpu = me.TotalProcessorTime.TotalSeconds;
            List<double> gaps = new List<double>();
            System.Diagnostics.Stopwatch one = System.Diagnostics.Stopwatch.StartNew(), all = System.Diagnostics.Stopwatch.StartNew();
            TimeSpan last = TimeSpan.Zero;
            EventHandler h = (o, e) => { TimeSpan now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; last = now; gaps.Add(one.Elapsed.TotalMilliseconds); one.Restart(); };
            report.AppendLine("mark " + System.Diagnostics.Stopwatch.GetTimestamp() + " " + name);
            bool quiet = name == "games, resting"; // counting pictures is work as well
            if (!quiet) CompositionTarget.Rendering += h;
            if (moving != null) moving.Start();
            Ui.After(seconds * 1000, () =>
            {
                CompositionTarget.Rendering -= h;
                if (moving != null) moving.Stop();
                me.Refresh();
                double s = all.Elapsed.TotalSeconds;
                gaps.Sort();
                if (quiet) { report.AppendLine("pace " + name + ": processor " + ((me.TotalProcessorTime.TotalSeconds - cpu) / s * 100).ToString("0") + "% of one core, video " + shell.Backdrop.ClipVisible + ", " + me.PrivateMemorySize64 / 1048576 + " MB"); then(); return; }
                report.AppendLine("pace " + name + ": " + (gaps.Count / s).ToString("0") + " fps, 99% within " + gaps[(int)(gaps.Count * 0.99)].ToString("0") + " ms, longest " + gaps.Last().ToString("0") + " ms, processor " + ((me.TotalProcessorTime.TotalSeconds - cpu) / s * 100).ToString("0") + "% of one core, " + me.PrivateMemorySize64 / 1048576 + " MB");
                then();
            });
        }

        static void WeakUnits()
        {
            Check("a PC like a strong one is not spared", Power.Points(2, 8188, 12, 16000, 1920 * 1080) < 2 && Power.Points(2, 12000, 16, 32000, 3840 * 2160) < 2);
            Check("a small card with 8 threads is watched, not judged", Power.Points(2, 2048, 8, 8100, 1920 * 1080) < 2);
            Check("no graphics card, or four threads, or little memory", Power.Points(1, 0, 8, 16000, 1) >= 2 && Power.Points(2, 4000, 4, 16000, 1) >= 2 && Power.Points(2, 128, 8, 6000, 1) >= 2);
            Check("a 4K screen on a small card", Power.Points(2, 4096, 12, 16000, 3840 * 2160) >= 2);
            Power.Look();
            report.AppendLine("note " + File.ReadAllLines(Path.Combine(Paths.Data, "log.txt")).Last().Substring(20));

            string c = Path.Combine(dir, "common"), games = Path.Combine(dir, "places"), desk = Path.Combine(dir, "desk"), notes = Path.Combine(c, @"Epic\EpicGamesLauncher\Data\Manifests"), rocket = Path.Combine(games, @"rocketleague\Binaries\Win64");
            foreach (string d in new[] { notes, desk, rocket, Path.Combine(games, "One"), Path.Combine(games, "Two Worlds"), Path.Combine(c, @"Epic\UnrealEngineLauncher"), Path.Combine(games, @"VALORANT\live") }) Directory.CreateDirectory(d);
            string exe = Path.Combine(rocket, "RocketLeague.exe"), start = "com.epicgames.launcher://apps/aa%3Abb%3ASugar?action=launch&silent=true";
            File.WriteAllText(exe, "x");
            File.WriteAllText(Path.Combine(games, @"Two Worlds\two.exe"), "x");
            File.WriteAllText(Path.Combine(notes, "a.item"), "{ this is damaged");
            File.WriteAllText(Path.Combine(notes, "b.item"), Json.New().Serialize(new Dictionary<string, object> { { "AppName", "Uno" }, { "DisplayName", "The One" }, { "InstallLocation", Path.Combine(games, "One").Replace((char)92, (char)47) }, { "AppCategories", new[] { "public", "games" } } }));
            string url = Path.Combine(desk, "Rocket League.url");
            File.WriteAllText(url, "[InternetShortcut]\r\nURL=" + start + "\r\nIconFile=" + exe + "\r\n");
            Func<string, string, object> at = (app, d) => new Dictionary<string, object> { { "AppName", app }, { "NamespaceId", "n" }, { "ItemId", "i" }, { "InstallLocation", Path.Combine(games, d) } };
            File.WriteAllText(Path.Combine(c, @"Epic\UnrealEngineLauncher\LauncherInstalled.dat"), Json.New().Serialize(new Dictionary<string, object> { { "InstallationList", new[] { at("Uno", "One"), at("Sugar", "rocketleague"), at("Due", "Two Worlds"), at("Gone", "not there") } } }));
            string client = Path.Combine(games, "RiotClientServices.exe"), about = Path.Combine(c, @"Riot Games\Metadata\valorant.live");
            File.WriteAllText(client, "x");
            Directory.CreateDirectory(about);
            File.WriteAllText(Path.Combine(c, @"Riot Games\RiotClientInstalls.json"), Json.New().Serialize(new Dictionary<string, object> { { "rc_default", client.Replace((char)92, (char)47) } }));
            File.WriteAllText(Path.Combine(about, "valorant.live.product_settings.yaml"), "locale: en\nproduct_install_full_path: \"" + Path.Combine(games, @"VALORANT\live").Replace((char)92, (char)47) + "\"\n");
            foreach (string v in new[] { "version-old", "version-new" }) { string d = Path.Combine(dir, @"local\Roblox\Versions", v); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, Scanner.RobloxExe), "x"); }
            string robloxOld = Path.Combine(dir, @"local\Roblox\Versions\version-old", Scanner.RobloxExe);
            File.SetLastWriteTimeUtc(robloxOld, DateTime.UtcNow.AddDays(-3));

            Scanner.Common = c;
            Scanner.Local = Path.Combine(dir, "local");
            Scanner.ShortcutFolders = new[] { desk };
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            ScanResult r = Scanner.Run(new Settings(), null);
            report.AppendLine("note scan of this PC: " + w.ElapsedMilliseconds + " ms, failed: " + string.Join(",", r.FailedSources));
            foreach (Game g in r.Games.Where(x => x.Source != "Steam" && x.Source != Scanner.Emulated)) report.AppendLine("      " + g.Source + ": " + g.Title + " | " + g.Id + " | " + g.InstallDir);
            Func<string, Game> of = id => r.Games.FirstOrDefault(g => g.Id == id);
            Check("Epic: a damaged note hides nothing", of("epic_Uno") != null && of("epic_Uno").Title == "The One");
            Check("Epic: found by its shortcut, with the folder of the game", of("epic_Sugar") != null && of("epic_Sugar").Title == "Rocket League" && of("epic_Sugar").InstallDir == Path.Combine(games, "rocketleague"));
            Check("Epic: found in the second list, and what is gone is not", of("epic_Due") != null && of("epic_Due").Title == "Two Worlds" && of("epic_Gone") == null);
            Check("Riot", of("riot_valorant") != null && of("riot_valorant").Args == "--launch-product=valorant --launch-patchline=live" && of("riot_valorant").Target == client);
            Check("Roblox: the newest", of(Scanner.RobloxId) != null && of(Scanner.RobloxId).Target.Contains("version-new"));
            Check("the folder of a game known only by its address", Scanner.PlaceOfAddress(start) == Path.Combine(games, "rocketleague") && Scanner.PlaceOfAddress("steam://rungameid/1") == null);
            Scanner.Shortcut s = Scanner.ReadShortcut(url);
            Check("a shortcut", s.Address == start && Scanner.PlaceOf(s.Program) == Path.Combine(games, "rocketleague"));

            LibraryStore l = new LibraryStore();
            l.Games.Add(new Game { Id = "user_1", Title = "Rocket League", Source = Scanner.Manual, Platform = "PC", Launch = "uri", Target = start.Replace("aa%3Abb%3A", ""), Installed = true, Favorite = true, PlaySeconds = 9, Launches = 1 });
            l.Games.Add(new Game { Id = "user_2", Title = "Roblox Player", Source = Scanner.Manual, Platform = "PC", Launch = "exe", Target = robloxOld, Installed = true, StoreId = "5" });
            l.Merge(r);
            Game a = l.Games.Single(g => g.Title == "Rocket League"), b = l.Games.Single(g => (g.Target ?? "").EndsWith(Scanner.RobloxExe));
            Check("what was added by hand becomes the store's own, once, with its time", a.Id == "epic_Sugar" && a.Source == "Epic Games" && a.Favorite && a.PlaySeconds == 9 && a.InstallDir != null);
            Check("Roblox has its name, its newest program, and nothing of the wrong name", b.Id == Scanner.RobloxId && b.Title == "Roblox" && b.Target.Contains("version-new") && b.StoreId == null);
            int count = l.Games.Count;
            Check("a second scan adds nothing", l.Merge(Scanner.Run(new Settings(), null)) == 0 && l.Games.Count == count);
        }
    }
}
