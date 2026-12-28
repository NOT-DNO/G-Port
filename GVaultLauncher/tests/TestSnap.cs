using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace GVault
{
    /// <summary>
    /// "--selftest folder --launch snap": films the screen while a 3D picture comes alive, and measures how fast
    /// it really moves. The speed has to grow and shrink gently. Needs model\depth.onnx beside the exe.
    /// </summary>
    static partial class SelfTest
    {
        class Frame { public double At; public byte[][] Grey; }

        static readonly Rectangle[] Windows4 = { new Rectangle(250, 330, 360, 260), new Rectangle(1310, 330, 360, 260) };

        static int RunSnap(LibraryStore store)
        {
            store.Load();
            store.Settings.LivingPictures = true;
            store.Settings.Motion = true;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = 0, Top = 0, ShowInTaskbar = false, ShowActivated = false, Topmost = true };
            shell.Loaded += delegate
            {
                shell.Send(Nav.Accept);
                List<Game> all = shell.VisibleGames().Where(g => !g.IsApp && g.HeroPath != null).Take(3).ToList();
                // First every map is made, then each picture is filmed as on a normal visit.
                Ui.After(1200, () => Maps(all, 0, () => { shell.Front.Opacity = 0; Film(all, 0); }));
            };
            app.Run(shell);
            return Finish();
        }

        static void Maps(List<Game> games, int n, Action then)
        {
            if (n == games.Count) { then(); return; }
            Reveal(games[n]);
            WaitFor(() => B.Alive, 12, ok => { Check(games[n].Title + ": alive", ok); Maps(games, n + 1, then); });
        }

        static void Film(List<Game> games, int n)
        {
            if (n == games.Count) { Leaving(games); return; }
            Reveal(games[(n + 1) % games.Count]);
            Ui.After(900, () =>
            {
                Reveal(games[n]);
                double alive = -1;
                Stopwatch w = Stopwatch.StartNew();
                WaitFor(() => B.Alive, 5, ok => alive = w.Elapsed.TotalSeconds);
                // The last picture has all but faded out by then.
                Ui.After(520, () => Shoot(6, w, frames => { Judge(games[n].Title + " (alive at " + alive.ToString("0.0") + " s)", frames); Film(games, n + 1); }));
            });
        }

        /// <summary>Switching 3D off and on while the picture is in sight.</summary>
        static void Leaving(List<Game> games)
        {
            Stopwatch w = Stopwatch.StartNew();
            Ui.After(300, () => { shell.Settings.LivingPictures = false; shell.ApplyPictures(); });
            Ui.After(3300, () => { shell.Settings.LivingPictures = true; shell.ApplyPictures(); });
            Shoot(7.5, w, frames => { Judge("switched off and on", frames, 9); shell.Close(); });
        }

        static void Shoot(double seconds, Stopwatch w, Action<List<Frame>> then)
        {
            List<Frame> frames = new List<Frame>();
            double until = w.Elapsed.TotalSeconds + seconds;
            Thread t = new Thread(() =>
            {
                Bitmap[] b = Windows4.Select(r => new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)).ToArray();
                while (w.Elapsed.TotalSeconds < until)
                {
                    Frame f = new Frame { At = w.Elapsed.TotalSeconds, Grey = new byte[b.Length][] };
                    for (int i = 0; i < b.Length; i++)
                    {
                        using (Graphics g = Graphics.FromImage(b[i])) g.CopyFromScreen(Windows4[i].Location, System.Drawing.Point.Empty, b[i].Size);
                        BitmapData d = b[i].LockBits(new Rectangle(0, 0, b[i].Width, b[i].Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                        byte[] raw = new byte[d.Stride * d.Height], grey = new byte[d.Width * d.Height];
                        Marshal.Copy(d.Scan0, raw, 0, raw.Length);
                        b[i].UnlockBits(d);
                        for (int k = 0; k < grey.Length; k++) grey[k] = (byte)((raw[k * 4] + 2 * raw[k * 4 + 1] + raw[k * 4 + 2]) / 4);
                        f.Grey[i] = grey;
                    }
                    frames.Add(f);
                    Thread.Sleep(24);
                }
                shell.Dispatcher.BeginInvoke(new Action(() => then(frames)));
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>How far one part of the picture moved between two frames, in pixels (Lucas-Kanade).</summary>
        static double[] Moved(byte[] a, byte[] b, int w)
        {
            double xx = 0.001, yy = 0.001, xy = 0, xt = 0, yt = 0;
            int h = a.Length / w;
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    double gx = (a[i + 1] - a[i - 1] + b[i + 1] - b[i - 1]) / 4.0, gy = (a[i + w] - a[i - w] + b[i + w] - b[i - w]) / 4.0, t = b[i] - a[i];
                    xx += gx * gx; yy += gy * gy; xy += gx * gy; xt += gx * t; yt += gy * t;
                }
            double det = xx * yy - xy * xy;
            return Math.Abs(det) < 1 ? new double[2] : new[] { (-yy * xt + xy * yt) / det, (xy * xt - xx * yt) / det };
        }

        static void Judge(string what, List<Frame> frames, double most = 3)
        {
            double fastest = 0, jump = 0, fastestAt = 0, jumpAt = 0, oneFrame = 0;
            for (int part = 0; part < Windows4.Length; part++)
            {
                const double step = 0.15; // the speed, averaged over this long
                List<double[]> speeds = new List<double[]>();
                double x = 0, y = 0, from = frames[0].At, first = from;
                for (int i = 1; i < frames.Count; i++)
                {
                    double[] m = Moved(frames[i - 1].Grey[part], frames[i].Grey[part], Windows4[part].Width);
                    x += m[0]; y += m[1];
                    oneFrame = Math.Max(oneFrame, Math.Sqrt(m[0] * m[0] + m[1] * m[1]));
                    double took = frames[i].At - from;
                    if (took < step) continue;
                    speeds.Add(new[] { frames[i].At, x / took, y / took });
                    x = y = 0;
                    from = frames[i].At;
                }
                for (int i = 0; i < speeds.Count; i++)
                {
                    double v = Math.Sqrt(speeds[i][1] * speeds[i][1] + speeds[i][2] * speeds[i][2]);
                    if (v > fastest) { fastest = v; fastestAt = speeds[i][0]; }
                    if (i == 0) continue;
                    double dx = speeds[i][1] - speeds[i - 1][1], dy = speeds[i][2] - speeds[i - 1][2], j = Math.Sqrt(dx * dx + dy * dy);
                    if (j > jump) { jump = j; jumpAt = speeds[i][0]; }
                }
            }
            report.AppendLine(string.Format("      {0}: {1} frames; fastest {2:0.0} px/s at {3:0.0} s; biggest sudden change {4:0.0} px/s at {5:0.0} s; furthest in one frame {6:0.00} px", what, frames.Count, fastest, fastestAt, jump, jumpAt, oneFrame));
            Check(what + ": it never snaps", fastest < 18 && jump < most);
        }
    }
}
