using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using St = GStudio;

namespace GVault
{
    /// <summary>"--launch night", "nightarabic": the pages of Shizuka Night with the real library. "nightswitch": to every other theme and back. No game is ever started.</summary>
    static partial class SelfTest
    {
        static StudioScreen Now { get { return shell.Front as StudioScreen; } }
        static readonly string[] Eight = { "Hub", "Library", "Store", "Apps", "Search", "Settings" };

        static volatile int loudest;

        static int RunNight(LibraryStore store, string mode)
        {
            store.Load();
            Settings o = store.Settings;
            o.Language = mode.EndsWith("arabic") ? "Arabic" : "English";
            o.TileSize = "Medium";
            o.SetUp = true;
            o.Theme = StudioThemes.Night;
            Lang.Use(o.Language);
            store.History.Add(new Play { Id = store.Games[0].Id, At = Clock.Now - 3600, Seconds = 9000 });
            Check("its files are there", StudioThemes.There && Theme.Looks.Contains(StudioThemes.Night) && StudioThemes.Sounds().Count == 13);
            Application app = Program.NewApp();
            app.DispatcherUnhandledException += (s, e) => { Check("no UI exception: " + e.Exception, false); e.Handled = true; shell.Close(); };
            shell = new Shell(store, true) { WindowStyle = WindowStyle.None, Width = 1920, Height = 1080, Left = -6000, Top = 0, ShowInTaskbar = false, ShowActivated = false };
            Shell.NotStarted = new List<Game>();
            shell.Loaded += delegate { shell.Send(Nav.Accept); shell.Audio.SetVolumes(5, 0, 0); shell.Audio.Ear = b => { foreach (short v in b) loudest = Math.Max(loudest, Math.Abs((int)v)); }; Ui.After(2500, () =>
            {
                Check("its own pages", shell.Made != null && shell.Front is StudioScreen);
                Check("its own song plays: " + shell.Audio.List.Now + ", loudest " + loudest, shell.Audio.List.Now == "Lantern Road" && loudest > 100);
                Sfx usual;
                Check("its own effects", StudioThemes.Sounds().All(s => (Enum.TryParse(s.Key, out usual) ? shell.Audio.Effect(usual) : shell.Audio.Extra(s.Key)).SequenceEqual(AudioEngine.Wave(s.Value))));
                if (mode == "nightswitch") NightSwitch(); else StudioPages();
            }); };
            app.Run(shell);
            if (Lang.Rtl) Check("every text was translated" + string.Concat(Lang.Missing.Concat(LiveWorld.Missing).Select(z => "\n      " + z)), Lang.Missing.Count + LiveWorld.Missing.Count == 0);
            return Finish();
        }

        static void StudioPages()
        {
            StudioScreen s = Now;
            Check("the theme is on", s != null && s.Place == "Games" && shell.Made != null);
            List<Game> real = shell.VisibleGames().Where(g => !g.IsApp).ToList(), apps = shell.VisibleGames().Where(g => g.IsApp).ToList();
            Check("all real games, " + real.Count, St.Game.All.Count == real.Count && real.All(g => St.Game.All.Any(x => x.Tag == g)));
            Check("all real apps, " + apps.Count, s.World.List("Apps").Count == apps.Count && apps.Count > 0);
            Check("the music follows the game", shell.Focused == LiveWorld.GameOf(s.Player.Chosen));
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            then(200, () => { Screen("Games"); shell.Send(Nav.Accept); });
            then(900, () => { Check("Enter opens the game, or plays it where Play has the focus", s.Place == "Game page" || (Shell.NotStarted.Count == 1 && Shell.NotStarted[0] == LiveWorld.GameOf(s.Player.Chosen))); shell.Go("Games"); s.Player.Open("Game page"); });
            then(1300, () =>
            {
                Screen("Game page");
                Game g = shell.Focused; bool was = g.Favorite;
                s.Player.Do("Like", null); Check("the heart is the real favorite", g.Favorite != was); s.Player.Do("Like", null); Check("and back", g.Favorite == was);
                Check("a heart button is on Games and on the game page", new[] { "Games", "Game page" }.All(x => shell.Made.Pages.First(y => y.Name == x).Blocks.Any(b => b.Go == "Like" && b.Style == "EB51")));
                int before = Shell.NotStarted.Count;
                shell.Send(Nav.Play); Check("Space would start this game", Shell.NotStarted.Count == before + 1 && Shell.NotStarted.Last() == g);
                shell.Send(Nav.Options); Check("F2 opens the real menu", shell.Front is Sheet);
            });
            then(500, () => { Screen("menu"); shell.Send(Nav.Back); shell.Send(Nav.Back); });
            foreach (string p in Eight)
            {
                string place = p;
                then(100, () => { if (place == "Settings") shell.OpenSettings(); else shell.Go(place); });
                then(place == "Hub" || place == "Store" ? 3200 : 1200, () => { Check(place + " is open", s.Place == place); Screen(place); });
            }
            then(50, () =>
            {
                report.AppendLine("note  news " + s.World.List("News").Count + ", with picture " + s.World.List("News").Count(x => x.HeroFile != null) + "; offers " + s.World.List("Offers").Count + ", with picture " + s.World.List("Offers").Count(x => x.HeroFile != null) + ", with cover " + s.World.List("Offers").Count(x => x.CoverFile != null));
                Check("real news", s.World.List("News").Count > 3);
                Check("real offers with a price", s.World.List("Offers").Count > 3 && s.World.List("Offers").All(o => o.Now.Length > 0));
                Settings o1 = shell.Settings; bool clock = o1.Clock24;
                int look = s.World.SectionOf("Look");
                St.Row r = s.World.Rows(look).First(x => x.Name == Lang.T("24-hour clock"));
                r.Change(0); Check("a switch is the real setting", o1.Clock24 != clock && File.ReadAllText(Paths.Settings).Contains("\"Clock24\":" + (clock ? "false" : "true"))); r.Change(0);
                int sound = s.World.SectionOf("Sound");
                St.Row v = s.World.Rows(sound).First(x => x.Level != null); int level = v.Level();
                v.Change(level < 10 ? 1 : -1); Check("a level is the real setting", v.Level() != level && v.Level() == o1.GameMusicVolume); v.Change(level < 10 ? -1 : 1);
                shell.OpenControls();
                Check("F1 opens the controls", s.Place == "Settings" && s.Player.Section == s.World.SectionOf("Controls"));
                shell.Send(Nav.Accept); shell.Send(Nav.Down); shell.Send(Nav.Accept);
                Check("the key changer", shell.Front is KeyChanger); shell.CloseModal(shell.Front); shell.Send(Nav.Down); shell.Send(Nav.Accept); Check("the list of keys", shell.Front is KeysCard);
            });
            then(500, () => { Screen("keys"); shell.Send(Nav.Back); shell.SetDevice(PadKind.Xbox); shell.Send(Nav.Back); shell.Send(Nav.Back); });
            then(900, () => { Check("Back goes to the page from before: " + s.Place, s.Place != "Settings"); Screen("Back-pad"); shell.Go("Games"); shell.SetDevice(PadKind.Keyboard); shell.SendText("s"); shell.SendText("l"); shell.SendText("e"); });
            then(900, () =>
            {
                Check("typing searches", s.Place == "Search" && s.Player.Query == "sle" && shell.Focused != null && shell.Focused.Title.StartsWith("Sleep")); Screen("Search-sle");
                Check("Tab leaves the search", shell.Press(Key.Tab, ModifierKeys.None, false) && s.Place != "Search");
                shell.Go("Games");
                Game missing = new Game { Id = "gone", Title = "Not there", Source = Scanner.Manual, Platform = "PC", Launch = "exe", Target = Path.Combine(dir, "nothing.exe"), Installed = true, LastPlayed = Clock.Now + 10 };
                shell.Store.Games.Add(missing); shell.RefreshAll();
                Check("a new game is there at once, the chosen one stays", St.Game.All.Any(x => x.Tag == missing) && LiveWorld.GameOf(s.Player.Chosen) != missing);
                shell.Home.Reveal(missing);
                Check("a game can be shown from outside", shell.Focused == missing);
                shell.Send(Nav.Play);
                Check("Play would start it", Shell.NotStarted.Last() == missing);
            });
            then(500, () => { Screen("a-new-game"); shell.Store.Games.RemoveAll(g => g.Id == "gone"); shell.RefreshAll(); Check("and gone again", St.Game.All.Count == real.Count); shell.Go("Games"); shell.Send(Nav.First); });
            if (StudioThemes.Is(shell.Settings.Theme))
            {
                Func<St.View> heart = () => s.Player.Hearts().First();
                then(600, () => shell.Go("Games")); then(900, () => s.Player.FocusOn(heart())); then(500, () => { Check("the heart has the focus", s.Player.Focused == heart()); Screen("heart-1-off"); shell.Send(Nav.Accept); });
                then(700, () => { Check("Enter makes it a favorite", shell.Focused.Favorite); Screen("heart-2-on"); shell.Send(Nav.Accept); }); then(700, () => { Screen("heart-3-off-again"); shell.Send(Nav.Left); }); then(500, () => { Screen("heart-4-left"); s.OpenSettings("Look", null); });
                then(900, () => { Check("no color in her settings", s.World.Rows(s.World.SectionOf("Look")).All(r => r.Name != Lang.T("Color")) && s.World.Rows(s.World.SectionOf("Look")).Count == 3); Screen("look"); shell.ShowModal(new PickLogo(shell)); });
                then(900, () => { Screen("logo-1"); shell.Send(Nav.Right); shell.Send(Nav.Down); }); then(600, () => { Screen("logo-2"); shell.CloseModal(shell.Front); });
            }
            then(300, () => shell.Go("Games"));
            int d = 0;
            then(600, () => Pace("games, 24 calm moves", 24, 230, () => s.Player.Pick(s.Player.Now + (d++ % 16 < 8 ? 1 : -1)), () =>
            {
                report.AppendLine("note  pictures kept: " + St.Pics.Held / 1048576 + " MB");
                Check("pictures stay in their room", St.Pics.Held <= St.Pics.Room);
                shell.Close();
            }));
            InTurn(0, steps.ToArray());
        }

        /// <summary>To every other theme and back, by the line of the settings.</summary>
        static void NightSwitch()
        {
            List<object> steps = new List<object>();
            Action<int, Action> then = (ms, a) => { steps.Add(ms); steps.Add(a); };
            Settings o = shell.Settings;
            int home = Array.IndexOf(Theme.Looks, StudioThemes.Night);
            foreach (string l in Theme.Looks.Where(x => x != StudioThemes.Night))
            {
                string look = l; int at = Array.IndexOf(Theme.Looks, look);
                then(200, () => shell.OpenSettings());
                then(500, () => { Now.OpenSettings("Background", "Theme"); St.Row r = Now.World.Rows(Now.World.SectionOf("Background"))[0]; Check("the theme is the first line of Background", r.Name == Lang.T("Theme")); r.Change(0); });
                then(500, () => { Check("a list of all themes", shell.Front is Sheet && ((Sheet)shell.Front).Items.Count == Theme.Looks.Length); if (at == 0) Screen("p-themes"); shell.CloseModal(shell.Front); Now.World.Rows(Now.World.SectionOf("Background"))[0].Change(at - home); });
                then(1300, () => { Check(look + ": its own settings", o.Theme == look && shell.Front is SettingsScreen && shell.Made == null && shell.Audio.Extra("Welcome") == null); Screen("p-settings-" + look); shell.ShowModal(new PickLogo(shell)); });
                then(500, () => { shell.CloseModal(shell.Front); shell.Go("Games"); });
                then(1200, () => { Check(look + ": its own home is whole", shell.Front == shell.Home && shell.Home.IsVisible); Screen("p-home-" + look); shell.Push(new SettingsScreen(shell, "Background", 0)); });
                then(500, () => ((SettingsScreen)shell.Front).Every.First(p => p.Key == "Background").Value[0].Change(home - at));
                then(1500, () => { Check(look + " to Shizuka Night", shell.Made != null && Now != null && Now.Place == "Settings" && o.Theme == StudioThemes.Night && shell.Audio.Extra("Welcome") != null); });
                then(200, () => shell.Go("Games"));
                then(900, () => Check("its games", Now != null && Now.Place == "Games"));
            }
            foreach (string gone in new[] { "Worlds", "Orbit", "Deck", "Shizuka", "C.C. Green Ribbons" })
            {
                string was = gone;
                then(200, () => { o.Theme = was; shell.ApplyTheme(); shell.Go("Games"); });
                then(1200, () => Check(was + " of older versions becomes Classic", Theme.Get(o).Name == "Classic" && shell.Made == null && shell.Front == shell.Home));
                then(100, () => { o.Theme = StudioThemes.Night; shell.ApplyTheme(); shell.Go("Games"); });
                then(1200, () => Check("and back again", shell.Made != null && Now != null));
            }
            then(200, () => shell.Close());
            InTurn(0, steps.ToArray());
        }
    }
}