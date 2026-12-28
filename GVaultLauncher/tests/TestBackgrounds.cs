using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch backgrounds": pictures move and trailers load, fade in and go round.
    /// "--launch background-loop": one video, three times round.
    /// "--launch background-rules": when videos must stop, and each choice a user can make.
    /// "--launch background-faults": leaving during a slow download, bad files and leftovers.
    /// If the folder holds a dummy.exe, it also checks that starting a program releases the video.
    /// </summary>
    static partial class SelfTest
    {
        static Backdrop B { get { return shell.Backdrop; } }

        static int RunBackgrounds(LibraryStore store, string mode)
        {
            int lines;
            Check("size: 1080p of three on this kind of screen", ClipService.PickSize("#EXT-X-STREAM-INF:RESOLUTION=1280x720\nb\n#EXT-X-STREAM-INF:RESOLUTION=2592x1080\na\n#EXT-X-STREAM-INF:RESOLUTION=3840x2160\nc\n", 1080, out lines) == "a" && lines == 1080);
            Check("size: 720p of three", ClipService.PickSize("#EXTM3U\n#EXT-X-STREAM-INF:RESOLUTION=1920x1080\na\n#EXT-X-STREAM-INF:RESOLUTION=1280x720,X=1\nb\n#EXT-X-STREAM-INF:RESOLUTION=640x360\nc\n", 720, out lines) == "b");
            Check("size: smallest when all are large", ClipService.PickSize("#EXT-X-STREAM-INF:RESOLUTION=3840x2160\r\na\r\n#EXT-X-STREAM-INF:RESOLUTION=1920x1080\r\nb\r\n", 720, out lines) == "b");
            List<KeyValuePair<string, double>> p = ClipService.Pieces("#EXTM3U\n" + string.Concat(Enumerable.Range(0, 50).Select(i => "#EXTINF:2.000,\np" + i + ".m4s\n")));
            List<KeyValuePair<string, double>> part = ClipService.Window(p, 0.3);
            Check("part: 24 s from 30 percent", p.Count == 50 && part.Count == 12 && part[0].Key == "p15.m4s");
            Check("part: stays clear of the end", ClipService.Window(p, 0.95).Last().Key != "p49.m4s");
            int from, count;
            ClipService.Lively(new List<double> { 9, 1, 9, 9, 9, 9, 9, 1 }, Enumerable.Repeat(2.0, 8).ToList(), out from, out count);
            Check("part: skips black pieces", from == 2 && count == 5);
            Settings fresh = new Settings();
            Check("a new user gets MP4 video and no blur", !fresh.LivingPictures && fresh.Blur == 0 && fresh.Motion && fresh.OnlineArt);
            Settings old = Json.New().Deserialize<Settings>("{\"Motion\":true}");
            Game kept = Json.New().Deserialize<Game>("{\"Id\":\"x\",\"Title\":\"X\"}");
            Check("old files load with safe values", !old.LivingPictures && !kept.ClipOff && kept.ClipPart == 0 && kept.CustomClip == null);
            LibraryStore m = new LibraryStore();
            m.Games.Add(new Game { Id = "x", Title = "X", ClipOff = true, ClipPart = 3, CustomClip = "c" });
            ScanResult scan = new ScanResult();
            scan.Games.Add(new Game { Id = "x", Title = "X" });
            m.Merge(scan);
            Check("a scan keeps the choice", m.Games[0].ClipOff && m.Games[0].ClipPart == 3 && m.Games[0].CustomClip == "c");

            if (mode == "background-faults" && Directory.Exists(Paths.Clips)) Directory.Delete(Paths.Clips, true); // it tests the first download, in its own copy of the data
            store.Load();
            store.Settings.Motion = store.Settings.OnlineArt = true;
            store.Settings.LivingPictures = false; // more about those in TestLiving.cs
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                List<Game> games = shell.VisibleGames().Where(g => !g.IsApp && (g.SteamId ?? g.StoreId) != null).OrderBy(g => g.SteamId == null).ToList();
                if (games.Count < 2) { Check("needs two games with a Steam page", false); shell.Close(); return; }
                Ui.After(1500, () => { if (mode == "background-rules") Rules(games); else if (mode == "background-faults") Faults(games); else if (mode == "background-loop") Loop(games[0], games[1]); else Videos(games, 0); });
            };
            app.Run(shell);
            Check("closing frees the video", B.ClipReleased);
            return Finish();
        }

        static void WaitFor(Func<bool> done, double seconds, Action<bool> then)
        {
            if (done() || seconds <= 0) { then(done()); return; }
            Ui.After(100, () => WaitFor(done, seconds - 0.1, then));
        }

        /// <summary>Processor use of this program over four seconds, in percent of one core.</summary>
        static void Cpu(string what, Action then)
        {
            Process me = Process.GetCurrentProcess();
            TimeSpan before = me.TotalProcessorTime;
            Stopwatch w = Stopwatch.StartNew();
            Ui.After(4000, () =>
            {
                me.Refresh();
                report.AppendLine("cpu   " + what + ": " + ((me.TotalProcessorTime - before).TotalMilliseconds / w.ElapsedMilliseconds * 100).ToString("0") + "% of one core");
                then();
            });
        }

        static void Videos(List<Game> games, int n)
        {
            if (n == games.Count) { shell.Close(); return; }
            Game g = games[n];
            Reveal(g);
            Stopwatch w = Stopwatch.StartNew();
            double zoom = 0, first = -1;
            System.Windows.Threading.DispatcherTimer began = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(10) };
            began.Tick += delegate { if (!B.ClipOn) return; first = w.Elapsed.TotalSeconds; began.Stop(); };
            began.Start();
            Ui.After(200, () => zoom = B.Zoom);
            Ui.After(600, () => Shot("bg" + n + "-picture"));
            Ui.After(700, () =>
            {
                Check(g.Title + ": picture moves, " + zoom.ToString("0.0000") + " to " + B.Zoom.ToString("0.0000"), B.Zoom > zoom && zoom >= 1.05);
            });
            WaitFor(() => B.ClipVisible, 30, ok =>
            {
                began.Stop();
                Check(g.Title + ": no video before settling, begun after " + first.ToString("0.00") + " s", first < 0 || first > 0.75);
                Check(g.Title + ": video shows after " + w.Elapsed.TotalSeconds.ToString("0.0") + " s, " + B.ClipSize, ok);
                if (!ok) { shell.Close(); return; }
                Clip c = ClipService.Local(g);
                report.AppendLine("      " + Path.GetFileName(c.File) + ", " + new FileInfo(c.File).Length / 1024 + " KB");
                Ui.After(2500, () =>
                {
                    double at = B.ClipPosition;
                    Shot("bg" + n + "-video");
                    Check(g.Title + ": starts at zero and plays, at " + at.ToString("0.0") + " s", at > 1.5 && at < 6);
                    if (n > 0) { Videos(games, n + 1); return; }
                    Cpu("video playing", () => Round(g, c, 1, () =>
                    {
                        Once(g, games[1], again =>
                        {
                            Check("going to another game and back starts it at the beginning, at " + B.ClipPosition.ToString("0.0") + " s", again && B.ClipPosition < 3 && B.Rounds == 0);
                            Ui.After(1500, () =>
                            {
                                Shot("bg0-again");
                                Reveal(games[1]);
                                Check("choosing another game stops it", !B.ClipOn);
                                Ui.After(700, () => { Check("and frees it", B.ClipReleased); shell.Focus((Game)null); Videos(games, 1); }); // looks away first, so the wait starts afresh
                            });
                        });
                    }));
                });
            });
        }

        /// <summary>The file has its name from before 3.9.21, so a new one comes while it plays. It must go round all the same, and leave afterwards.</summary>
        static void Loop(Game g, Game other)
        {
            Reveal(g);
            WaitFor(() => B.ClipVisible, 30, ok =>
            {
                Check("a video starts", ok);
                if (!ok) { shell.Close(); return; }
                string id = Titles.Safe(g.Id) + ".*.mp4";
                Round(g, ClipService.Local(g), 3, () =>
                {
                    int both = Directory.GetFiles(Paths.Clips, id).Length;
                    Reveal(other);
                    Reveal(g);
                    WaitFor(() => B.ClipVisible && B.Rounds == 0, 8, again =>
                    {
                        string[] files = Directory.GetFiles(Paths.Clips, id);
                        Check("the old file was kept while it played, and is gone now: " + both + " files, then " + files.Length, again && files.Length == 1 && ClipService.Local(g).Start >= 0);
                        // One that is shorter than its name says must not stand still at its end.
                        Clip c = ClipService.Local(g);
                        B.StopClip(true);
                        B.PlayClip(new Clip { File = c.File, Seconds = c.Seconds + 5, Start = c.Start }, null);
                        WaitFor(() => B.ClipVisible, 6, shown => WaitFor(() => B.Rounds == 1, c.Seconds + 6, round =>
                        {
                            Check("a video that is shorter than its name says goes round as well", shown && round && B.Seamless == 1);
                            shell.Close();
                        }));
                    });
                });
            });
        }

        /// <summary>Watches the video in every frame while it begins again: it must cover the picture all the time and never stand still.</summary>
        static void Round(Game g, Clip c, int rounds, Action then)
        {
            double least = 1, last = B.ClipPosition, still = 0, longest = 0;
            bool full = false; // it has faded in
            int frames = 0;
            Stopwatch w = Stopwatch.StartNew(), frame = Stopwatch.StartNew();
            EventHandler look = delegate
            {
                double ms = frame.Elapsed.TotalMilliseconds;
                frame.Restart();
                frames++;
                full |= B.ClipCover > 0.999;
                if (full) least = Math.Min(least, B.ClipCover);
                still = Math.Abs(B.ClipPosition - last) < 0.0005 ? still + ms : 0;
                last = B.ClipPosition;
                longest = Math.Max(longest, still);
            };
            System.Windows.Media.CompositionTarget.Rendering += look;
            double one = 0;
            WaitFor(() => { if (one == 0 && B.Rounds > 0) one = w.Elapsed.TotalSeconds; return B.Rounds >= rounds; }, rounds * c.Seconds + 6, round =>
            {
                double all = w.Elapsed.TotalSeconds;
                Check("it begins again by itself, " + B.Rounds + " times, smoothly " + B.Seamless + " times, after " + one.ToString("0.0") + " s" + (rounds > 1 ? " and " + (all - one).ToString("0.0") + " s more" : "") + ", the part has " + c.Seconds.ToString("0.0"), round && B.Seamless == rounds);
                Ui.After(300, () => Shot("bg0-turning"));
                Ui.After(2500, () =>
                {
                    System.Windows.Media.CompositionTarget.Rendering -= look;
                    Check("without a gap: at least " + (least * 100).ToString("0") + "% covered in " + frames + " frames, never still for more than " + longest.ToString("0") + " ms, now at " + B.ClipPosition.ToString("0.0") + " s", full && least > 0.98 && longest < 260 && B.ClipVisible && B.ClipPosition < 4);
                    then();
                });
            });
        }

        /// <summary>It goes on after another page, and begins afresh after another game.</summary>
        static void Once(Game g, Game other, Action<bool> then)
        {
            shell.WindowState = WindowState.Minimized;
            shell.WindowState = WindowState.Normal;
            WaitFor(() => B.ClipVisible, 6, back =>
            {
                Check("it comes back after minimising", back && shell.Focused == g);
                Reveal(other);
                Reveal(g);
                WaitFor(() => B.ClipVisible && B.Rounds == 0, 6, then);
            });
        }
        static void Faults(List<Game> games)
        {
            // Only the launcher's own downloads may ever be deleted.
            string outside = Path.Combine(dir, "outside.mp4"), bad = Path.Combine(dir, "bad.mp4");
            File.WriteAllText(outside, "x");
            File.WriteAllText(bad, "not a video");
            new ClipService().Broken(new Game { Id = "x", Title = "X" }, outside);
            Check("a file outside data\\clips is never deleted", File.Exists(outside));

            Directory.CreateDirectory(Paths.Clips);
            string old = Path.Combine(Paths.Clips, "old.tmp"), fresh = Path.Combine(Paths.Clips, "fresh.tmp");
            File.WriteAllText(old, "x");
            File.WriteAllText(fresh, "x");
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-2));

            // The first piece ends while the user is away, so the next is skipped; the others end after they are back.
            Game g = games[0], other = games[1];
            Check("nothing is cached at the start", ClipService.Local(g) == null && ClipService.Local(other) == null);
            Stopwatch held = null;
            ClipService.BeforePiece = i => { if (held == null) held = Stopwatch.StartNew(); System.Threading.Thread.Sleep(i == 0 ? 2000 : 7000); };
            Reveal(g);
            WaitFor(() => held != null && held.ElapsedMilliseconds > 1200, 20, started =>
            {
                Check("a slow download is under way", started);
                shell.Go("Hub");
                shell.Go("Games");
                Reveal(g);
                WaitFor(() => held.ElapsedMilliseconds > 2500, 5, x =>
                {
                    ClipService.BeforePiece = null;
                    WaitFor(() => B.ClipVisible, 20, ok =>
                    {
                        Check("leaving and returning during a download: the video still arrives", ok);
                        WaitFor(() => File.Exists(old) == false, ok ? 1 : 0, gone => Check("old leftovers are removed, a download in progress is not", gone && File.Exists(fresh)));
                        shell.SetClip(other, bad, 0, false);
                        Reveal(other);
                        Ui.After(4000, () =>
                        {
                            Check("a bad file of the user's: picture stays, file stays", !B.ClipOn && File.Exists(bad) && B.PictureVisible);
                            shell.SetClip(other, null, 0, false);
                            WaitFor(() => B.ClipVisible, 15, mine => { Check("then Automatic: the trailer arrives", mine); shell.Close(); });
                        });
                    });
                });
            });
        }

        static void Rules(List<Game> games)
        {
            Game g = games[0];
            Reveal(g);
            WaitFor(() => B.ClipVisible, 30, ok =>
            {
                Check("a video starts", ok);
                B.PauseClip(true);
                double at = B.ClipPosition;
                Ui.After(800, () =>
                {
                    Check("pausing holds it", Math.Abs(B.ClipPosition - at) < 0.2);
                    B.PauseClip(false);
                    shell.ClipMenu(g);
                    Ui.After(500, () =>
                    {
                        Shot("bg-menu");
                        shell.Send(Nav.Back);
                        OwnFile(g);
                    });
                });
            });
        }

        static void OwnFile(Game g)
        {
            string own = Path.Combine(dir, "own video.mp4"), bad = Path.Combine(dir, "bad.mp4");
            File.Copy(ClipService.Local(g).File, own, true);
            File.WriteAllText(bad, "not a video");
            shell.SetClip(g, own, 0, false);
            WaitFor(() => B.ClipVisible, 8, ok =>
            {
                Check("the user's own video plays", ok);
                shell.SetClip(g, bad, 0, false);
                Ui.After(3500, () =>
                {
                    Check("a damaged video leaves the picture, and the file alone", !B.ClipOn && B.PictureVisible && File.Exists(bad));
                    shell.SetClip(g, null, 0, true);
                    Ui.After(2500, () => { Check("picture only", !B.ClipOn && B.PictureVisible); Offline(g); });
                });
            });
        }

        static void Offline(Game g)
        {
            IWebProxy real = WebRequest.DefaultWebProxy;
            WebRequest.DefaultWebProxy = new WebProxy("http://127.0.0.1:9");
            shell.SetClip(g, null, 1, false);
            Ui.After(6000, () =>
            {
                Check("offline: the picture stays", !B.ClipOn && B.PictureVisible && ClipService.Local(g) == null);
                WebRequest.DefaultWebProxy = real;
                shell.Settings.OnlineArt = false;
                shell.RestartClip();
                Ui.After(5000, () =>
                {
                    Check("Download artwork off: nothing is fetched", !B.ClipOn && ClipService.Local(g) == null);
                    shell.Settings.OnlineArt = true;
                    shell.SetClip(g, null, 0, false);
                    WaitFor(() => B.ClipVisible, 25, ok => { Check("automatic again", ok); Minimise(g); });
                });
            });
        }

        static void Minimise(Game g)
        {
            shell.WindowState = WindowState.Minimized;
            Ui.After(600, () =>
            {
                Check("minimising frees it", !B.ClipOn && B.ClipReleased);
                shell.WindowState = WindowState.Normal;
                WaitFor(() => B.ClipVisible, 8, ok =>
                {
                    Check("restoring brings it back", ok);
                    shell.Settings.LivingPictures = true;
                    shell.ApplyPictures();
                    shell.RestartClip();
                    Ui.After(4500, () =>
                    {
                        Check("changed to 3D picture: it moves, no video", !B.ClipOn && B.Alive);
                        Cpu("3D picture", () =>
                        {
                            shell.Settings.LivingPictures = false;
                            shell.Settings.Motion = false;
                            shell.ApplyTheme();
                            shell.RestartClip();
                            Ui.After(2500, () =>
                            {
                                Check("Moving background off: no video, no zoom", !B.ClipOn && B.Zoom == 1);
                                Cpu("motion off", () => { shell.Settings.Motion = true; shell.ApplyTheme(); Program1(g); });
                            });
                        });
                    });
                });
            });
        }

        static void Program1(Game g)
        {
            shell.Go("Hub");
            shell.OpenSettings();
            shell.Send(Nav.Down);
            shell.Send(Nav.Down);
            Ui.After(700, () =>
            {
                Shot("bg-settings");
                shell.Go("Games");
                Reveal(g);
                string exe = Path.Combine(dir, "dummy.exe");
                WaitFor(() => B.ClipVisible, 8, ok =>
                {
                    Check("back home it plays", ok);
                    if (!File.Exists(exe)) { report.AppendLine("note  no dummy.exe: starting a program was not checked"); shell.Close(); return; }
                    shell.Launch(new Game { Id = "dummy", Title = "Dummy", Launch = "exe", Platform = "PC", Source = Scanner.Manual, Target = exe, InstallDir = dir, Installed = true });
                    Ui.After(800, () =>
                    {
                        Check("starting a program frees it", shell.Sessions.Current != null && !B.ClipOn && B.ClipReleased);
                        shell.RestartClip();
                        Ui.After(2500, () => { Check("and it stays off while that runs", shell.Sessions.Current != null && !B.ClipOn); shell.Close(); });
                    });
                });
            });
        }
    }
}
