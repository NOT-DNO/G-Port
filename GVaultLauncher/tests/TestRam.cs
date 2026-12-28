using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch ram-Tiles" (or another theme): what the memory is made of, on the home screen and with one thing after another turned off. About 40 seconds.</summary>
    static partial class SelfTest
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Region { public IntPtr Base, Allocation; public uint First; public uint Part; public IntPtr Size; public uint State, Protect, Type, Pad; }
        [DllImport("kernel32.dll")]
        static extern IntPtr VirtualQuery(IntPtr at, out Region r, IntPtr size);

        /// <summary>The largest blocks of private memory, those of one size together.</summary>
        static void Blocks(string what)
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Dictionary<long, long> sums = new Dictionary<long, long>();
            long at = 0, all = 0;
            Region r;
            while (VirtualQuery((IntPtr)at, out r, (IntPtr)Marshal.SizeOf(typeof(Region))) != IntPtr.Zero)
            {
                long size = (long)r.Size;
                if (r.State == 0x1000 && r.Type == 0x20000) { long k = (long)r.Allocation, had; sums.TryGetValue(k, out had); sums[k] = had + size; all += size; }
                at = (long)r.Base + size;
                if (size <= 0) break;
            }
            report.AppendLine("mem   " + what + ": " + Memory() + " MB, blocks " + all / 1048576 + ", .NET " + GC.GetTotalMemory(false) / 1048576 + ", covers " + Images.Held / 1048576);
            report.AppendLine("      " + string.Join("  ", sums.Values.Where(v => v >= 512 * 1024).GroupBy(v => Math.Round(v / 1048576.0, 1)).OrderByDescending(g => g.Key * g.Count()).Take(16).Select(g => g.Count() + " x " + g.Key)) + "  | small ones together " + sums.Values.Where(v => v < 512 * 1024).Sum() / 1048576);
        }

        static int RunRam(LibraryStore store, string launch)
        {
            Program.Quicker();
            store.Load();
            Application app = Program.NewApp();
            Settings s = store.Settings;
            s.Theme = launch.Split('-')[1].Replace('_', ' ');
            s.Motion = true;
            s.OnlineArt = s.OnlineMusic = s.Fullscreen = false;
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            if (launch.EndsWith("-first")) shell.Loaded += delegate
            {
                List<Action<Action>> j = new List<Action<Action>>();
                j.Add(Do1(() => shell.Send(Nav.Accept), 5000));
                foreach (string page in new[] { "Hub", "Apps", "Library", "Store", "Search", "Games", "a game", "Settings", "Hub", "Apps", "Library", "Store", "Search" })
                {
                    string p = page;
                    int n = 0;
                    j.Add(next => Pace(p + (j.Count < 0 ? "" : ", opened"), 2, 900, () => { if (n++ > 0) return; if (p == "a game") shell.Push(new GameScreen(shell, PlayGames()[0])); else if (p == "Settings") { shell.Go("Games"); shell.OpenSettings(); } else shell.Go(p); }, next));
                }
                One(j, 0);
            };
            else if (launch.EndsWith("-used")) shell.Loaded += delegate
            {
                int k = 0;
                Ui.After(2500, () => { shell.Send(Nav.Accept); Ui.After(5000, () => { Blocks("home, fresh"); Pace("all pages", 18, 450, () => { if (k % 6 == 3) { shell.Go("Games"); List<Game> l = PlayGames(); shell.Push(new GameScreen(shell, l[k++ % l.Count])); } else shell.Go(AllPages[k++ % 6]); }, () => Pace("many games", 24, 420, () => { shell.Go("Games"); List<Game> l = PlayGames(); shell.Push(new GameScreen(shell, l[k++ % l.Count])); }, () =>
                {
                    shell.Go("Games");
                    InTurn(0,
                        3000, (Action)(() => Blocks("home, 3 s after much use")),
                        9000, (Action)(() => { Blocks("home, 12 s after"); Check("packed when nobody touched it (" + Tidy.Packed + " times, the last took " + Tidy.PackedMs.ToString("0") + " ms)", Tidy.Packed > 0 && Tidy.PackedMs < 60); s.LivingPictures = !s.LivingPictures; shell.ApplyPictures(); shell.RestartClip(); }),
                        3000, (Action)(() => { Blocks("3D picture or video changed"); s.Motion = false; shell.ApplyTheme(); shell.RestartClip(); }),
                        3000, (Action)(() => { Blocks("nothing moves"); shell.WindowState = WindowState.Minimized; }),
                        3000, (Action)(() => { Blocks("minimized"); Check("packed when out of the way (" + Tidy.PackedMs.ToString("0") + " ms)", Tidy.Packed > 1); shell.Close(); }));
                })); }); });
            };
            else shell.Loaded += delegate
            {
                InTurn(0,
                    2500, (Action)(() => { Blocks("welcome screen"); shell.Send(Nav.Accept); }),
                    9000, (Action)(() => { Blocks("home, " + (s.LivingPictures ? "3D picture" : "video")); s.LivingPictures = !s.LivingPictures; shell.ApplyPictures(); shell.RestartClip(); }),
                    7000, (Action)(() => { Blocks("home, " + (s.LivingPictures ? "3D picture" : "video")); s.Motion = false; shell.ApplyTheme(); shell.RestartClip(); }),
                    4000, (Action)(() => { Blocks("home, nothing moves"); s.GameMusic = false; shell.RestartMusic(); }),
                    3000, (Action)(() => { Blocks("no game music"); shell.Go("Hub"); }),
                    4000, (Action)(() => { Blocks("hub"); shell.Go("Games"); shell.WindowState = WindowState.Minimized; }),
                    4000, (Action)(() => { Blocks("minimized"); shell.Close(); }));
            };
            app.Run(shell);
            return Finish();
        }
    }
}