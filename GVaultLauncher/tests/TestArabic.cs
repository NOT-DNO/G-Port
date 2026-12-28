using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>"--selftest folder --launch arabic": every page in Arabic, mirrored, with nothing left in English but names.</summary>
    static partial class SelfTest
    {
        static readonly HashSet<string> latin = new HashSet<string>(), cut = new HashSet<string>();
        static int pictures;

        static int RunArabic(LibraryStore store)
        {
            Words();
            store.Load();
            Check("settings from before: English", store.Settings.Language == "English" && new Settings().Language == "English");
            store.Settings.Language = "Arabic";
            store.Settings.Theme = "Classic"; // the others have an Arabic walk of their own
            store.Settings.Clock24 = false;
            store.Settings.Intro = true;
            ScanResult r = Scanner.Run(store.Settings, null);
            store.Merge(r);
            Emulators.Found = r.Emulators;
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (o, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            shell.Loaded += delegate { Ui.After(2500, () => Walk(0)); };
            app.Run(shell);
            Check("every text was translated" + string.Concat(Lang.Missing.Select(x => "\n      " + x)), Lang.Missing.Count == 0);
            Check(pictures + " pictures looked at", pictures > 50);
            foreach (string s in latin.OrderBy(x => x)) report.AppendLine("latin " + s);
            foreach (string s in cut.OrderBy(x => x)) report.AppendLine("cut   " + s);
            return Finish();
        }

        static void Words()
        {
            Lang.Use("Arabic");
            Regex holes = new Regex(@"\{\d\}");
            foreach (KeyValuePair<string, string> w in Lang.Arabic)
            {
                string a = string.Join("", holes.Matches(w.Key).Cast<Match>().Select(m => m.Value).OrderBy(x => x)), b = string.Join("", holes.Matches(w.Value).Cast<Match>().Select(m => m.Value).OrderBy(x => x));
                if (a != b || (!w.Value.Any(Lang.IsArabic) && w.Key != "Shift" && w.Key != "\u201C{0}\u201D")) Check("translation of: " + w.Key, false);
            }
            Check(Lang.Arabic.Count + " translations, names and numbers in place", true);
            string min = "\u062F\u0642\u064A\u0642\u0629", mins = "\u062F\u0642\u0627\u0626\u0642", hour = "\u0633\u0627\u0639\u0629", hours = "\u0633\u0627\u0639\u0627\u062A";
            Check("one, two, few and many minutes", Lang.PlayTime(60) == min && Lang.PlayTime(120) == "\u062F\u0642\u064A\u0642\u062A\u0627\u0646" && Lang.PlayTime(300) == "5 " + mins && Lang.PlayTime(660) == "11 " + min);
            Check("hours: " + Lang.PlayTime(3600 * 103 + 720), Lang.PlayTime(3600) == hour && Lang.PlayTime(3600 * 10) == "10 " + hours && Lang.PlayTime(3600 * 100) == "100 " + hour && Lang.PlayTime(3600 * 103 + 720) == "103 " + hours + " \u0648" + "12 " + min);
            Check("a Latin name keeps its end, an Arabic one is left alone", Lang.Name("Go!") == "\u200EGo!\u200E\u200F" && Lang.Name(min) == min && Lang.Name(Lang.Name("Go!")) == Lang.Name("Go!"));
            Check("names stay names", Lang.Maybe("Steam").Contains("Steam") && Lang.Maybe("PlayStation 2").Contains("PlayStation 2"));
            Check("morning and afternoon", Lang.Time(new DateTime(2026, 1, 1, 9, 5, 0), false) == "9:05 \u0635" && Lang.Time(new DateTime(2026, 1, 1, 21, 5, 0), false) == "9:05 \u0645" && Lang.Time(new DateTime(2026, 1, 1, 21, 5, 0), true) == "21:05");
            byte[] schema = System.Text.Encoding.UTF8.GetBytes("\0" + "7\0\0stats\0\0" + "1\0\0bits\0\0" + "0\0\u0001name\0A\0\0display\0\0name\0\u0001english\0First\0\u0001arabic\0" + min + "\0\u0008\u0008\u0008\u0008\u0008\u0008\u0008");
            Check("achievement names in Arabic where the game has them", Achievements.FromSteam("7", schema, null).All[0].Name == min);
            Lang.Use("English");
            Check("and in English otherwise", Achievements.FromSteam("7", schema, null).All[0].Name == "First");
            Check("English is as before", Lang.PlayTime(3700) == "1 h 1 min" && Lang.DaysAgo(3) == "3 days ago" && Lang.F("Close {0}?", "Go!") == "Close Go!?" && Lang.Date(new DateTime(2026, 12, 5)) == "5 Dec 2026");
        }

        class Stop
        {
            public string Name;
            public int Wait;
            public Action Do;
            public Stop(string n, int w, Action d) { Name = n; Wait = w; Do = d; }
        }

        static Game A { get { return shell.VisibleGames().First(g => !g.IsApp && g.HeroPath != null); } }
        static Action Do(params Nav[] n) { return () => { foreach (Nav x in n) shell.Send(x); }; }

        static readonly Stop[] Stops =
        {
            new Stop("welcome", 100, () => { }),
            new Stop("home", 1500, Do(Nav.Accept)),
            new Stop("home-buttons", 700, Do(Nav.Down)),
            new Stop("home-end", 700, Do(Nav.Up, Nav.Last)),
            new Stop("home-bar", 500, Do(Nav.First, Nav.Up)),
            new Stop("home-apps", 900, () => shell.Go("Apps")),
            new Stop("hub", 4500, () => shell.Go("Hub")),
            new Stop("hub-news", 1500, Do(Nav.NextTab)),
            new Stop("store", 5000, () => shell.Go("Store")),
            new Stop("store-row", 1500, Do(Nav.Down, Nav.Right)),
            new Stop("library", 1500, () => shell.Go("Library")),
            new Stop("library-search", 900, () => { shell.Go("Search"); shell.SendText("cr"); }),
            new Stop("library-nothing", 900, () => { shell.Send(Nav.Back); shell.Send(Nav.Back); shell.Go("Search"); shell.SendText("\u0643\u0631\u0629"); }),
            new Stop("game", 1500, () => { shell.Go("Games"); Reveal(A); shell.Send(Nav.Accept); }),
            new Stop("game-menu", 700, Do(Nav.Options)),
            new Stop("video-menu", 700, () => { shell.Send(Nav.Back); shell.ClipMenu(A); }),
            new Stop("music-menu", 700, () => { shell.Send(Nav.Back); shell.MusicMenu(A); }),
            new Stop("rename", 700, () => { shell.Send(Nav.Back); shell.EditName(); }),
            new Stop("profile-menu", 700, () => { shell.Send(Nav.Back); shell.ProfileMenu(); }),
            new Stop("achievements", 3000, () => { shell.Send(Nav.Back); shell.Go("Games"); Game g = shell.VisibleGames().FirstOrDefault(x => Achievements.Known(x) != null); shell.OpenAchievements(g ?? A); }),
            new Stop("achievements-locked", 900, Do(Nav.NextTab, Nav.NextTab)),
            new Stop("main-menu", 700, () => { shell.Go("Games"); shell.MainMenu(); }),
            new Stop("power", 700, () => { shell.Send(Nav.Back); shell.PowerMenu(); }),
            new Stop("question", 700, () => { shell.Send(Nav.Back); shell.ShowModal(new Ask(shell, Lang.F("Close {0}?", A.Title), Lang.T("Anything you haven't saved in the game will be lost."), Lang.T("Close game"), () => { }, Lang.T("Keep playing"))); shell.Toast(Lang.F("You played {0} for {1}", A.Title, Lang.PlayTime(7500))); shell.Toast(Lang.F("{0} added to favorites", A.Title)); }),
            new Stop("settings-profile", 700, () => { shell.Send(Nav.Back); shell.OpenSettings(); }),
            new Stop("settings-look", 500, Do(Nav.Down)),
            new Stop("settings-background", 500, Do(Nav.Down)),
            new Stop("settings-sound", 500, Do(Nav.Down)),
            new Stop("settings-controls", 500, Do(Nav.Down)),
            new Stop("settings-library", 500, Do(Nav.Down)),
            new Stop("settings-emulators", 500, Do(Nav.Down)),
            new Stop("settings-system", 500, Do(Nav.Down)),
            new Stop("settings-credits", 500, Do(Nav.Down))
        };

        static void Walk(int n)
        {
            if (n == Stops.Length) { ArabicKeys(); return; }
            Stops[n].Do();
            Ui.After(Stops[n].Wait, () =>
            {
                Shot("ar-" + (n + 1).ToString("00") + "-" + Stops[n].Name);
                Look(Stops[n].Name);
                Walk(n + 1);
            });
        }

        static IEnumerable<DependencyObject> Everything(DependencyObject o)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                DependencyObject k = VisualTreeHelper.GetChild(o, i);
                UIElement u = k as UIElement;
                if (u != null && !u.IsVisible) continue;
                yield return k;
                foreach (DependencyObject x in Everything(k)) yield return x;
            }
        }

        static double Across(FrameworkElement e, double x) { return e.TranslatePoint(new Point(x, 0), shell).X; }

        /// <summary>Pictures and symbols must not be mirrored. Notes what is in Latin letters or does not fit.</summary>
        static void Look(string page)
        {
            foreach (DependencyObject o in Everything(shell))
            {
                FrameworkElement e = o as FrameworkElement;
                if (e == null || e.ActualWidth < 1) continue;
                Border b = o as Border;
                if (o is Image || o is System.Windows.Shapes.Path || (b != null && b.Background is ImageBrush))
                {
                    pictures++;
                    if (Across(e, 10) < Across(e, 0)) Check(page + ": mirrored " + o.GetType().Name, false);
                }
                TextBlock t = o as TextBlock;
                if (t == null || string.IsNullOrEmpty(t.Text)) continue;
                if (Regex.IsMatch(t.Text, "[A-Za-z]{2}")) latin.Add(page + ": " + (t.Text.Length > 70 ? t.Text.Substring(0, 70) : t.Text));
                if (t.TextWrapping != TextWrapping.NoWrap || t.TextTrimming == TextTrimming.None) continue;
                TextBlock whole = new TextBlock { Text = t.Text, FontSize = t.FontSize, FontFamily = t.FontFamily, FontWeight = t.FontWeight, FlowDirection = t.FlowDirection };
                whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (whole.DesiredSize.Width > t.ActualWidth + t.Margin.Left + 2 && t.Inlines.Count < 2) cut.Add(page + ": " + t.Text);
            }
        }

        static void ArabicKeys()
        {
            shell.Go("Games");
            shell.Send(Nav.First);
            Ui.After(900, () =>
            {
                List<Card> c = shell.Home.GameCards.ToList();
                List<Game> two = c.Take(2).Select(x => x.Game).ToList();
                Check("the second game is left of the first", Across(c[1], 0) < Across(c[0], 0));
                Tap(Key.Left);
                Check("left arrow goes to it", two[1] != null && shell.Focused == two[1]);
                Tap(Key.Right);
                Check("right arrow goes back", two[0] != null && shell.Focused == two[0]);
                Check("the pad's shoulder buttons are turned, Tab is not", shell.Turned(Nav.NextTab, true) == Nav.PrevTab && shell.Turned(Nav.NextTab, false) == Nav.NextTab && shell.Turned(Nav.Up, true) == Nav.Up);
                shell.Go("Search");
                Check("on the letters, left stays left", shell.Turned(Nav.Left, true) == Nav.Left);
                shell.SetDevice(PadKind.Xbox);
                shell.Send(Nav.NextTab);
                shell.Send(Nav.Accept);
                Ui.After(700, () =>
                {
                    Shot("ar-40-letters");
                    Look("letters");
                    Check("the pad types an Arabic letter", Everything(shell).OfType<TextBlock>().Any(t => t.Text == "\u0636|"));
                    shell.Send(Nav.Back);
                    shell.Send(Nav.Back);
                    Game g = A;
                    string old = g.Title;
                    g.Title = "\u0643\u0631\u0629 \u0627\u0644\u0642\u062F\u0645";
                    shell.OpenLibrary(true, "");
                    shell.SendText("\u0627\u0644\u0642\u062F\u0645");
                    Check("Arabic search finds an Arabic title", shell.Focused == g);
                    g.Title = old;
                    shell.Send(Nav.Back);
                    shell.Send(Nav.Back);
                    Turn();
                });
            });
        }

        /// <summary>Changes the language the way a user does, there and back.</summary>
        static void Turn()
        {
            shell.Go("Games");
            shell.Push(new SettingsScreen(shell, "Look", 0));
            NextInList();
            Ui.After(900, () =>
            {
                Shot("ar-50-english");
                FrameworkElement root = (FrameworkElement)shell.Content;
                Check("switched to English at once", !Lang.Rtl && root.FlowDirection == FlowDirection.LeftToRight && shell.Front is SettingsScreen && Everything(shell).OfType<TextBlock>().Any(t => t.Text == "Language"));
                Check("no Arabic left but the hint", !Everything(shell).OfType<TextBlock>().Any(t => t.Text.Any(Lang.IsArabic)));
                Check("saved", File.ReadAllText(Paths.Settings).Contains("\"Language\":\"English\""));
                shell.Push(new SettingsScreen(shell, "Credits"));
                Ui.After(700, () => { Credits(); shell.Send(Nav.Back); Ui.After(500, () => TurnBack(root)); });
            });
        }

        static void Credits()
        {
            Shot("ar-52-credits-english");
            string all = string.Join("|", Everything(shell).OfType<TextBlock>().Select(t => t.Text));
            int a = all.IndexOf("Crusher9games"), b = all.IndexOf("Playnite"), c = all.IndexOf("Aniki ReMake");
            Check("credits, in the right order", a >= 0 && b > a && c > b);
        }

        static void TurnBack(FrameworkElement root)
        {
                NextInList();
                Ui.After(900, () =>
                {
                    Shot("ar-51-back");
                    Check("and to Arabic again, still on the same row", Lang.Rtl && root.FlowDirection == FlowDirection.RightToLeft && shell.Front is SettingsScreen && File.ReadAllText(Paths.Settings).Contains("\"Language\":\"Arabic\""));
                    shell.Send(Nav.Back);
                    shell.Send(Nav.Back);
                    Ui.After(700, () => { Check("home is there", shell.Front is HomeScreen && shell.Front == shell.Home && shell.Focused != null); shell.Close(); });
                });
        }
    }
}
