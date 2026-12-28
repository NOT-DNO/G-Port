using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--selftest folder --launch fifty", on a folder without data: how long fifty games take, and whether the time left is true. Nothing can be heard.</summary>
    static partial class SelfTest
    {
        static readonly string[] Fifty =
        {
            "PlayStation 2|God of War (USA)|Shadow of the Colossus (USA)|Tekken 5 (USA)|Burnout 3 - Takedown (USA)|Jak and Daxter - The Precursor Legacy (USA)|Ratchet & Clank (USA)|Need for Speed - Underground 2 (USA)|Resident Evil 4 (USA)|Metal Gear Solid 3 - Snake Eater (USA)|Bully (USA)|Kingdom Hearts (USA)|Final Fantasy X (USA)|Devil May Cry (USA)|Black (USA)|Okami (USA)|GTA VC|Silent Hill 2 (USA)",
            "PlayStation|Crash Bandicoot (USA)|Spyro the Dragon (USA)|Tekken 3 (USA)|Gran Turismo 2 (USA)|Resident Evil 2 (USA)|Castlevania - Symphony of the Night (USA)|MGS1",
            "Nintendo 64|Super Mario 64 (USA)|GoldenEye 007 (USA)|Legend of Zelda, The - Ocarina of Time (USA)|Banjo-Kazooie (USA)|SSB64",
            "Nintendo Switch|BOTW|Super Mario Odyssey|SSBU|Metroid Dread|Splatoon3",
            "PSP|God of War - Chains of Olympus (USA)|Daxter (USA)|LittleBigPlanet (Europe)",
            "PC|Hades|TheWitcher3|Cyberpunk2077|Elden Ring|DOOM Eternal|Portal 2|Celeste|Hollow Knight|GTA5|Stardew Valley|Cuphead|Terraria|RDR2"
        };

        static int RunFifty(LibraryStore store, bool arabic)
        {
            Check("nothing can be heard", AudioEngine.NoSound);
            store.Load();
            store.Settings.Language = arabic ? "Arabic" : "English";
            store.Settings.Theme = "Classic";
            store.Settings.Fullscreen = false;
            store.Settings.SetUp = true;
            ScanResult r = new ScanResult();
            foreach (string line in Fifty)
            {
                string[] p = line.Split('|');
                foreach (string name in p.Skip(1))
                    r.Games.Add(p[0] == "PC" ? new Game { Id = "user_" + r.Games.Count, Title = name, Platform = "PC", Source = Scanner.Manual, Launch = "uri", Target = "x:" }
                        : new Game { Id = "rom_f" + r.Games.Count, Title = Titles.FromFileName(name), Platform = p[0], Source = Scanner.Emulated, Launch = "rom", Target = "x:\\none\\" + name + ".bin" });
            }
            store.Merge(r);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            List<KeyValuePair<double, string>> told = new List<KeyValuePair<double, string>>();
            double art = 0, music = 0;
            shell.Loaded += delegate
            {
                shell.Art.QueueMissing();
                shell.Music.QueueMissing();
                shell.Send(Nav.Accept);
                shell.SetupStep(null, 5);
                Ui.After(7000, () => Screen("t-1-looking"));
                Ui.After(12000, () => Screen("t-2-later"));
                double next = 0;
                WaitFor(() =>
                {
                    ReadySetup f = shell.Front as ReadySetup;
                    if (f == null) return false;
                    double t = w.Elapsed.TotalSeconds;
                    if (art == 0 && shell.Art.Pending == 0) art = t;
                    if (music == 0 && shell.Music.Pending == 0) music = t;
                    if (t >= next && f.TimeLeft.Length > 0) { told.Add(new KeyValuePair<double, string>(t, f.TimeLeft)); next = t + 3; }
                    return f.Finished;
                }, 150, ok =>
                {
                    double end = w.Elapsed.TotalSeconds;
                    Check("fifty games in " + end.ToString("0") + " s (pictures " + art.ToString("0") + ", music " + music.ToString("0") + ")", ok && store.Games.Count == 50 && end < 75);
                    foreach (var t in told) report.AppendLine("note  at " + t.Key.ToString("0") + " s: " + t.Value + ", really " + (end - t.Key).ToString("0"));
                    Check("every game has a cover and a background", store.Games.All(g => g.CoverPath != null && g.HeroPath != null));
                    report.AppendLine("note  covers made here " + store.Games.Count(g => g.CoverPath.EndsWith("_madecover.jpg")) + ", without music " + store.Games.Count(MusicService.Missing) + ", Apple still to ask " + store.Games.Count(g => g.MusicHalf > 0));
                    foreach (Game g in store.Games) report.AppendLine("note  " + (g.FileTitle ?? "=") + " > " + g.Title + " | " + Path.GetFileName(g.CoverPath ?? "none") + " | " + (g.MusicName ?? "none") + " <" + (g.Music ?? "").Split(':')[0] + "> " + g.MusicHalf);
                    Screen("t-3-ready");
                    shell.Send(Nav.Accept);
                    Check("then the games", shell.Front is HomeScreen);
                    int left = store.Games.Count(g => g.MusicHalf > 0);
                    WaitFor(() => store.Games.Count(g => g.MusicHalf > 0) < left, left == 0 ? 0 : 70, done => { Check("Apple is asked afterwards, behind the games", done || left == 0); shell.Close(); });
                });
            };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }
    }
}