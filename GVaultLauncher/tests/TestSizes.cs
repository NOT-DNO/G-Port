using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--selftest folder --launch sizes-Tiles" (or another theme; "sizes-Tiles-Arabic"): Small, Medium and Large on every page that shows games. Silent and beside the screen.</summary>
    static partial class SelfTest
    {
        static int RunSizes(LibraryStore store, string launch)
        {
            Program.Quicker();
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; };
            allLook = launch.Split('-')[1].Replace('_', ' ');
            Settings s = store.Settings;
            s.Theme = allLook;
            s.Color = "White";
            s.OnlineMusic = s.OnlineArt = s.Fullscreen = false;
            s.TileSize = "Medium";
            s.Language = launch.EndsWith("-Arabic") ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(2600, () => { shell.Send(Nav.Accept); Ui.After(2000, () => One(SizeJobs(), 0)); }); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void SetSize(string z)
        {
            Setting x = ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Look").Value.First(v => v.Name == Lang.T("Game tiles"));
            for (int i = 0; i < 3 && shell.Settings.TileSize != z; i++) x.Change(1);
        }

        static List<Action<Action>> SizeJobs()
        {
            List<Action<Action>> j = new List<Action<Action>>();
            foreach (string size in new[] { "Small", "Large", "Medium" })
            {
                string z = size;
                foreach (string page in new[] { "Games", "Apps", "Library", "Search" })
                {
                    string p = page;
                    // The page is open below the settings while the size changes, as when someone really does it.
                    j.Add(Do1(() => { shell.Go(p); if (shell.Front is TextPrompt) shell.Send(Nav.Back); }, 300));
                    j.Add(Do1(() => shell.Push(new SettingsScreen(shell, "Look")), 200));
                    j.Add(Do1(() => { SetSize(p == "Games" ? z : HomeScreen.Sizes[(Array.IndexOf(HomeScreen.Sizes, z) + 1) % 3]); SetSize(z); }, 100));
                    j.Add(Do1(() => shell.Send(Nav.Back), 100));
                    j.Add(Do1(() => { if (shell.Front is SettingsScreen) shell.Send(Nav.Back); }, 900)); // Sky goes to its tabs first
                    j.Add(Do1(() => { Check(p + " " + z + ": back from the settings", !(shell.Front is SettingsScreen) && shell.Settings.TileSize == z); Screen(p + "-" + z + "-1"); }, 50));
                    j.Add(next => Held(p + " " + z + ", a key held down", 30, 70, next));
                    j.Add(Do1(() => shell.Send(Nav.Last), 900));
                    j.Add(Do1(() => { Screen(p + "-" + z + "-2"); shell.Send(Nav.First); }, 300));
                    if (p != "Search") continue;
                    j.Add(Do1(() => shell.SendText("er"), 1100));
                    j.Add(Do1(() => { Screen(p + "-" + z + "-3"); shell.Send(Nav.Down); shell.Send(Nav.Right); }, 500));
                    j.Add(Do1(() => { Screen(p + "-" + z + "-4"); if (shell.Front is TextPrompt) shell.Send(Nav.Back); shell.Go("Games"); }, 300));
                }
            }
            return j;
        }
    }
}