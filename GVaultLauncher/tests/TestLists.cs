using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace GVault
{
    /// <summary>"--launch lists" and "listsArabic": in every theme, every setting that is one of several opens a list and nothing is turned with arrows; and the light behind the settings never jumps.</summary>
    static partial class SelfTest
    {
        /// <summary>Opens the list of the chosen setting and takes the one after the one that is on.</summary>
        static void NextInList()
        {
            shell.Send(Nav.Accept);
            Sheet x = shell.Front as Sheet;
            Check("a list opens", x != null);
            if (x == null) return;
            int to = (x.At + 1) % x.Items.Count, tries = 0;
            while (x.At != to && tries++ < 40) shell.Send(x.At < to ? Nav.Down : Nav.Up);
            shell.Send(Nav.Accept);
        }

        static int listHalf; // "lists1", "lists2": every other theme, to run beside each other
        static void ListSteps()
        {
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            Action<string, int> page = (part, row) => { while (!(shell.Front is HomeScreen)) shell.GoBack(); shell.Push(new SettingsScreen(shell, part, row)); };
            Func<string, int, Setting> at = (part, row) => ((SettingsScreen)shell.Front).Every.First(p => p.Key == part).Value[row];
            // What moves behind the page, and where it is in its movement: the light, or Shizuka with her lantern.
            DependencyProperty lantern = (DependencyProperty)typeof(GStudio.LanternFigure).GetField("Time", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Func<bool> night = () => shell.Settings.Theme == StudioThemes.Night;
            Func<double> time = () => night() ? (double)Everything(shell).OfType<GStudio.LanternFigure>().First().GetValue(lantern) : Everything(shell).OfType<Ground>().First().Time;
            Func<Setting> moving = () => night() ? new SettingsScreen(shell).Every.First(p => p.Key == "Background").Value[1] : ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Background").Value[1];
            Action<bool> away = yes => { if (night()) GStudio.LanternFigure.Wake(!yes); else Everything(shell).OfType<Ground>().First().Away(yes); };
            List<KeyValuePair<string, List<Setting>>> every = new SettingsScreen(shell).Every;
            foreach (string l in Theme.Looks.Where((x, i) => listHalf == 0 || i % 2 == listHalf - 1))
            {
                string look = l;
                then(100, () => { shell.Settings.Theme = look; shell.ApplyTheme(); shell.Go("Games"); });
                foreach (KeyValuePair<string, List<Setting>> p in every)
                    for (int k = 0; k < p.Value.Count; k++)
                    {
                        if (!p.Value[k].Turns || p.Value[k].Looks) continue;
                        string part = p.Key, name = look + ", " + p.Value[k].Name, was = null;
                        int row = k;
                        bool language = part == "Look" && k == 0, colour = p.Value[k].Dots != null;
                        Setting s = null;
                        then(120, () =>
                        {
                            page(part, row);
                            was = at(part, row).Value();
                            shell.Send(Nav.Right);
                            Check(name + ": right changes nothing", at(part, row).Value() == was && shell.Front is SettingsScreen);
                            page(part, row);
                            s = at(part, row);
                        });
                        then(language || colour || part == "Background" ? 500 : 60, () =>
                        {
                            if (language || part == "Background" && row < 3) Screen("page-" + look + "-" + part);
                            Check(name + ": no arrows", !Everything(shell).OfType<TextBlock>().Any(t => t.IsVisible && (t.Text.Contains("\u2039") || t.Text.Contains("\u203A"))));
                            shell.Send(Nav.Accept);
                        });
                        then(colour ? 500 : 60, () =>
                        {
                            Sheet x = shell.Front as Sheet;
                            Check(name + ": a list", x != null && x.Items.Count > 1 && x.Items[x.At].Text == was);
                            if (x == null) return;
                            if (colour || row > 1 && part == "Background") Screen("list-" + look + "-" + (colour ? "Color" : part));
                            if (language) { shell.Send(Nav.Back); return; }
                            int from = x.At;
                            shell.Send(from == 0 ? Nav.Down : Nav.Up);
                            string to = x.Items[x.At].Text;
                            shell.Send(Nav.Accept);
                            Check(name + ": " + was + " to " + to, shell.Front is SettingsScreen && s.Value() == to && to != was);
                            shell.Send(Nav.Accept);
                            shell.Send(from == 0 ? Nav.Up : Nav.Down);
                            shell.Send(Nav.Accept);
                            Check(name + ": and back", shell.Front is SettingsScreen && s.Value() == was);
                        });
                    }
                // The light behind the page: the same moment, whatever is switched.
                double before = 0, held = 0;
                then(100, () => { if (night()) { while (shell.Front is SettingsScreen) shell.GoBack(); shell.Go("Games"); } else page("Background", 1); });
                then(900, () =>
                {
                    Setting m = moving();
                    before = time();
                    m.Change(0);
                    held = time();
                    Check(look + ": movement off, the same light", !shell.Settings.Motion && before > (night() ? 1 : 40) && Math.Abs(held - before) < 0.2);
                });
                then(400, () =>
                {
                    Check(look + ": it stands still", time() == held);
                    moving().Change(0);
                    Check(look + ": movement on, the same light", shell.Settings.Motion && Math.Abs(time() - held) < 0.2);
                });
                then(500, () => { Check(look + ": and it goes on", time() > held + 0.2 && time() < held + 2); away(true); held = time(); });
                then(500, () => { Check(look + ": another program is in front, it waits", time() == held); away(false); });
                then(300, () => Check(look + ": back at the same light", time() > held && time() < held + 1));
            }
            then(100, () => { if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0); shell.Close(); });
            InTurn(0, steps.ToArray());
        }
    }
}
