using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--launch idle-Tiles" (or another theme): what the processor does while nobody touches anything, on the games page and with one moving thing
    /// after another turned off. About 45 seconds. Run it alone: other programs that work make the numbers higher.
    /// </summary>
    static partial class SelfTest
    {
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();

        static readonly bool Looking = Environment.GetEnvironmentVariable("GPORT_LOOK") != null; // also say what the window's thread does

        static int RunIdle(LibraryStore store, string launch)
        {
            Program.Quicker();
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            Settings s = store.Settings;
            s.Theme = launch.Split('-')[1].Replace('_', ' ');
            s.Fullscreen = false;
            s.Motion = true;
            s.OnlineArt = s.OnlineMusic = false;
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            uint ui = GetCurrentThreadId();
            shell.Loaded += delegate
            {
                List<Action<Action>> j = new List<Action<Action>>();
                j.Add(Do1(() => { }, 2500));
                j.Add(Do1(() => shell.Send(Nav.Accept), 2500));
                j.Add(Do1(() => { shell.Go("Games"); Reveal(PlayGames()[0]); }, 9000)); // its video and its song have begun, and G-Port has tidied up
                if (launch.EndsWith("-open"))
                {
                    // Opening games fast: what holds the window up?
                    int k = 0;
                    j.Add(next =>
                    {
                        string doing = null;
                        System.Threading.Thread window = System.Threading.Thread.CurrentThread;
                        System.Threading.Tasks.Task.Run(() => doing = Doing(window));
                        Pace("opening games fast", 60, 170, () => { if (shell.Front is GameScreen) shell.Send(Nav.Back); else if (k++ % 2 == 0) shell.Send(Nav.Accept); else { shell.Send(Nav.Back); shell.Go("Games"); Reveal(PlayGames()[k / 2 % PlayGames().Count]); } }, () => { report.AppendLine("        " + doing); next(); });
                    });
                    One(j, 0);
                    return;
                }
                if (launch.EndsWith("-parts"))

                {
                    // One layer after another is hidden: what does it cost to draw it?
                    foreach (string page in new[] { "Games", "Library" })
                    {
                        string p = page;
                        j.Add(Do1(() => shell.Go(p), 5000));
                        j.Add(next => Rest(p + ", all", ui, next));
                        System.Windows.Controls.Panel root = (System.Windows.Controls.Panel)System.Windows.Media.VisualTreeHelper.GetParent(shell.Backdrop);
                        List<UIElement> layers = root.Children.Cast<UIElement>().Where(x => x != shell.Backdrop).Concat(shell.Backdrop.Children.Cast<UIElement>()).ToList();
                        foreach (UIElement x in layers)
                        {
                            UIElement e = x;
                            Visibility was = Visibility.Visible;
                            string name = (System.Windows.Media.VisualTreeHelper.GetParent(e) == shell.Backdrop ? "background " : "window ") + ((System.Windows.Controls.Panel)System.Windows.Media.VisualTreeHelper.GetParent(e)).Children.IndexOf(e) + " " + e.GetType().Name;
                            j.Add(next => { was = e.Visibility; if (was != Visibility.Visible || e.Opacity < 0.01) { next(); return; } e.Visibility = Visibility.Hidden; Ui.After(700, () => Rest(p + ", without " + name, ui, () => { e.Visibility = was; next(); })); });
                        }
                    }
                    One(j, 0);
                    return;
                }
                j.Add(next => Rest("resting", ui, next));
                // A game without a trailer: up to 4.0.1 G-Port asked for its video again and again, for as long as the user stayed there.
                Game bare = PlayGames()[1];
                j.Add(Do1(() =>
                {
                    s.OnlineArt = true;
                    ClipService clips = (ClipService)typeof(Shell).GetField("clips", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(shell);
                    foreach (string f in System.IO.Directory.Exists(Paths.Clips) ? System.IO.Directory.GetFiles(Paths.Clips, Titles.Safe(bare.Id) + ".*") : new string[0]) System.IO.File.Delete(f);
                    ((HashSet<string>)typeof(ClipService).GetField("none", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(clips)).Add(bare.Id + "|" + bare.ClipPart);
                    Reveal(bare);
                }, 5000));
                j.Add(next => Rest("a game without a video", ui, next));
                j.Add(Do1(() => { Check("a game without a video lets the window rest: " + windowUsed.ToString("0") + "%", windowUsed < 25); s.OnlineArt = false; Reveal(PlayGames()[0]); }, 4000));
                j.Add(Do1(() => { s.GameMusic = false; shell.RestartMusic(); }, 1500));

                j.Add(next => Rest("without the song", ui, next));
                j.Add(Do1(() => { s.LivingPictures = !s.LivingPictures; shell.ApplyPictures(); shell.RestartClip(); }, 6000));
                j.Add(next => Rest(s.LivingPictures ? "3D picture" : "video", ui, next));
                j.Add(Do1(() => { s.Motion = false; shell.ApplyTheme(); shell.RestartClip(); }, 3000));
                j.Add(next => Rest("nothing moves", ui, next));
                j.Add(Do1(() => { s.Motion = true; shell.ApplyTheme(); shell.RestartClip(); shell.Go("Library"); }, 3000));
                j.Add(next => Rest("library", ui, next));
                j.Add(Do1(() => { shell.Go("Games"); shell.WindowState = WindowState.Minimized; }, 3000));
                j.Add(next => Rest("minimized", ui, next));
                One(j, 0);
            };
            app.Run(shell);
            return Finish();
        }

        static Dictionary<int, double> Threads()
        {
            Dictionary<int, double> d = new Dictionary<int, double>();
            using (Process me = Process.GetCurrentProcess()) foreach (ProcessThread t in me.Threads) try { d[t.Id] = t.TotalProcessorTime.TotalMilliseconds; } catch (Exception) { } // it ended meanwhile
            return d;
        }

        static double windowUsed; // by the window's thread, the last time

        /// <summary>What the window's thread is doing, looked at 250 times: the places it was found at most.</summary>
        static string Doing(System.Threading.Thread ui)
        {
            Dictionary<string, int> found = new Dictionary<string, int>();
            for (int i = 0; i < 250; i++)
            {
                System.Threading.Thread.Sleep(29);
                StackTrace t = null;
#pragma warning disable 618
                ui.Suspend();
                try { t = new StackTrace(ui, false); } catch (Exception) { } finally { ui.Resume(); }
#pragma warning restore 618
                if (t == null || t.GetFrames() == null) continue;
                List<string> names = t.GetFrames().Select(f => f.GetMethod()).Where(x => x != null && x.DeclaringType != null).Select(x => x.DeclaringType.Name + "." + x.Name).ToList();
                foreach (string n in names.Distinct()) { int c; found.TryGetValue(n, out c); found[n] = c + 1; }
            }
            return string.Join("\r\n        ", found.OrderByDescending(x => x.Value).Where(x => x.Value > 3).Take(70).Select(x => x.Value + " " + x.Key));
        }

        static void Rest(string what, uint ui, Action then)
        {
            Dictionary<int, double> before = Threads();
            Stopwatch w = Stopwatch.StartNew();
            string doing = null;
            System.Threading.Thread window = System.Threading.Thread.CurrentThread;
            if (Looking) System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(500); doing = Doing(window); });
            Ui.After(4000, () =>
            {
                double ms = w.Elapsed.TotalMilliseconds;
                Dictionary<int, double> now = Threads();
                List<KeyValuePair<int, double>> used = now.Select(t => { double b; before.TryGetValue(t.Key, out b); return new KeyValuePair<int, double>(t.Key, (t.Value - b) / ms * 100); }).OrderByDescending(t => t.Value).ToList();
                windowUsed = used.Where(t => t.Key == ui).Sum(t => t.Value);
                report.AppendLine("idle  " + what + ": " + used.Sum(t => t.Value).ToString("0") + "% of one core, video " + shell.Backdrop.ClipVisible + ", threads " + string.Join(" ", used.Where(t => t.Value >= 1).Take(9).Select(t => (t.Key == ui ? "window " : "") + t.Value.ToString("0"))));
                if (doing != null) report.AppendLine("        " + doing);
                then();
            });
        }
    }
}
