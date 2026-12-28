using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace GVault
{
    /// <summary>"--launch keys-Sky", also "...-Arabic": gives actions other keys and buttons, and looks whether everything goes by them.</summary>
    static partial class SelfTest
    {
        static int RunKeys(LibraryStore store, string mode)
        {
            store.Load();
            Settings o = store.Settings;
            o.Theme = mode.Split('-')[1].Replace('_', ' ');
            o.Language = mode.EndsWith("Arabic") ? "Arabic" : "English";
            o.SetUp = true;
            o.Keys = "Accept=Nonsense/Accept;Back=F9/Back;Play=F9/Play"; // broken: two on one key
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { shell.Send(Nav.Accept); Ui.After(1500, KeySteps); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void KeySteps()
        {
            Check("broken settings: everything as at first", !KeyMap.Changed && KeyMap.KeyOf(Nav.Accept) == Key.Enter);
            shell.OpenSettings();
            Action change = () => ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Controls").Value.First(x => x.Name == Lang.T("Change the keys")).Change(0);
            Func<KeyChanger> on = () => shell.Front as KeyChanger;
            InTurn(0,
                700, (Action)(() => { shell.GoBack(); shell.Push(new SettingsScreen(shell, "Controls", 0)); }),
                900, (Action)(() => { Screen("z-0-controls"); change(); }),
                700, (Action)(() => { Check("the list is there", on() != null); Screen("z-1-list"); Tap(Key.Enter); }),
                300, (Action)(() => { Check("it waits", on().Waits); Screen("z-2-waits"); Tap(Key.E); }),
                300, (Action)(() => { Check("E selects now", !on().Waits && KeyMap.KeyOf(Nav.Accept) == Key.E); Tap(Key.Down); Tap(Key.Down); Tap(Key.E); Tap(Key.F2); }),
                300, (Action)(() => { Check("a taken key: the two change places", KeyMap.KeyOf(Nav.Play) == Key.F2 && KeyMap.KeyOf(Nav.Options) == Key.Space); Tap(Key.Enter); }),
                300, (Action)(() => { Check("Enter still selects as well", on().Waits); Tap(Key.Escape); }),
                300, (Action)(() => { Check("Esc: never mind", !on().Waits && on() != null && KeyMap.KeyOf(Nav.Play) == Key.F2); Tap(Lang.Rtl ? Key.Left : Key.Right); Tap(Key.Enter); shell.FromPad(Nav.Options); }),
                300, (Action)(() => { Check("the same with a button", KeyMap.PadOf(Nav.Play) == Nav.Options && KeyMap.PadOf(Nav.Options) == Nav.Play && KeyMap.FromPad(Nav.Options) == Nav.Play); Screen("z-3-changed"); Tap(Key.Escape); }),
                900, (Action)(() => { Check("closed, and the settings are there again", on() == null && shell.Front is SettingsScreen); Screen("z-4-controls-new"); }),
                100, (Action)(() =>
                {
                    ModifierKeys none = ModifierKeys.None;
                    Check("F2 plays", Shell.KeyNav(Key.F2, none, false) == Nav.Play);
                    Check("Space opens the options, but writes where one types", Shell.KeyNav(Key.Space, none, false) == Nav.Options && Shell.KeyNav(Key.Space, none, true) == Nav.None);
                    Check("E writes where one types", Shell.KeyNav(Key.E, none, true) == Nav.None && Shell.KeyNav(Key.E, none, false) == Nav.Accept);
                    Check("Enter and the arrows go on working", Shell.KeyNav(Key.Enter, none, true) == Nav.Accept && Shell.KeyNav(Key.Left, none, false) == Nav.Left);
                    string kept = shell.Settings.Keys;
                    KeyMap.Reset();
                    KeyMap.Load(shell.Settings);
                    Check("kept: " + kept, KeyMap.KeyOf(Nav.Accept) == Key.E && KeyMap.PadOf(Nav.Play) == Nav.Options);
                    shell.Go("Games");
                }),
                1200, (Action)(() => { Screen("z-5-games"); shell.OpenSettings(); shell.GoBack(); shell.Push(new SettingsScreen(shell, "Controls", 0)); }),
                700, (Action)(() => change()),
                400, (Action)(() => { for (int i = 0; i < 16; i++) Tap(Key.Down); Tap(Lang.Rtl ? Key.Right : Key.Left); Tap(Key.Enter); Check("back to the first keys", !KeyMap.Changed && shell.Settings.Keys == ""); shell.Close(); }));
        }
    }
}
