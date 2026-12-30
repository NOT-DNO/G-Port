using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using St = GStudio;

namespace GVault
{
    /// <summary>All pages of a theme from the Studio, from the hub to the settings. It lies on the home screen, which stays empty meanwhile.</summary>
    class StudioScreen : View
    {
        readonly St.Player player = new St.Player();
        readonly LiveWorld world;
        /// <summary>Between the menu and the figure in the picture, not on her.</summary>
        internal readonly TextBlock note = new TextBlock { FontSize = 30, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Width = 720, Margin = new Thickness(370, 0, 0, 0), IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        St.Theme theme;
        string last = "Games", from = "Games"; // the page now, and the one the settings were opened from
        int keys;
        bool opening, back;

        public St.Player Player { get { return player; } }
        public LiveWorld World { get { return world; } }
        public virtual string Place { get { return player.Place; } }
        /// <summary>What the page says when it has nothing to show. For the self-test.</summary>
        public virtual string Note { get { return note.Text; } }

        /// <summary>For a theme with pages of its own: only the data.</summary>
        protected StudioScreen(Shell s, bool own) : base(s) { world = s.World; St.World.Now = world; world.Reload(); }

        public StudioScreen(Shell s, string place = "Games") : base(s)
        {
            world = s.World;
            St.World.Now = world;
            world.Reload();
            world.Came = () => { if (S.IsFront(this)) { player.Fresh(); Say(); } };
            player.HorizontalAlignment = HorizontalAlignment.Center;
            player.VerticalAlignment = VerticalAlignment.Center;
            player.Live = true;
            Children.Add(player);
            Children.Add(note);
            Put(place);
            player.Opened += Opened;
            player.Picked += Follow;
            player.Exit += () => { back = true; if (Place != "Games") player.Open(Place == "Settings" ? from : "Games"); back = false; };
        }

        /// <summary>The theme as it is now: chosen anew, or its file was saved again.</summary>
        public virtual void Put(string place)
        {
            world.Reload(); // some lines of the settings speak of the theme
            theme = S.Made;
            if (theme.Pages.All(p => p.Name != place) || (place == "Settings" && !HasSettings(theme))) place = theme.Pages.Any(p => p.Name == "Games") ? "Games" : theme.Pages[0].Name;
            Background = theme.Paint("Back");
            note.Foreground = theme.Paint("Quiet");
            note.FontFamily = new FontFamily(theme.BodyFont);
            player.Load(theme, place);
            keys = world.Keys;
            last = place;
            from = "Games";
            Say();
        }

        /// <summary>Whether its settings page has the parts and the lines. Without them there would be no way back to another theme, so the launcher's own page is opened.</summary>
        static bool HasSettings(St.Theme t)
        {
            St.Page p = t.Pages.FirstOrDefault(x => x.Name == "Settings");
            return p != null && p.Blocks.Any(b => b.Kind == "Switch" && b.Pinned && !b.Hidden) && p.Blocks.Any(b => b.Kind == "Button" && b.Pinned && !b.Hidden && b.From == "Sections");
        }

        public virtual void Open(string place)
        {
            if (place == "Settings" && !HasSettings(theme)) { S.Push(new SettingsScreen(S)); return; }
            player.Open(place);
        }

        /// <summary>The settings, at a part and one of its lines.</summary>
        public virtual void OpenSettings(string section, string row)
        {
            if (!HasSettings(theme)) { S.Push(new SettingsScreen(S, section, row == null ? -1 : 1)); return; }
            player.Open("Settings");
            int n = world.SectionOf(section);
            player.GoSection(n);
            if (row != null) player.FocusRow(world.RowOf(n, row)); else player.FocusSection();
        }

        public virtual void Pick(Game g)
        {
            Refresh();
            if (g.IsApp) { player.Open("Apps"); return; }
            int i = St.Game.All.FindIndex(x => x.Tag == g);
            if (i < 0) return;
            player.Open("Games");
            player.Pick(i);
        }

        void Opened(string place)
        {
            if (opening) return;
            if (place == "Settings" && !HasSettings(theme))
            {
                opening = true;
                player.Open(last);
                opening = false;
                S.Push(new SettingsScreen(S));
                return;
            }
            if (place == "Settings" && last != place) from = Has(last) && last != "Game page" ? last : "Games";
            last = place;
            if (place == "Hub" || place == "Store") world.Fetch();
            Say();
            Follow();
            if (place == "Search" && S.UsingPad && !back) Keyboard();
        }

        /// <summary>Without a keyboard, one on the screen.</summary>
        void Keyboard() { S.ShowModal(new TextPrompt(S, Lang.T("Search your library"), player.Query, null, t => player.Ask(t.Trim()))); }

        /// <summary>The music goes with the page: a game's own song with the game, the menu's elsewhere, and in the settings whatever plays.</summary>
        void Follow()
        {
            if (!S.IsFront(this)) return;
            Game g = LiveWorld.GameOf(player.Chosen);
            if (Place == "Settings") S.Focus(null);
            else if (Place == "Games" || Place == "Game page") S.Focus(g);
            else S.Focus(Place == "Library" || Place == "Search" ? g : null, true);
        }

        void Say()
        {
            string s = "";
            if (Place == "Hub" && world.List("News").Count == 0) s = world.NewsCame == false ? Net.Why("News could not be loaded") : "Loading...";
            else if (Place == "Store" && world.List("Offers").Count == 0) s = world.OffersCame == false ? Net.Why("The store could not be loaded. Check your connection and try again.") : "Loading...";
            else if ((Place == "Games" || Place == "Library" || Place == "Game page") && St.Game.All.Count == 0) s = "No games here yet. Add one, or add a games folder in Settings.";
            else if (Place == "Apps" && world.List("Apps").Count == 0) s = "No apps here yet. Add a program in Settings, under Library.";
            note.Text = s == "" ? "" : Lang.T(s);
        }

        // ------------------------------------------------------------ what the window asks for

        public override void Shown() { St.World.Now = world; Follow(); }

        public override void Refresh()
        {
            Game was = LiveWorld.GameOf(player.Chosen);
            if (world.Reload())
            {
                player.Now = Math.Max(0, St.Game.All.FindIndex(g => g.Tag == was));
                player.Again();
                Follow();
            }
            else player.Fresh();
            Say();
        }

        public override void Tick()
        {
            player.Clock();
            if (keys != world.Keys) { keys = world.Keys; player.Fresh(true); }
            if (Place == "Settings") player.Fresh(); // "Scanning..." comes and goes by itself
            if (Place == "Hub" || Place == "Store") { world.Fetch(); Say(); }
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Search && Place == "Search") { if (S.UsingPad) Keyboard(); return; }
            if ((n == Nav.Search && !Has("Search")) || (n == Nav.Filter && !Has("Library")) || (n == Nav.Hub && !Has("Hub"))) return;
            player.Press((St.Nav)(int)n);
        }
        bool Has(string place) { return theme.Pages.Any(p => p.Name == place); }

        public override bool TextMode { get { return Place == "Search"; } }
        public override bool OnText(string s)
        {
            if (Place != "Search")
            {
                if (s == "\b" || s == "\0" || s.Trim().Length == 0 || !Has("Search")) return false;
                player.Open("Search");
                if (Place != "Search") return false;
            }
            world.Sound("Letter");
            if (s == "\0") player.Ask(""); else player.Type(s);
            return true;
        }
        public override void OnWheel(int d) { player.Wheel(d); }
    }

    /// <summary>The list of keys and buttons, over the page.</summary>
    class KeysCard : View
    {
        public KeysCard(Shell s) : base(s)
        {
            Background = Ui.Veil;
            Ui.OnClick(this, () => S.CloseModal(this));
            StackPanel p = new StackPanel();
            p.Children.Add(new TextBlock { Text = Lang.T("Keys and buttons"), FontSize = 34, FontFamily = Ui.Semi, Foreground = Ui.White, Margin = new Thickness(24, 0, 0, 18) });
            p.Children.Add(new ControlsTable(s.LastInput));
            Children.Add(new Border { Child = p, Background = Ui.Plate, BorderBrush = Ui.Line, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(18), Padding = new Thickness(40, 32, 40, 36), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        }
        public override void OnNav(Nav n) { if (n == Nav.Back || n == Nav.Accept) { S.Audio.Play(Sfx.Back); S.CloseModal(this); } }
        public override Hint[] Hints { get { return new[] { new Hint(Nav.Back, Lang.T("Close")) }; } }
    }

    /// <summary>The part of the window that belongs to the themes from the Studio.</summary>
    public partial class Shell
    {
        internal void StudioPick(Game g) { Studio().Pick(g); }
        LiveWorld world;
        internal LiveWorld World { get { return world ?? (world = new LiveWorld(this)); } }
        /// <summary>The chosen theme if it comes from the Studio, or null.</summary>
        public St.Theme Made { get { return StudioThemes.Get(Settings); } }
        /// <summary>How much larger or smaller than 1920 x 1080 the pages are seen.</summary>
        public double Zoom { get { ScaleTransform s = root.LayoutTransform as ScaleTransform; return s == null ? 1 : s.ScaleX; } }

        /// <summary>The first page of the chosen theme.</summary>
        StudioScreen NewStudio() { return new StudioScreen(this); }

        /// <summary>The page of the theme, brought to the front.</summary>
        internal StudioScreen Studio()
        {
            StudioScreen s = stack[stack.Count - 1] as StudioScreen;
            if (s != null) return s;
            ClearStack();
            Push(s = NewStudio());
            return s;
        }

        /// <summary>A theme was chosen in the settings: the same line of the settings of the new one.</summary>
        internal void AfterTheme()
        {
            StudioScreen s = stack[stack.Count - 1] as StudioScreen;
            if (Made == null)
            {
                if (s != null) { ClearStack(); GStudio.Pics.Forget(); Home.Refresh(); Push(new SettingsScreen(this, "Background", 0)); }
                return;
            }

            if (s == null) { ClearStack(); Home.Refresh(); s = NewStudio(); Push(s); } else s.Put("Settings");

            s.OpenSettings("Background", "Theme");
        }

        /// <summary>All themes in a list, over the page.</summary>
        /// <param name="to">Goes that many themes further.</param>
        internal void PickTheme(Action<int> to)
        {
            int now = Array.IndexOf(Theme.Looks, Theme.LookOf(Settings.Theme));
            List<MenuItemDef> all = new List<MenuItemDef>();
            for (int i = 0; i < Theme.Looks.Length; i++)
            {
                int n = i;
                all.Add(new MenuItemDef(i == now ? Glyph.Check : Glyph.Paint, Lang.T(Theme.Looks[i]), () =>
                {
                    if (n != now) to(n - now);
                }));
            }
            Listed(Lang.T("Theme"), all, now);
        }

        void Listed(string title, List<MenuItemDef> all, int now)
        {
            Sheet list = new Sheet(this, title, null, all, Math.Max(0, now));
            if (Made == null) ThemeList.Dress(list, Theme.LookOf(Settings.Theme));
            ShowModal(list);
        }

        /// <summary>One of several, in the same list as the themes. The one that is on now has a tick.</summary>
        /// <param name="now">Which that is, or -1.</param>
        /// <param name="dots">The colour of each, or null.</param>
        internal void PickOne(string title, IList<string> words, int now, Color[] dots, Action<int> to)
        {
            List<MenuItemDef> all = new List<MenuItemDef>();
            for (int i = 0; i < words.Count; i++)
            {
                int n = i;
                all.Add(new MenuItemDef(i == now && dots == null ? Glyph.Check : "", words[i], () => { if (n != now) to(n); }) { Dot = dots == null ? (Color?)null : dots[i], Value = i == now && dots != null ? "\u2713" : null });
            }
            Listed(title, all, now);
        }

    }
}