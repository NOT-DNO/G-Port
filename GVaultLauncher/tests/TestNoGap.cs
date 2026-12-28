using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch nogap-Tiles" (or another theme): the music never stops on the way from page to page. The speakers get silence.
    /// </summary>
    static partial class SelfTest
    {
        static double lowest;
        static string lowestAt, whereNow;

        static int RunNoGap(LibraryStore store, string launch)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Theme = launch.Substring(6).Replace("-Arabic", "").Replace('_', ' ');
            store.Settings.Language = launch.EndsWith("Arabic") ? "Arabic" : "English";
            store.Settings.GameMusic = true;
            store.Settings.MenuMusic = null;
            string song = Path.Combine(Paths.Data, "nogap.wav");
            Tone(song);
            foreach (Game g in store.Games) if (!g.IsApp) g.CustomMusic = song;
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(2600, () => { shell.Send(Nav.Accept); shell.Audio.SetVolumes(5, 5, 0); Ui.After(5000, Walk); }); };
            app.Run(shell);
            return Finish();
        }

        /// <summary>A minute of a quiet note.</summary>
        static void Tone(string file)
        {
            const int rate = 22050, n = rate * 60;
            using (BinaryWriter w = new BinaryWriter(File.Create(file)))
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
                for (int i = 0; i < n; i++) w.Write((short)(3000 * Math.Sin(i * 2 * Math.PI * 220 / rate)));
            }
        }

        static void Walk()
        {
            AudioEngine a = shell.Audio;
            Check("the game's song plays on the games page", a.PlayingFile != null && shell.Focused != null);
            lowest = 9;
            DispatcherTimer ear = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(15) };
            ear.Tick += delegate { double h = a.Heard; if (h < lowest) { lowest = h; lowestAt = whereNow; } };
            List<object> s = new List<object>();
            Action<string, int, Action> go = (name, wait, act) => { s.Add(wait); s.Add((Action)(() => { whereNow = name; act(); })); };
            Action<string> menu = where => Check(where + ": the menu music, loud" + (Now != null ? " (" + Now.Place + ")" : ""), a.PlayingFile == null && a.Heard > 0.24);
            go("settings", 0, () => { ear.Start(); shell.OpenSettings(); });
            go("back from settings", 1500, () => { menu("settings"); shell.Send(Nav.Back); });
            go("apps", 3500, () => { Check("back: the game's song again" + (Now != null ? " (" + Now.Place + ")" : ""), a.PlayingFile != null && a.PlayingGain > 0.24); shell.Go("Apps"); });
            go("apps, right", 1500, () => { menu("apps"); shell.Send(Nav.Right); });
            go("apps, left", 250, () => shell.Send(Nav.Left));
            go("apps, right again", 250, () => shell.Send(Nav.Right));
            string[] pages = { "Store", "Apps", "Hub", "Library", "Store", "Library", "Search", "Hub", "Apps" };
            for (int i = 0; i < pages.Length; i++) { string p = pages[i]; int n = i; go(p, 700, () => { if (n > 0) menu(pages[n - 1]); shell.Go(p); }); }
            go("library, moving", 700, () => { shell.Go("Library"); });
            for (int i = 0; i < 4; i++) go("library, moving", 300, () => shell.Send(Nav.Right));
            go("settings from the library", 500, () => { menu("library, after moving"); shell.OpenSettings(); });
            go("back to the library", 900, () => { menu("settings from the library"); shell.Send(Nav.Back); });
            go("games", 900, () => { menu("library again"); shell.Go("Games"); });
            go("end", 3500, () =>
            {
                Check("games: the song is back", a.PlayingFile != null && a.PlayingGain > 0.24);
                ear.Stop();
                Check("never a gap: at its quietest " + Math.Round(lowest / AudioEngine.Curve(5) * 100) + "% of the volume (" + lowestAt + ")", lowest > AudioEngine.Curve(5) * 0.6);
                shell.Close();
            });
            InTurn(0, s.ToArray());
        }
    }
}