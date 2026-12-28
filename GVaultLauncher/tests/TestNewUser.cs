using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch newuser", on a folder without data: the first time ever. How long until the first game has its
    /// music and its video, whether they begin together, and how long until all games have music. Nothing can be heard.
    /// </summary>
    static partial class SelfTest
    {
        static int RunNewUser(LibraryStore store)
        {
            Check("it is a new user", !File.Exists(Paths.Library) && AudioEngine.NoSound);
            store.Load();
            store.Settings.Fullscreen = false;
            store.Settings.SetUp = true;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Stopwatch all = new Stopwatch();
            int found = 0;
            shell.Music.Updated += g => { lock (report) report.AppendLine("note  " + all.Elapsed.TotalSeconds.ToString("0.0") + " s: looked up " + ++found + ", " + g.Title + " = " + (g.MusicName ?? "-") + " [" + (g.Music ?? "-").Split(':')[0] + "]"); };
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                all.Start();
                shell.Scan();
                WaitFor(() => store.Games.Count > 0 && !shell.Scanning, 60, ok =>
                {
                    Check("games were found: " + store.Games.Count, ok);
                    report.AppendLine("note  scan done at " + all.Elapsed.TotalSeconds.ToString("0.0") + " s");
                    all.Restart();
                    List<Game> row = shell.VisibleGames().Where(g => !g.IsApp).OrderByDescending(g => g.LastPlayed).Take(4).ToList();
                    // Then some at the end of the row, whose turn has not come: they must be found at once all the same.
                    List<Game> late = shell.VisibleGames().Where(g => !g.IsApp && !row.Contains(g)).Reverse().Take(3).ToList();
                    Meet(row.Concat(late).ToList(), 0, all, () => WaitFor(() => shell.Music.Ready, 90, done =>
                    {
                        Check("all music found and the home row loaded, " + all.Elapsed.TotalSeconds.ToString("0.0") + " s after the scan", done);
                        shell.Close();
                    }));
                });
            };
            app.Run(shell);
            return Finish();
        }

        /// <summary>Goes to a game and notes when its song and its video begin.</summary>
        static void Meet(List<Game> row, int n, Stopwatch all, Action then)
        {
            if (n >= row.Count) { then(); return; }
            Game g = row[n];
            bool looking = shell.Music.Looking(g);
            Reveal(g);
            Stopwatch w = Stopwatch.StartNew();
            double song = -1, film = -1, off = double.NaN;
            System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(15) };
            t.Tick += delegate
            {
                double at = w.Elapsed.TotalSeconds;
                if (film < 0 && B.ClipVisible) film = at;
                if (song < 0 && shell.Audio.PlayingFile != null && shell.Audio.Singing) song = at;
                if (double.IsNaN(off) && film >= 0 && song >= 0 && at > Math.Max(film, song) + 1 && g.Music != null && g.Music.StartsWith("hls:")) off = shell.Audio.PlayingSeconds - ClipService.Local(g).Start - B.ClipPosition;
                if (!g.IsApp && (film < 0 || song < 0 || at < Math.Max(film, song) + 1.3) && at < 12) return;
                t.Stop();
                lock (report) report.AppendLine("note  " + (all.Elapsed.TotalSeconds - at).ToString("0.0") + " s: went to " + g.Title + (looking ? " (not found yet)" : "") + ": song after " + song.ToString("0.00") + ", video after " + film.ToString("0.00") + (double.IsNaN(off) ? "" : ", trailer sound off its picture by " + off.ToString("0.00")));
                if (song >= 0 && film >= 0) Check(g.Title + ": song and video begin together, " + (song - film).ToString("0.00") + " s apart", Math.Abs(song - film) < 0.25);
                Meet(row, n + 1, all, then);
            };
            t.Start();
        }
    }
}