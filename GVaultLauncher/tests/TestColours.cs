using System;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--selftest folder --launch colours": the theme and the colour in Settings are apart from each other, and every theme takes the
    /// colour. "coloursarabic" does the same in Arabic.</summary>
    static partial class SelfTest
    {
        static int RunColours(LibraryStore store, string launch)
        {
            Settings old = new Settings { Theme = "Ember", Color = "" };
            Check("an old colour theme becomes Classic in that colour", Theme.Get(old).Name == "Classic" && Theme.Get(old).Colour == "Ember" && Theme.Get(old).Song.Name == "Ember");
            Check("a new one is Classic in white", Theme.Get(new Settings()).Name == "Classic" && Theme.Get(new Settings()).Colour == "White");
            store.Load();
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            store.Settings.Theme = "Still water";
            store.Settings.Color = "Red";
            store.Settings.Motion = true;
            store.Settings.Language = launch == "coloursarabic" ? "Arabic" : "English";
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(3600, () => { Screen("c-0-welcome-red"); shell.Send(Nav.Accept); Ui.After(3000, Colours); }); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void Colours()
        {
            Settings o = shell.Settings;
            Action<string, string, string> now = (look, colour, name) => { Check(look + " in " + colour, o.Theme == look && Theme.ColourOf(o) == colour); Screen(name); };
            Action<int> other = k => ((SettingsScreen)shell.Front).Every.First(p => p.Key == (k == 0 ? "Background" : "Look")).Value[k].Change(1); // the next one, as if chosen in the list
            InTurn(0,
                0, (Action)(() => { now("Still water", "Red", "c-1-water-red"); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                900, (Action)(() => { Screen("c-2-settings"); other(0); }),
                500, (Action)(() => { Check("another theme, the same colour", o.Theme == "Tiles" && Theme.ColourOf(o) == "Red"); shell.Go("Games"); }),
                2600, (Action)(() => { now("Tiles", "Red", "c-3-tiles-red"); shell.Push(new SettingsScreen(shell, "Look", 1)); }),
                700, (Action)(() => other(1)),
                500, (Action)(() => { Check("another colour, the same theme", o.Theme == "Tiles" && Theme.ColourOf(o) == "Pink"); Screen("c-4-settings-pink"); shell.Push(new SettingsScreen(shell, "Background", 0)); other(0); shell.Go("Games"); }),
                2600, (Action)(() => { now("Sky", "Pink", "c-5-sky-pink"); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                700, (Action)(() => { other(0); shell.Go("Games"); }),
                2600, (Action)(() => { now("Horizon", "Pink", "c-5-horizon-pink"); shell.Push(new SettingsScreen(shell, "Background", 0)); }),
                900, (Action)(() => { other(0); shell.Go("Games"); }),
                2600, (Action)(() => { now("Classic", "Pink", "c-6-classic-pink"); shell.Go("Library"); }),
                1800, (Action)(() => { Screen("c-7-library-pink"); shell.StartOver(); }),
                3600, (Action)(() => { Screen("c-8-welcome-pink"); shell.Send(Nav.Accept); }),
                2200, (Action)(() => { Screen("c-9-setup-pink"); shell.Close(); }));
        }
    }
}