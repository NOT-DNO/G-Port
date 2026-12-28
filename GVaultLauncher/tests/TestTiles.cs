using System;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--selftest folder --launch tiles": covers are whole.</summary>
    static partial class SelfTest
    {
        static int RunTiles(LibraryStore store)
        {
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Motion = true;
            store.Settings.Theme = "Midnight"; // a colour that was a theme once: Classic
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(4000, () => { shell.Send(Nav.Accept); Ui.After(2500, Whole); }); };
            app.Run(shell);
            return Finish();
        }

        static void Whole()
        {
            Check("there are covers", shell.Home.GameCards.Count() > 3);
            foreach (Card c in shell.Home.GameCards)
                Check("whole cover: " + c.Game.Title + ", " + Math.Round(c.Cut * 100) + " percent hidden", c.Cut <= 0.06 && Math.Abs(c.Height / c.Width - 1.5) < 0.01);
            shell.Send(Nav.Right);
            Ui.After(900, () =>
            {
                Shot("tiles-next");
                shell.Go("Apps");
                Ui.After(1500, () => { Shot("tiles-apps"); shell.Close(); });
            });
        }
    }
}