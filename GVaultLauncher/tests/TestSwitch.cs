using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--launch switch": goes through the themes in the settings, twice. How long each one holds up the picture, and whether the sound goes on without a snap. The speakers get silence.</summary>
    static partial class SelfTest
    {
        static readonly List<short> tape = new List<short>();
        static readonly List<KeyValuePair<int, string>> tapeMarks = new List<KeyValuePair<int, string>>();
        static double switchWorst, lastMark;
        static string marks = "";
        static readonly Stopwatch markTime = Stopwatch.StartNew();
        internal static void Took(string what) { double t = markTime.Elapsed.TotalMilliseconds; if (lastMark > 0 && t - lastMark > 2) marks += what + " " + (t - lastMark).ToString("0") + "  "; lastMark = t; }
        static readonly Stopwatch switchTime = new Stopwatch();
        static void SwitchFrame(object o, EventArgs e) { switchWorst = Math.Max(switchWorst, switchTime.Elapsed.TotalMilliseconds); switchTime.Restart(); }

        static int RunSwitch(LibraryStore store, string launch)
        {
            store.Load();
            Settings o = store.Settings;
            o.Theme = "Classic"; if (launch.StartsWith("lists")) listHalf = launch.Contains("1") ? 1 : launch.Contains("2") ? 2 : 0;
            o.Language = launch.EndsWith("Arabic") ? "Arabic" : "English";
            o.SetUp = true;
            o.OnlineArt = false;
            o.Upscaler = "Off";
            o.MenuMusic = null;
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { shell.Send(Nav.Accept); shell.Audio.SetVolumes(5, 5, 0); Ui.After(5000, launch.StartsWith("lists") ? ListSteps : launch.StartsWith("themes") ? (Action)ThemeSteps : SwitchSteps); };
            app.Run(shell);
            return Finish();
        }

        static void SwitchSteps()
        {
            SettingsScreen s = new SettingsScreen(shell);
            string part = s.Every.First(p => p.Value.Any(x => x.Name == Lang.T("Theme"))).Key;
            int row = s.Every.First(p => p.Key == part).Value.FindIndex(x => x.Name == Lang.T("Theme"));
            shell.Push(new SettingsScreen(shell, part, row));
            report.AppendLine("note  the theme is under " + part + ", row " + (row + 1));
            AudioEngine a = shell.Audio;
            int dry = 0;
            List<object> steps = new List<object> { 2500, (Action)(() => { dry = a.Dry; a.Ear = b => { lock (tape) tape.AddRange(b); }; CompositionTarget.Rendering += SwitchFrame; switchTime.Restart(); }) };
            List<double> held = new List<double>(), frames = new List<double>();
            string[] looks = Theme.Looks;
            for (int i = 0; i < 18; i++)
            {
                int n = i;
                steps.Add(i == 0 ? 400 : i < 12 ? 1500 : 260); // calmly, twice; then in a hurry
                steps.Add((Action)(() =>
                {
                    if (n > 0) frames.Add(switchWorst);
                    lock (tape) tapeMarks.Add(new KeyValuePair<int, string>(tape.Count / 2, shell.Settings.Theme));
                    switchWorst = 0;
                    switchTime.Restart();
                    Stopwatch w = Stopwatch.StartNew();
                    string was = shell.Settings.Theme;
                    marks = "";
                    lastMark = 0;
                    w.Restart();
                    if (Now != null) Now.World.Rows(Now.World.SectionOf("Background"))[0].Change(1); else ((SettingsScreen)shell.Front).Change(1);
                    if (held.Count < 7) report.AppendLine("mark  " + shell.Settings.Theme + ": " + marks);
                    held.Add(w.Elapsed.TotalMilliseconds);
                    Check("theme " + shell.Settings.Theme, (shell.Front is SettingsScreen || Now != null && Now.Place == "Settings") && shell.Settings.Theme != was);
                }));
            }
            steps.Add(2500);
            steps.Add((Action)(() =>
            {
                frames.Add(switchWorst);
                CompositionTarget.Rendering -= SwitchFrame;
                a.Ear = null;
                for (int i = 0; i < held.Count; i++) report.AppendLine("note  to " + looks[(Array.IndexOf(looks, "Classic") + 1 + i) % looks.Length].PadRight(8) + " held " + held[i].ToString("0") + " ms, longest frame " + frames[i].ToString("0") + " ms");
                report.AppendLine("note  garbage collected, whole: " + GC.CollectionCount(2));
                Check("the sound device never ran dry: " + (a.Dry - dry), a.Dry == dry);
                Snaps();
                shell.Close();
            }));
            InTurn(0, steps.ToArray());
        }

        /// <summary>"--launch themes" and "themesArabic": the list of themes, opened and used from the settings of every theme.</summary>
        static void ThemeSteps()
        {
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            string[] looks = Theme.Looks;
            int from = Array.IndexOf(looks, "Classic");
            then(100, () => shell.Push(new SettingsScreen(shell, "Background", 0)));
            for (int i = 0; i < looks.Length; i++)
            {
                string look = looks[(from + i * 3) % looks.Length], next = looks[(from + i * 3 + 3) % looks.Length]; // every theme once, never the one beside it
                int at = Array.IndexOf(looks, look), to = Array.IndexOf(looks, next);
                then(1200, () => { Check(look + ": the settings", shell.Settings.Theme == look && shell.Front is SettingsScreen); shell.Send(Nav.Accept); });
                then(600, () =>
                {
                    Sheet l = shell.Front as Sheet;
                    Check(look + ": Enter opens the list with all " + looks.Length, l != null && l.Items.Select(x => x.Text).SequenceEqual(looks.Select(Lang.T)));
                    Check(look + ": it has the tick and is the chosen row", l != null && l.At == at && l.Items.Select(x => x.Icon == Glyph.Check).SequenceEqual(looks.Select(x => x == look)));
                    Screen("list-" + look);
                    shell.Send(Nav.Back);
                    Check(look + ": Back changes nothing", shell.Front is SettingsScreen && shell.Settings.Theme == look);
                    shell.Send(Nav.Accept);
                    shell.Send(Nav.Accept);
                    Check(look + ": nor does the same one", shell.Front is SettingsScreen && shell.Settings.Theme == look);
                    shell.Send(Nav.Accept);
                    for (int k = 0; k < Math.Abs(to - at); k++) shell.Send(to > at ? Nav.Down : Nav.Up);
                    shell.Send(Nav.Accept);
                    Check(look + " to " + next, shell.Settings.Theme == next && shell.Front is SettingsScreen && File.ReadAllText(Paths.Settings).Contains("\"Theme\":\"" + next + "\""));
                });
            }
            then(1200, () => { Screen("after"); shell.Close(); });
            InTurn(0, steps.ToArray());
        }

        /// <summary>A snap is a step in the wave far beyond what the sound around it does.</summary>
        static void Snaps()
        {
            short[] x;
            lock (tape) x = tape.ToArray();
            short[] bad = (short[])x.Clone(); // the same with a small step in it, every second: is it found?
            int steps = 0;
            for (int i = 44100; i < x.Length / 2 - 44100; i += 44100, steps++) for (int k = i; k < i + 22050; k++) bad[2 * k] = (short)(x[2 * k] + 1500 * (1 - (k - i) / 22050.0));
            int caught = Snaps(bad, false), found = Snaps(x, true);
            Check("no snap in " + (x.Length / 88200) + " s: " + found, found == 0);
            Check("of " + steps + " put in, found " + caught, caught >= steps * 0.8);
            SaveTape(x);
        }

        static int Snaps(short[] x, bool tell)
        {
            int n = x.Length / 2, found = 0;
            double[] d = new double[n];
            for (int i = 2; i < n; i++) d[i] = Math.Abs(x[2 * i] - 2.0 * x[2 * i - 2] + x[2 * i - 4]) + Math.Abs(x[2 * i + 1] - 2.0 * x[2 * i - 1] + x[2 * i - 3]);
            const int block = 441;
            double[] top = new double[n / block];
            for (int b = 0; b < top.Length; b++) for (int i = b * block; i < (b + 1) * block; i++) top[b] = Math.Max(top[b], d[i]);
            for (int b = 0; b < top.Length; b++)
            {
                double around = 12;
                for (int k = Math.Max(0, b - 12); k < Math.Min(top.Length, b + 13); k++) if (Math.Abs(k - b) > 1) around = Math.Max(around, top[k]);
                int wide = 0;
                for (int i = b * block; i < (b + 1) * block; i++) if (d[i] > top[b] / 4) wide++; // a plucked note of a song is spread over many samples, a snap is one step
                if (top[b] > around * 3 && wide <= 3) { found++; if (tell && found < 12) report.AppendLine("note  a snap at " + (b * block / 44100.0).ToString("0.00") + " s, " + (top[b] / around).ToString("0") + " times the sound around it, after " + tapeMarks.Where(m => m.Key <= (b + 1) * block).Select(m => m.Value).LastOrDefault()); }
            }
            return found;
        }

        static void SaveTape(short[] x)
        {
            using (BinaryWriter w = new BinaryWriter(File.Create(Path.Combine(Paths.Data, "switch.wav")))) // to look at
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + x.Length * 2); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(44100); w.Write(176400); w.Write((short)4); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(x.Length * 2);
                byte[] raw = new byte[x.Length * 2];
                System.Buffer.BlockCopy(x, 0, raw, 0, raw.Length);
                w.Write(raw);
            }
        }

        static double Lufs(float[] x)
        {
            Loudness m = new Loudness();
            for (int i = 0; i + 1 < x.Length; i += 2) m.Add(x[i], x[i + 1]);
            return m.Lufs;
        }
        static float[] AsFloat(short[] m) { return m.Select(v => v / 32768f).ToArray(); }

        /// <summary>"--launch levels": how loud everything is that the launcher makes itself.</summary>
        static int RunLevels()
        {
            foreach (Theme t in Theme.All) report.AppendLine("note  music " + t.Name.PadRight(9) + Lufs(AsFloat(Synth.Ambient(t))).ToString("0.0") + " LUFS");
            report.AppendLine("note  music of the starter " + Lufs(AsFloat(Synth.StarterMusic())).ToString("0.0") + " LUFS");
            foreach (Sfx s in Enum.GetValues(typeof(Sfx)))
            {
                foreach (float[] d in new[] { Synth.Effect(s), Synth.StarterEffect(s) })
                    if (d != null) report.AppendLine("note  " + s.ToString().PadRight(7) + (d.Length / 88200.0).ToString("0.00") + " s, peak " + (20 * Math.Log10(d.Max(v => Math.Abs(v)))).ToString("0.0") + " dB, " + Lufs(d).ToString("0.0") + " LUFS");
            }
            // The same song, once mastered loud and once quietly, through the whole engine: at every volume, against what it was before 3.9.26.
            Paths.Data = Environment.GetEnvironmentVariable("GPORT_DATA") ?? Paths.Data;
            string dir = Path.Combine(Paths.Data, "levels");
            Directory.CreateDirectory(dir);
            List<string> files = new List<string>();
            foreach (double loud in new[] { -8.0, -14, -24 })
            {
                short[] m = Synth.Ambient(Theme.All[0]);
                double g = Math.Pow(10, (loud - Lufs(AsFloat(m))) / 20);
                short[] x = m.Take(44100 * 2 * 20).Select(v => (short)Math.Max(-32768, Math.Min(32767, v * g))).ToArray();
                files.Add(Path.Combine(dir, "song" + loud + ".wav"));
                WriteWav(files.Last(), x);
            }
            string more = Environment.GetEnvironmentVariable("GPORT_SONGS");
            if (more != null) files.AddRange(more.Split('|').Where(File.Exists));
            foreach (string f in files)
            {
                double l = Loudness.Of(f), gain = 0;
                Loudness.Song(f, v => { });
                for (int i = 0; i < 100 && gain == 0; i++) { System.Threading.Thread.Sleep(50); float v = Loudness.Song(f, y => { }); if (File.ReadAllText(Path.Combine(Paths.Cache, "loudness.json")).Contains(Path.GetFileName(f).ToLowerInvariant())) gain = v; }
                string line = "";
                bool never = true;
                foreach (int v in new[] { 1, 2, 5, 8, 10 })
                {
                    double now = l + 20 * Math.Log10(AudioEngine.Curve(v) * gain), was = l + 40 * Math.Log10(v / 10.0);
                    never &= now <= was + 0.05;
                    line += "  " + v + ": " + was.ToString("0") + " -> " + now.ToString("0");
                }
                Check(Path.GetFileName(f) + " " + l.ToString("0.0") + " LUFS, never louder than before" + line, never && gain > 0);
            }
            // Does the mixer give out what it should? One loud song, at volume 5.
            AudioEngine e = new AudioEngine();
            List<short> heard = new List<short>();
            e.SetVolumes(0, 5, 0);
            e.PlayFile(files[0], true);
            System.Windows.Threading.DispatcherFrame wait = new System.Windows.Threading.DispatcherFrame();
            Ui.After(4000, () => e.Ear = b => { lock (heard) heard.AddRange(b); });
            Ui.After(10000, () => wait.Continue = false);
            System.Windows.Threading.Dispatcher.PushFrame(wait);
            e.Ear = null;
            double at = e.PlayingSeconds, out5 = Lufs(AsFloat(heard.ToArray())), should = Loudness.Songs + 20 * Math.Log10(AudioEngine.Curve(5));
            Check("a song at volume 5 leaves the mixer at " + out5.ToString("0.0") + " LUFS, wanted " + should.ToString("0.0"), Math.Abs(out5 - should) < 1.5);
            Check("it is where it should be, " + at.ToString("0.0") + " s", at > 8.5 && at < 10.2);
            // Over its end: it begins again by itself, without a snap.
            lock (tape) tape.Clear();
            e.Ear = b => { lock (tape) tape.AddRange(b); };
            wait = new System.Windows.Threading.DispatcherFrame();
            Ui.After(13500, () => wait.Continue = false);
            System.Windows.Threading.Dispatcher.PushFrame(wait);
            Check("after its end it began again, now at " + e.PlayingSeconds.ToString("0.0") + " s", e.PlayingFile != null && e.PlayingSeconds > 1.5 && e.PlayingSeconds < 5);
            e.Ear = null;
            Snaps();
            // A trailer: its sound goes with its picture, and once more when the picture begins again.
            string film = files.FirstOrDefault(f => f.EndsWith(".m4a"));
            if (film != null)
            {
                System.Diagnostics.Stopwatch picture = System.Diagnostics.Stopwatch.StartNew();
                double begins = 20;
                e.PlayFile(film, true, () => begins + picture.Elapsed.TotalSeconds);
                Action<int> pass = ms => { System.Windows.Threading.DispatcherFrame w = new System.Windows.Threading.DispatcherFrame(); Ui.After(ms, () => w.Continue = false); System.Windows.Threading.Dispatcher.PushFrame(w); };
                pass(4000);
                double off = e.PlayingSeconds - begins - picture.Elapsed.TotalSeconds;
                Check("the sound of a trailer is at its picture, off by " + off.ToString("0.000") + " s", e.PlayingFile == film && Math.Abs(off) < 0.06);
                e.Prepare(begins);
                pass(1500);
                picture.Restart();
                e.Turn();
                pass(2000);
                off = e.PlayingSeconds - begins - picture.Elapsed.TotalSeconds;
                Check("and again when it begins anew, off by " + off.ToString("0.000") + " s", Math.Abs(off) < 0.1 && e.PlayingGain > 0.25);
                e.SetQuiet(true);
                pass(2500);
                double there = e.PlayingSeconds;
                pass(600);
                Check("while a game runs it waits", e.PlayingSeconds == there);
                e.SetQuiet(false);
                pass(2500);
                off = e.PlayingSeconds - begins - picture.Elapsed.TotalSeconds;
                Check("and finds its picture again, off by " + off.ToString("0.000") + " s", Math.Abs(off) < 0.1 && e.PlayingGain > 0.25);
            }
            Check("never dry: " + e.Dry, e.Dry == 0);
            e.Dispose();
            return Finish();
        }
    }
}