using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace GVault
{
    /// <summary>
    /// "--launch classicfast": the row of covers in the Classic theme while the selection moves fast. Nothing may be seen behind the covers. "classicfastarabic" does it in Arabic. The screenshots are for looking at.
    /// </summary>
    static partial class SelfTest
    {
        static int RunClassic(LibraryStore store, string launch)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.LivingPictures = true;
            store.Settings.Theme = "Classic";
            smooth = launch == "classicsmooth";
            store.Settings.Color = "Gold";
            store.Settings.Language = launch.EndsWith("arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(2600, () => { shell.Send(Nav.Accept); Ui.After(2600, Bright); }); };
            app.Run(shell);
            return Finish();
        }

        static bool smooth;
        static void Mark(string what) { report.AppendLine("mark " + System.Diagnostics.Stopwatch.GetTimestamp() + " " + what); }

        /// <summary>For a program beside this one that writes down what reaches the screen ("classicsmooth").</summary>
        static void Phase(string what, int moves, int apart, int across, Action then)
        {
            int at = 0, way = -1;
            Mark(what);
            Action<int> go = null;
            go = n =>
            {
                if (n == moves) { Mark("rest"); Ui.After(1500, then); return; }
                if (at + way < -across || at + way > 0) way = -way;
                at += way;
                shell.Send(way > 0 ? Nav.Right : Nav.Left);
                Ui.After(apart, () => go(n + 1));
            };
            go(0);
        }

        /// <summary>Beside the game with the brightest background, where anything dark is seen best.</summary>
        static void Bright()
        {
            Game white = shell.Store.Games.FirstOrDefault(g => g.Title.Contains("Most Wanted")) ?? shell.VisibleGames().First(g => !g.IsApp);
            shell.Home.Reveal(white);
            if (smooth) { Ui.After(3000, () => Phase("single moves", 6, 1000, 1, () => Phase("fast moves", 40, 130, 5, () => Phase("a key held down", 80, 50, 6, () => { Mark("end"); shell.Close(); })))); return; }
            Ui.After(2200, () => { Screen("k-0-still"); Burst(1); });
        }

        /// <summary>Some fast moves, and a picture in the middle of the last one.</summary>
        static void Burst(int n)
        {
            if (n == 9)
            {
                shell.Send(Nav.First);
                Ui.After(700, () => Pace("classic, a key held down", 60, 70, BackAndForth(11), () => { Ui.After(700, () => { Screen("k-9-still-again"); shell.Close(); }); }));
                return;
            }
            Nav way = n % 2 == 1 ? Nav.Right : Nav.Left;
            int moves = 1 + n % 3 + (n > 4 ? 1 : 0), apart = n > 4 ? 45 : 80;
            Action<int> go = null;
            go = k =>
            {
                shell.Send(way);
                if (k + 1 < moves) Ui.After(apart, () => go(k + 1));
                else Ui.After(60, () => { Screen("k-" + n + "-moving"); Ui.After(500, () => Burst(n + 1)); });
            };
            go(0);
        }
    }
}