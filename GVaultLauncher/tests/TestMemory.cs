using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>"--selftest folder --launch memory": goes through every game and page and reports memory and processor use.</summary>
    static partial class SelfTest
    {
        static long peak;

        static long Memory()
        {
            using (Process p = Process.GetCurrentProcess()) return p.PrivateMemorySize64 / 1048576;
        }

        static int RunMemory(LibraryStore store)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += delegate { peak = Math.Max(peak, Memory()); };
            t.Start();
            shell.Loaded += delegate
            {
                using (Process me = Process.GetCurrentProcess()) report.AppendLine("start " + (DateTime.Now - me.StartTime).TotalMilliseconds.ToString("0") + " ms until the window is there, processor " + me.TotalProcessorTime.TotalMilliseconds.ToString("0") + " ms");
                shell.Art.QueueMissing();
                Ui.After(6000, () =>
                {
                    shell.Send(Nav.Accept);
                    Ui.After(1500, () => { Note("home, first game"); Walk(shell.VisibleGames().Where(g => !g.IsApp).ToList(), 0, 0); });
                });
            };
            app.Run(shell);
            return Finish();
        }

        /// <summary>"--launch startup": how long until the window is drawn. "startupplain" the same without what Windows has noted from before.</summary>
        static int RunStartup(LibraryStore store)
        {
            store.Load();
            Application app = Program.NewApp();
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.ContentRendered += delegate
            {
                using (Process me = Process.GetCurrentProcess()) report.AppendLine("start " + (DateTime.Now - me.StartTime).TotalMilliseconds.ToString("0") + " ms");
                Ui.After(700, shell.Close);
            };
            app.Run(shell);
            return Finish();
        }

        static void Note(string what) { report.AppendLine("mem   " + what + ": " + Memory() + " MB, of it .NET " + GC.GetTotalMemory(false) / 1048576); }

        /// <summary>Every game four times, faster than anyone would, so pictures pile up if they are going to.</summary>
        static void Walk(List<Game> games, int n, int round)
        {
            if (n == games.Count) { n = 0; round++; Note("after round " + round); }
            if (round == 4) { Ui.After(4000, () => { Note("four seconds after stopping"); Pages(0); }); return; }
            Reveal(games[n]);
            Ui.After(500, () => { if (round == 1) report.AppendLine("      " + games[n].Title + ": background " + B.PictureSize + ", cover " + Path.GetFileName(games[n].CoverPath ?? "-")); Walk(games, n + 1, round); });
        }

        static void Pages(int n)
        {
            string[] all = { "Hub", "Store", "Library", "Games" };
            if (n == all.Length)
            {
                Ui.After(4000, () => { Note("resting on home"); uint ui = GetCurrentThreadId(); Cpu("resting on home", () => Rest("4 s later", ui, () => Rest("8 s later", ui, () => Rest("12 s later", ui, () => { shell.WindowState = WindowState.Minimized; Ui.After(1500, () => Cpu("minimized, as while a game runs", () => { report.AppendLine("mem   highest: " + peak + " MB, covers kept " + Images.Held / 1048576 + " MB"); shell.Close(); })); })))); });
                return;
            }
            shell.Go(all[n]);
            Ui.After(3000, () => { Note(all[n]); Pages(n + 1); });
        }
    }
}