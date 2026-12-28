using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--selftest folder --launch loop": plays tracks (muted) past their end and checks that they start again.</summary>
    static partial class SelfTest
    {
        static int RunLoop(LibraryStore store)
        {
            store.Load();
            store.Settings.GameMusicVolume = 10;
            MusicService.TrailerPieces = 5; // short, so the end comes soon
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { Width = 1280, Height = 720, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                List<Game> all = shell.VisibleGames().Where(g => !g.IsApp && !string.IsNullOrEmpty(g.Music)).ToList();
                List<Game> some = all.Where(g => g.Music.StartsWith("hls:")).Take(2).Concat(all.Where(g => g.Music.StartsWith("http")).Take(1)).ToList();
                Check("there are tracks to try", some.Count > 0);
                Ui.After(1500, () => Again(some, 0));
            };
            app.Run(shell);
            return Finish();
        }

        static void Again(List<Game> games, int n)
        {
            if (n >= games.Count) { shell.Close(); return; }
            Game g = games[n];
            shell.Focus(g);
            AudioEngine a = shell.Audio;
            double far = 0;
            bool back = false;
            WaitFor(() =>
            {
                double at = a.PlayingSeconds;
                if (!back && far > 5 && at < far - 4) back = true;
                if (!back) far = Math.Max(far, at);
                return back && at > 1.5 && at < far - 2 && a.PlayingGain > 0.2;
            }, 42, ok =>
            {
                Check(g.Title + " [" + g.Music.Split(':')[0] + "]: starts again after " + far.ToString("0.0") + " s (now at " + a.PlayingSeconds.ToString("0.0") + ", gain " + a.PlayingGain.ToString("0.00") + ")", ok);
                Again(games, n + 1);
            });
        }
    }
}