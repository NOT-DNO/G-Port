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
            string[] pc = { "Palworld", "Borderlands 2", "Shadow of the Tomb Raider", "Moonlighter", "Overcooked! 2" };
            store.Games.RemoveAll(x => x.IsApp || x.Title.StartsWith("Freak") || !x.Platform.StartsWith("PlayStation") && x.Platform != "PSP" && !pc.Contains(x.Title));
            // Playtimes of the made-up player, never the real ones
            store.History.Clear();
            int[] hours = { 31, 12, 24, 7, 18 }; long now = Clock.Now;
            foreach (Game g in store.Games) { g.PlaySeconds = g.ImportedSeconds = 0; g.LastPlayed = 0; g.LastSession = 0; g.Launches = 0; }
            for (int i = 0; i < pc.Length; i++)
            {
                Game g = store.Games.FirstOrDefault(x => x.Title == pc[i]); if (g == null) continue;
                g.PlaySeconds = hours[i] * 3600; g.LastPlayed = now - (i + 1) * 86400; g.Launches = 3;
                store.History.Add(new Play { Id = g.Id, At = g.LastPlayed, Seconds = 1800 + i * 2700 % 7000 });
            }
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate
            {
                List<object> steps = new List<object> { 3500, (Action)(() => { Screen("0 Welcome"); shell.Send(Nav.Accept); }), 2500, (Action)(() => { SteamStatus.Online = true; shell.Bell.News("latest", new List<NewsItem> { Story("A new game", 2) }); shell.TickFront(); shell.Go("Games"); shell.Home.Reveal(store.Games.First(x => x.Title.StartsWith("God of War"))); }), 5500, (Action)(() => Screen("1 Games")) };
                foreach (string p in new[] { "Hub", "Library", "Store", "Search" }) { string page = p; steps.Add(100); steps.Add((Action)(() => shell.Go(page))); steps.Add(page == "Library" || page == "Search" ? 2500 : 6000); steps.Add((Action)(() => Screen("2 " + page))); }
                steps.Add(100); steps.Add((Action)(() => { shell.Go("Games"); shell.OpenSettings(); })); steps.Add(1500); steps.Add((Action)(() => { Screen("3 Settings"); shell.Close(); }));
                InTurn(0, steps.ToArray());
            };
            app.Run(shell);
            return Finish();
        }
    }
}