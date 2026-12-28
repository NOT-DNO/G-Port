using System;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--selftest folder --launch starter": the welcome screen and the first setup, filmed, with the theme Midnight. "starterworlds" and
    /// "starterorbit" the same with those themes, "starterarabic" in Arabic.</summary>
    static partial class SelfTest
    {
        static int RunStarter(LibraryStore store, string launch)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.LivingPictures = true;
            store.Settings.SetUp = false;
            store.Settings.Theme = launch == "startertiles" ? "Tiles" : launch == "startersky" ? "Sky" : "Midnight";
            store.Settings.Language = launch == "starterarabic" ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { shell.StartOver(); int n = 0; foreach (int ms in new[] { 450, 900, 1300, 1700, 2200 }) Ui.After(ms, () => Screen("k-in-" + ++n)); Ui.After(4300, Starting); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        /// <summary>"--launch waves-on", "waves-off", "waves-setup": does the welcome screen move, with Moving background on, off, and when the setup program opened it.</summary>
        static int RunWaves(LibraryStore store, string launch)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.SetUp = true; store.Settings.Theme = "Classic"; store.Settings.Color = "Gold"; store.Settings.Language = "English"; store.Settings.LivingPictures = false;
            store.Settings.Motion = launch != "waves-off";
            if (launch == "waves-setup") Program.SilkFrom = System.Diagnostics.Stopwatch.GetTimestamp() - 20 * System.Diagnostics.Stopwatch.Frequency;
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate
            {
                InTurn(0,
                    4500, (Action)(() => { Check("the welcome screen", shell.Front is Welcome && shell.Sky.Showing == -1 && Satin.Works); Screen("w-1"); }),
                    1000, (Action)(() => Screen("w-2")),
                    2000, (Action)(() => { Screen("w-3"); int one = Moved("w-1", "w-2"), three = Moved("w-1", "w-3"); Check("the waves move: " + one + " in 1000 dots after a second, " + three + " after three", one > 20 && three > 40); shell.Send(Nav.Accept); }),
                    1500, (Action)(() => { Check("Moving background is as it was", shell.Settings.Motion == (launch != "waves-off") && shell.Front == shell.Home && shell.Sky.Showing == -2); Screen("w-4-home"); shell.Close(); }));
            };
            app.Run(shell);
            return Finish();
        }

        /// <summary>How many dots of 1000 in the lower half are not the same in both pictures.</summary>
        static int Moved(string one, string two)
        {
            using (System.Drawing.Bitmap a = new System.Drawing.Bitmap(System.IO.Path.Combine(dir, one + ".jpg")), b = new System.Drawing.Bitmap(System.IO.Path.Combine(dir, two + ".jpg")))
            {
                int all = 0, other = 0;
                for (int y = a.Height * 53 / 100; y < a.Height * 88 / 100; y += 3)
                    for (int x = 0; x < a.Width; x += 3) { System.Drawing.Color p = a.GetPixel(x, y), q = b.GetPixel(x, y); all++; if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) > 16) other++; }
                return other * 1000 / all;
            }
        }
        /// <summary>"--launch startersound": every sound of the starter, measured, and written as a file to listen to.</summary>
        static int RunStarterSound()
        {
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            foreach (Sfx s in new[] { Sfx.Logo, Sfx.Open, Sfx.Move, Sfx.Select, Sfx.Back, Sfx.Off, Sfx.Page, Sfx.Return, Sfx.Done, Sfx.Launch }) Heard(s.ToString(), Synth.StarterEffect(s), w);
            for (int i = 0; i <= 10; i += 5) Heard("Level " + i, Synth.StarterLevel(i), w);
            w.Restart();
            short[] m = Synth.StarterMusic();
            long took = w.ElapsedMilliseconds;
            Func<short[], double> loud = x => { double sum = 0; foreach (short v in x) sum += (double)v * v; return Math.Sqrt(sum / x.Length); };
            int jump = 0, seam = Math.Max(Math.Abs(m[0] - m[m.Length - 2]), Math.Abs(m[1] - m[m.Length - 1]));
            for (int i = 2; i < m.Length; i++) jump = Math.Max(jump, Math.Abs(m[i] - m[i - 2]));
            Check("music: " + m.Length / 88200 + " s, loudness " + (int)loud(m) + " (theme Midnight " + (int)loud(Synth.Ambient(Theme.All[0])) + "), seam " + seam + ", biggest step " + jump + ", made in " + took + " ms", loud(m) > 1500 && seam <= jump);
            WriteWav(System.IO.Path.Combine(dir, "Music.wav"), m);
            return Finish();
        }

        static void Heard(string name, float[] d, System.Diagnostics.Stopwatch w)
        {
            long took = w.ElapsedMilliseconds;
            float peak = d.Max(x => Math.Abs(x)), jump = 0;
            bool bad = d.Any(x => float.IsNaN(x));
            for (int i = 2; i < d.Length; i++) jump = Math.Max(jump, Math.Abs(d[i] - d[i - 2]));
            float ends = Math.Max(Math.Abs(d[0]), Math.Abs(d[d.Length - 1]));
            // How loud it is in each quarter of a second
            string shape = "";
            for (int at = 0; at < d.Length; at += 22050) { double sum = 0; int n = Math.Min(22050, d.Length - at); for (int i = 0; i < n; i++) sum += d[at + i] * d[at + i]; shape += " " + (int)(Math.Sqrt(sum / n) * 1000); }
            Check(name + ": " + (d.Length / 88200.0).ToString("0.00") + " s, peak " + peak.ToString("0.000") + ", biggest step " + jump.ToString("0.000") + ", by " + took + " ms, loudness" + shape, !bad && peak < 0.45 && ends < 0.004 && jump < peak * 0.5);
            WriteWav(System.IO.Path.Combine(dir, name + ".wav"), d.Select(x => (short)(x * 32767)).ToArray());
        }

        static void Starting()
        {
            Action<int, string> on = (n, name) => { SetupStep s = shell.Front as SetupStep; Check("step " + n + " with its own light", s != null && s.Number == n && shell.Sky.Showing == n && shell.Audio.Starter); Screen(name); };
            Action next = () => { for (int i = 0; i < 8 && !(shell.Front as SetupStep).ButtonsReached; i++) shell.Send(Nav.Down); shell.Send(Nav.Accept); };
            SharpSetup sharp = null;
            System.Collections.Generic.List<int> dots = new System.Collections.Generic.List<int>();
            Check("the silk is behind the welcome screen", shell.Sky.Showing == -1 && Satin.Works);
            Check("with its own sounds and music, ready in time", shell.Audio.Starter && shell.Audio.StarterReady);
            Screen("k-0-welcome");
            shell.Send(Nav.Accept);
            InTurn(0,
                1900, (Action)(() => { on(0, "k-1-sound"); next(); }),
                260, (Action)(() => Screen("k-2-between")),
                1700, (Action)(() => { on(1, "k-3-profile"); shell.SendText("Sam"); shell.Send(Nav.Right); shell.Send(Nav.Right); shell.Send(Nav.Accept); }),
                500, (Action)(() => { Check("and a logo", !string.IsNullOrEmpty(shell.Settings.Avatar)); Screen("k-5-logo"); next(); }),
                1900, (Action)(() => { on(2, "k-6-background"); next(); }),
                9000, (Action)(() => { on(3, "k-6b-sharp"); Check("the upscaler shows what it does", ((SharpSetup)shell.Front).Compared); sharp = (SharpSetup)shell.Front; while (sharp.On > 1) shell.Send(Nav.Up); while (sharp.On < 1) shell.Send(Nav.Down); }),
                1500, (Action)(() => { dots.Add(sharp.Dots); Screen("k-6c-1080"); shell.Send(Nav.Down); }),
                1500, (Action)(() => { dots.Add(sharp.Dots); Screen("k-6c-2k"); shell.Send(Nav.Down); }),
                1500, (Action)(() => { dots.Add(sharp.Dots); Screen("k-6c-4k"); Check("every size has more to see: " + string.Join(", ", dots), dots[0] > 150 && dots[1] > dots[0] * 1.3 && dots[2] > dots[1] * 1.4); next(); }),
                1900, (Action)(() => { on(4, "k-7-extras"); int way = 0; Pace("setup, from step to step", 6, 700, () => shell.Send(way++ % 2 == 0 ? Nav.Back : Nav.Menu), next); }),
                6400, (Action)(() => { on(5, "k-7b-ready"); next(); }),
                1900, (Action)(() => { Check("and the sounds of the theme again", !shell.Audio.Starter); Check("then the games", shell.Front == shell.Home && shell.Sky.Showing == -2 && shell.Backdrop.Visibility == Visibility.Visible); Screen("k-8-home"); Pace("the logo comes in", 1, 3600, () => shell.Push(new Welcome(shell)), () => { Screen("k-9-back"); shell.Close(); }); }));
        }
    }
}