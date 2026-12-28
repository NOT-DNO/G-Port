using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch look-Sky", "look-Horizon", "look-Tiles", and "...-Arabic": the games, a video behind them, a game's page, the settings and the menus, as pictures to look at. No game can start.</summary>
    static partial class SelfTest
    {
        static int RunLook(LibraryStore store, string mode)
        {
            store.Load();
            Settings o = store.Settings;
            o.Theme = mode.Split('-')[1];
            o.Language = mode.EndsWith("Arabic") ? "Arabic" : "English";
            o.Color = mode.Contains("Pink") ? "Pink" : mode.Contains("White") ? "White" : "Gold";
            o.Motion = true;
            o.LivingPictures = false;
            o.OnlineArt = false; // only the videos that are here
            o.Upscaler = "Off";
            o.Blur = 0;
            o.GameMusic = true;
            o.MusicVolume = o.GameMusicVolume = 5;
            o.SetUp = true;
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { shell.Send(Nav.Accept); Ui.After(1500, LookSteps); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static int lookFrames;
        static readonly System.Diagnostics.Stopwatch lookTime = new System.Diagnostics.Stopwatch();
        static double lookWorst;
        static void LookFrame(object o, EventArgs e) { double ms = lookTime.Elapsed.TotalMilliseconds; if (lookFrames > 0) lookWorst = Math.Max(lookWorst, ms); lookTime.Restart(); lookFrames++; }

        static void LookSteps()
        {
            List<Game> films = shell.VisibleGames().Where(g => !g.IsApp && ClipService.Local(g) != null).OrderByDescending(g => g.LastPlayed).ToList();
            Check("games with a video here: " + films.Count, films.Count > 1);
            if (films.Count < 2) { shell.Close(); return; }
            AudioEngine a = shell.Audio;
            string song = null;
            Reveal(films[0]);
            InTurn(0,
                1600, (Action)(() => Screen("k-01-games")),
                7000, (Action)(() =>
                {
                    Check("the video plays: " + films[0].Title + ", cover " + shell.Backdrop.ClipCover.ToString("0.00"), shell.Backdrop.ClipVisible && shell.Backdrop.ClipCover > 0.9);
                    Screen("k-02-video");
                    lookFrames = 0; lookWorst = 0;
                    CompositionTarget.Rendering += LookFrame;
                }),
                3000, (Action)(() =>
                {
                    CompositionTarget.Rendering -= LookFrame;
                    report.AppendLine("note  with the video " + (lookFrames / 3) + " fps, longest " + lookWorst.ToString("0") + " ms");
                    song = a.PlayingFile;
                    report.AppendLine("note  song: " + (song == null ? "none" : Path.GetFileName(song)));
                    shell.Push(new GameScreen(shell, films[0]));
                }),
                120, (Action)(() => Screen("k-03-to-game")),
                1900, (Action)(() => { Screen("k-04-game"); report.AppendLine("note  the video on the game's page: " + shell.Backdrop.ClipVisible); shell.Send(Nav.Back); }),
                1500, (Action)(() => Reveal(films[1])),
                130, (Action)(() => Screen("k-05-changing")),
                400, (Action)(() => { Check("the last video is gone", shell.Backdrop.ClipCover < 0.05); Screen("k-06-changed"); shell.Send(Nav.Options); }),
                900, (Action)(() => { Screen("k-07-options"); shell.Send(Nav.Back); shell.Send(Nav.Menu); }),
                900, (Action)(() => { Screen("k-08-menu"); shell.Send(Nav.Down); shell.Send(Nav.Down); }),
                400, (Action)(() => { Screen("k-09-menu-third"); shell.Send(Nav.Back); }),
                3500, (Action)(() => { song = a.PlayingFile; report.AppendLine("note  before the settings plays: " + (song == null ? "menu music" : Path.GetFileName(song))); shell.OpenSettings(); }),
                2600, (Action)(() => { Check("no game's song in the settings", a.PlayingFile == null && !a.Singing && !a.Silent); Check("no video in the settings", !shell.Backdrop.ClipOn); shell.Send(Nav.NextTab); }),
                900, (Action)(() => { Screen("k-10-look"); shell.Send(Nav.NextTab); }),
                900, (Action)(() => { Screen("k-11-background"); shell.Send(Nav.Down); }),
                60, (Action)(() => Screen("k-12-row-on-its-way")),
                500, (Action)(() => { Screen("k-13-row"); shell.Send(Nav.NextTab); }),
                900, (Action)(() => { Screen("k-14-sound"); for (int i = 0; i < 5 && shell.Front != shell.Home; i++) shell.Send(Nav.Back); Check("home again", shell.Front == shell.Home); }),
                5000, (Action)(() => { Check("the song is back with the game", song == null || a.PlayingFile == song); Screen("k-15-back"); shell.Close(); }));
        }
    }
}