using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--launch songs-Classic" (or another theme, "-Arabic"): every theme has a song of its own. Nothing of it is heard before the intro; it goes on through every
    /// page, blends into another theme's, and never gets silent on the way. The speakers get silence.
    /// </summary>
    static partial class SelfTest
    {
        static readonly List<double> airTenths = new List<double>();
        static double airSum;
        static int airCount;

        static int RunSongs(LibraryStore store, string launch)
        {
            store.Load();
            Settings o = store.Settings;
            o.Theme = launch.Split('-')[1].Replace('_', ' ');
            o.Language = launch.EndsWith("Arabic") ? "Arabic" : "English";
            o.SetUp = true;
            o.OnlineArt = o.OnlineMusic = o.GameMusic = false;
            o.Upscaler = "Off";
            o.MenuMusic = null;
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            Shell.TestVolumes = true;
            o.MusicVolume = 5;
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { Ui.After(2600, () => { Check("nothing of the menu music before the intro: " + shell.Audio.ListPeak.ToString("0.0000"), shell.Audio.ListPeak == 0 && shell.Audio.Starter); shell.Send(Nav.Accept); shell.Audio.SetVolumes(5, 5, 0); Ui.After(3500, SongSteps); }); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void Listen(short[] b)
        {
            lock (airTenths)
                for (int i = 0; i + 1 < b.Length; i += 2)
                {
                    airSum += (double)b[i] * b[i] + (double)b[i + 1] * b[i + 1];
                    if (++airCount < 13230) continue;
                    airTenths.Add(10 * Math.Log10(airSum / airCount / 2 / 32768 / 32768 + 1e-12));
                    airSum = 0;
                    airCount = 0;
                }
        }

        static readonly string[] themeSongs = { "Classic", "Home Screen", "Shizuka Night", "Lantern Road", "Horizon", "First Light", "Sky", "Above the Clouds", "Tiles", "Glass Window", "Still water", "Silver Wave" };
        static string SongOf(string look) { return themeSongs[Array.IndexOf(themeSongs, look) + 1]; }

        static void SongSteps()
        {
            AudioEngine a = shell.Audio;
            ThemeSongs r = a.List;
            Check("the songs are on", r != null && r.Now != null);
            if (r == null) { shell.Close(); return; }
            string look = shell.Settings.Theme, first = SongOf(look), other = Theme.Looks[(Array.IndexOf(Theme.Looks, look) + 1) % Theme.Looks.Length];
            Check("this theme's own song, from its beginning: " + r.Now + " at " + r.At.ToString("0") + " s", r.Now == first && r.At < 12 && a.PlayingFile == null && a.Heard > 0.24);
            double at = 0;
            a.Ear = Listen;
            List<object> s = new List<object>();
            Action<int, Action> then = (wait, act) => { s.Add(wait); s.Add(act); };
            foreach (string page in new[] { "Hub", "Library", "Store", "Search", "Apps" }) { string p = page; then(500, () => shell.Go(p)); }
            then(700, () => { Check("the same song on every page", r.Now == first && !r.Blending); shell.Go("Games"); });
            then(500, () => { at = r.At; shell.OpenSettings(); });
            then(1500, () => { shell.Send(Nav.Back); if (shell.Front is SettingsScreen) shell.Send(Nav.Back); });
            then(1500, () => { Check("in the settings and after them it simply goes on", !(shell.Front is SettingsScreen) && r.Now == first && !r.Blending && r.At > at + 2); shell.Settings.Theme = other; shell.ApplyTheme(); });
            then(1500, () => Check("another theme: it blends", r.Blending));
            then(3000, () => { Check(other + " has its own: " + r.Now, r.Now == SongOf(other) && !r.Blending); foreach (string l in Theme.Looks) { shell.Settings.Theme = l; shell.ApplyTheme(); } shell.Settings.Theme = look; shell.ApplyTheme(); });
            then(4500, () =>
            {
                Check("through all of them in a hurry and back: " + r.Now, r.Now == first && !r.Blending);
                a.Ear = null;
                double[] t;
                lock (airTenths) t = airTenths.ToArray();
                double usual = t.OrderBy(x => x).ElementAt(t.Length / 2);
                Check("never silent: usually " + usual.ToString("0.0") + " dB, at its quietest " + t.Min().ToString("0.0") + ", at its loudest " + t.Max().ToString("0.0"), t.Min() > usual - 14 && t.Max() < usual + 9);
                a.SetQuiet(true);
            });
            then(1500, () => at = r.At);
            then(1500, () => { Check("while a game runs it rests", r.At == at && a.Heard < 0.001); a.SetQuiet(false); });
            then(1500, () => { Check("and goes on after a moment", r.Now == first && r.At > at && a.Heard > 0.24); shell.Close(); });
            InTurn(0, s.ToArray());
        }
    }
}