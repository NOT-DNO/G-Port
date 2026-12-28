using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>What the self-tests share: pictures of the window, one step after another, and how smoothly it moves.</summary>
    static partial class SelfTest
    {
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmFlush();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr window, IntPtr dc, uint how);

        /// <summary>From Windows itself: the other way of taking pictures leaves out what the graphics card draws.</summary>
        static void Screen(string name)
        {
            if (shell.Left < -1000) { Taken(name); return; } // beside the screen Windows must be woken up first
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(1920, 1080))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b)) { IntPtr h = g.GetHdc(); PrintWindow(new System.Windows.Interop.WindowInteropHelper(shell).Handle, h, 2); g.ReleaseHdc(h); } // only our own window, also when another is over it
                b.Save(System.IO.Path.Combine(dir, name + ".jpg"), System.Drawing.Imaging.ImageFormat.Jpeg);
            }
        }

        static void Taken(string name)
        {
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap((int)shell.Width, (int)shell.Height))
            {
                // Windows does not follow a window that nobody can see: the first look wakes it up, the last one is kept.
                for (int i = 0; i < 3; i++)
                {
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b))
                    {
                        IntPtr to = g.GetHdc();
                        PrintWindow(new System.Windows.Interop.WindowInteropHelper(shell).Handle, to, 2);
                        g.ReleaseHdc(to);
                    }
                    DwmFlush();
                }
                b.Save(System.IO.Path.Combine(dir, name + ".jpg"), System.Drawing.Imaging.ImageFormat.Jpeg);
            }
        }

        /// <summary>One thing after another, each a while after the last.</summary>
        static void InTurn(int n, params object[] steps)
        {
            if (n >= steps.Length) return;
            Ui.After((int)steps[n], () => { ((Action)steps[n + 1])(); InTurn(n + 2, steps); });
        }

        static void Pace(string what, int moves, int apart, Action move, Action then)
        {
            List<double> gaps = new List<double>();
            TimeSpan last = TimeSpan.Zero;
            EventHandler tick = (o, e) => { TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; if (last != TimeSpan.Zero) gaps.Add((t - last).TotalMilliseconds); last = t; };
            CompositionTarget.Rendering += tick;
            Action<int> step = null;
            step = n =>
            {
                if (n < moves) { move(); Ui.After(apart, () => step(n + 1)); return; }
                CompositionTarget.Rendering -= tick;
                gaps.Sort();
                double fps = gaps.Count / (gaps.Sum() / 1000);
                report.AppendLine(string.Format("      {0}: {1:0} frames a second, usual {2:0.0} ms, slowest 1 in 100 {3:0.0} ms, worst {4:0.0} ms, over 34 ms: {5}", what, fps, gaps[gaps.Count / 2], gaps[gaps.Count * 99 / 100], gaps.Last(), gaps.Count(x => x > 34)));
                Check(what + ": smooth", fps > 50 && gaps[gaps.Count * 99 / 100] < 34);
                then();
            };
            step(0);
        }

        static Action BackAndForth(int across)
        {
            int at = 0, way = 1;
            return () => { if (at + way > across || at + way < 0) way = -way; at += way; shell.Send(way > 0 ? Nav.Right : Nav.Left); };
        }

        static void Playing(Game g)
        {
            typeof(SessionManager).GetProperty("Current").GetSetMethod(true).Invoke(shell.Sessions, new object[] { g == null ? null : new Session { Game = g, Running = true } });
        }
    }
}
