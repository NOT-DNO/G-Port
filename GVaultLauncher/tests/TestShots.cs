using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch shots-Sky" (or another theme): the pictures for the readme, with a made-up player.</summary>
    static partial class SelfTest
    {
        static int RunShots(LibraryStore store, string mode)
        {
            store.Load();
            Settings o = store.Settings;
            string look = mode.Split('-')[1].Replace('_', ' ');
            o.Theme = look;
            o.Language = "English";
            o.PlayerName = "Player";
            o.Color = "White";
            o.SetUp = o.Motion = true;
            o.TileSize = "Medium";
            store.Games.RemoveAll(x => x.Platform.StartsWith("Nintendo") || x.Title.StartsWith("Freak"));
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate
            {
                List<object> steps = new List<object> { 3500, (Action)(() => { Screen("0 Welcome"); shell.Send(Nav.Accept); }), 2500, (Action)(() => { shell.Go("Games"); shell.Home.Reveal(store.Games.First(x => x.Title.StartsWith("God of War"))); }), 5500, (Action)(() => Screen("1 Games")) };
                foreach (string p in new[] { "Hub", "Library", "Store", "Search" }) { string page = p; steps.Add(100); steps.Add((Action)(() => shell.Go(page))); steps.Add(page == "Library" || page == "Search" ? 2500 : 6000); steps.Add((Action)(() => Screen("2 " + page))); }
                steps.Add(100); steps.Add((Action)(() => { shell.Go("Games"); shell.OpenSettings(); })); steps.Add(1500); steps.Add((Action)(() => { Screen("3 Settings"); shell.Close(); }));
                InTurn(0, steps.ToArray());
            };
            app.Run(shell);
            return Finish();
        }
    }
}