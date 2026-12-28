using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace GVault
{
    /// <summary>"--launch parts-Tiles", "parts-Still_water", also "...-Pink" and "...-Arabic": every part of the settings as a picture to look at.</summary>
    static partial class SelfTest
    {
        static int RunParts(LibraryStore store, string mode)
        {
            store.Load();
            Settings o = store.Settings;
            o.Theme = mode.Split('-')[1].Replace('_', ' ');
            o.Language = mode.EndsWith("Arabic") ? "Arabic" : "English";
            o.Color = mode.Contains("Pink") ? "Pink" : mode.Contains("White") ? "White" : "Gold";
            o.Motion = true;
            o.SetUp = true;
            Lang.Use(o.Language);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { shell.Send(Nav.Accept); Ui.After(1500, PartSteps); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            return Finish();
        }

        static void PartSteps()
        {
            shell.OpenSettings();
            SettingsScreen all = (SettingsScreen)shell.Front;
            List<object> steps = new List<object>();
            steps.Add(900);
            steps.Add((Action)(() => { Check("its own picture is behind it: " + all.Ground1, all.Ground1 == Theme.LookOf(shell.Settings.Theme)); Screen("a-0"); }));
            for (int i = 0; i < all.Parts; i++)
            {
                string part = all.Every[i].Key;
                int n = i + 1;
                steps.Add(200);
                steps.Add((Action)(() => { shell.GoBack(); shell.Push(new SettingsScreen(shell, part, 0)); }));
                steps.Add(900);
                steps.Add((Action)(() => { Check("part " + part, ((SettingsScreen)shell.Front).Part == n - 1); Screen("a-" + n + "-" + part); }));
            }
            steps.Add(200);
            steps.Add((Action)(() => shell.Close()));
            InTurn(0, steps.ToArray());
        }
    }
}