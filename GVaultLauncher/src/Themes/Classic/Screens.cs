using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GVault
{
    /// <summary>Logo or title, facts, description and the action buttons for one game.</summary>
    public class GamePanel : StackPanel
    {
        readonly Shell S;
        readonly Image logo = new Image();
        readonly TextBlock title, facts, about;
        readonly Pill play, close, heart, trophy, more;
        readonly StatsRow stats;
        readonly List<Pill> buttons = new List<Pill>();
        int index = -1, ticket;
        public Game Game { get; private set; }

        public GamePanel(Shell s)
        {
            S = s;
            Ui.At(this, HorizontalAlignment.Left, VerticalAlignment.Bottom, 96, 0, 0, 118);
            Width = 980;
            logo.MaxHeight = 190;
            logo.MaxWidth = 560;
            logo.Stretch = Stretch.Uniform;
            logo.HorizontalAlignment = HorizontalAlignment.Left;
            logo.Margin = new Thickness(0, 0, 0, 22);
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            title = Ui.Text("", 66, Ui.White, Ui.Light);
            title.TextWrapping = TextWrapping.Wrap;
            title.MaxHeight = 184;
            title.Margin = new Thickness(-3, 0, 0, 12);
            facts = Ui.Text("", 23, Ui.Soft, Ui.Semi);
            about = Ui.Text("", 23, Ui.Soft, Ui.Normal);
            about.TextWrapping = TextWrapping.Wrap;
            about.MaxHeight = 98;
            about.MaxWidth = 860;
            about.LineHeight = 32;
            about.HorizontalAlignment = HorizontalAlignment.Left;
            about.Margin = new Thickness(0, 14, 0, 0);
            play = new Pill(Glyph.Play, Lang.T("Play"), () => S.Launch(Game)) { Strong = true, MinWidth = 250 };
            close = new Pill(Glyph.Close, Lang.T("Close game"), () => S.AskCloseGame());
            heart = new Pill(Glyph.Heart, null, () => S.ToggleFavorite(Game));
            more = new Pill(Glyph.More, null, () => S.GameMenu(Game));
            trophy = new Pill(null, null, () => S.OpenAchievements(Game)) { Art = Cup.Draw(27, Ui.White) };
            stats = new StatsRow(s) { Margin = new Thickness(2, 30, 0, 0), Found = yes => trophy.Visibility = yes ? Visibility.Visible : Visibility.Collapsed };
            StackPanel row = Ui.Row(play, close, heart, trophy, more);
            row.Margin = new Thickness(0, 34, 0, 0);
            foreach (Pill p in new[] { play, close, heart, trophy, more })
            {
                Pill me = p;
                p.Margin = new Thickness(0, 0, 16, 0);
                p.Hover = () => { if (HoverFocus != null) HoverFocus(); Focus(Visible().IndexOf(me)); };
            }
            buttons.AddRange(new[] { play, close, heart, trophy, more });
            foreach (UIElement e in new UIElement[] { logo, title, facts, about, row, stats }) Children.Add(e);
        }

        public Action HoverFocus;
        List<Pill> Visible() { return buttons.Where(b => b.Visibility == Visibility.Visible).ToList(); }

        public void Show(Game g, bool animate)
        {
            Game = g;
            Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            if (g == null) return;
            int mine = ++ticket;
            bool running = S.IsRunning(g);
            title.Text = Lang.Name(g.Title);
            title.Visibility = Visibility.Visible;
            logo.Visibility = Visibility.Collapsed;
            if (!string.IsNullOrEmpty(g.Logo) && System.IO.File.Exists(g.Logo) && !g.TitleEdited)
                Images.Load(g.Logo, 640, b =>
                {
                    if (mine != ticket || b == null) return;
                    logo.Source = b;
                    logo.Visibility = Visibility.Visible;
                    title.Visibility = Visibility.Collapsed;
                });
            stats.Show(g);
            facts.Text = Lang.Name(g.Developer ?? "");
            facts.Visibility = string.IsNullOrEmpty(g.Developer) ? Visibility.Collapsed : Visibility.Visible;
            about.Text = Lang.Name(g.Description ?? "");
            Ui.Quote(about);
            Ui.Quote(title);
            about.Visibility = string.IsNullOrEmpty(g.Description) ? Visibility.Collapsed : Visibility.Visible;
            play.Caption = running ? Lang.T("Resume") : g.IsApp ? Lang.T("Open") : Lang.T("Play");
            close.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart;
            if (animate) { BeginAnimation(OpacityProperty, null); Opacity = 0; Ui.To(this, OpacityProperty, 1, 320, 60, null); }
            if (index >= 0) Focus(index);
        }

        /// <summary>-1 clears focus.</summary>
        public void Focus(int i)
        {
            List<Pill> v = Visible();
            index = i < 0 ? -1 : Math.Min(i, v.Count - 1);
            foreach (Pill p in buttons) p.HasFocus = index >= 0 && v[index] == p;
        }

        public void OnNav(Nav n)
        {
            List<Pill> v = Visible();
            if (n == Nav.Accept && index >= 0) { v[index].Click(); return; }
            int to = index + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (to < 0 || to >= v.Count || to == index) return;
            S.Audio.Play(Sfx.Move);
            Focus(to);
        }
    }

    /// <summary>One game's own page, opened from the library.</summary>
    public class GameScreen : View
    {
        readonly GamePanel panel;
        readonly SkyGame sky; // in place of the panel, in the Sky theme
        readonly HorizonGame dusk; // and in the Horizon theme
        readonly BoardGame tiles; // and in Tiles and Still water
        public TileGame Tiles { get { return tiles as TileGame; } }
        internal WaterGame Water { get { return tiles as WaterGame; } }
        public Game Game { get { return tiles != null ? tiles.Game : dusk != null ? dusk.Game : sky != null ? sky.Game : panel.Game; } }
        public GameScreen(Shell s, Game g) : base(s)
        {
            Background = Ui.Clear;
            if (s.Airy) { Children.Add(sky = new SkyGame(s, g)); return; }
            if (s.Horizon) { Children.Add(dusk = new HorizonGame(s, g)); return; }
            if (s.Tiled || s.Calm) { Children.Add(tiles = s.Calm ? (BoardGame)new WaterGame(s, g) : new TileGame(s, g)); return; }
            panel = new GamePanel(s);
            Children.Add(panel);
            panel.Show(g, true);
            panel.Focus(0);
        }
        public override bool Paints { get { return sky != null || dusk != null || tiles != null; } }
        public override void Shown() { S.Focus(Game); if (tiles != null) tiles.Shown(); if (dusk != null) S.Evening.Show(Shell.PictureOf(Game), Vista.Game); if (sky != null) S.Painting.Show(Shell.PictureOf(Game), Canvass.Game); }
        public override void Tick() { if (dusk != null) dusk.Tick(); if (tiles != null) tiles.Tick(); }
        public override void Refresh()
        {
            if (tiles != null) { tiles.Show(); if (S.IsFront(this)) tiles.Shown(); return; }
            if (dusk != null) { dusk.Show(); if (S.IsFront(this)) S.Evening.Show(Shell.PictureOf(Game), Vista.Game); return; }
            if (sky != null) { sky.Show(); if (S.IsFront(this)) S.Painting.Show(Shell.PictureOf(Game), Canvass.Game); return; }
            panel.Show(Game, false);
        }
        public override void OnWheel(int d) { }
        public override void OnNav(Nav n)
        {
            if (n == Nav.Back) S.GoBack();
            else if (n == Nav.Options) S.GameMenu(Game);
            else if (n == Nav.Play) S.Launch(Game);
            else if (sky != null) sky.OnNav(n);
            else if (dusk != null) dusk.OnNav(n);
            else if (tiles != null) tiles.OnNav(n);
            else panel.OnNav(n);
        }
        public override Hint[] Hints { get { return new[] { new Hint(Nav.Play, S.IsRunning(Game) ? Lang.T("Resume") : Game.IsApp && (dusk != null || tiles != null) ? Lang.T("Open") : Lang.T("Play")), new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Back, Lang.T("Back")) }; } }
        /// <summary>For the self-test.</summary>
        public HorizonGame Dusk { get { return dusk; } }
    }

    /// <summary>Grid of everything. Only the cards on screen exist, so large libraries stay smooth.</summary>
    public class LibraryScreen : View
    {
        int Columns = 7, fit = 2; // fit: how many rows are whole in sight
        string cut; // the size all this is for
        const int Rows = 4;
        double CardW = 222, CardH = 333, GapX = 29, GapY = 30; const double GridTop = 236;
        internal static readonly string[] Sorts = { "Recent", "Name", "Most played", "Newest" };

        readonly Canvas canvas = new Canvas();
        readonly TranslateTransform offset = new TranslateTransform();
        readonly Dictionary<int, Card> live = new Dictionary<int, Card>();
        readonly Stack<Card> spare = new Stack<Card>();
        readonly StackPanel chips = Ui.Row();
        readonly TranslateTransform chipSlide = new TranslateTransform();
        readonly List<Pill> chipList = new List<Pill>();
        readonly TextBlock heading, detail, empty;
        readonly Pill sort, find;
        List<Game> games = new List<Game>();
        List<string> filters = new List<string>();
        string filter = "All", search = "";
        int index, firstRow, zone = 1, headIndex; // zones: 0 header buttons, 1 grid

        public LibraryScreen(Shell s) : base(s)
        {
            Background = Ui.Solid(150, 4, 6, 12);
            heading = Ui.Text(Lang.T("Library"), 46, Ui.White, Ui.Light);
            Children.Add(Ui.At(heading, HorizontalAlignment.Left, VerticalAlignment.Top, 96, 38, 0, 0));
            sort = new Pill(Glyph.Sort, "", NextSort) { Height = 60 };
            find = new Pill(Glyph.Search, Lang.T("Search"), () => Search("")) { Height = 60, Margin = new Thickness(14, 0, 0, 0) };
            sort.Hover = () => { headIndex = 0; Zone(0); };
            find.Hover = () => { headIndex = 1; Zone(0); };
            Children.Add(Ui.At(Ui.Row(sort, find), HorizontalAlignment.Right, VerticalAlignment.Top, 0, 38, 96, 0));

            chips.RenderTransform = chipSlide;
            Children.Add(new Border { ClipToBounds = true, Height = 60, Margin = new Thickness(96, 130, 96, 0), VerticalAlignment = VerticalAlignment.Top, Child = chips });

            canvas.RenderTransform = offset;
            canvas.HorizontalAlignment = HorizontalAlignment.Left;
            canvas.VerticalAlignment = VerticalAlignment.Top;
            Grid window = new Grid { ClipToBounds = true, Margin = new Thickness(76, GridTop - 24, 60, 110) };
            canvas.Margin = new Thickness(20, 24, 0, 0);
            window.Children.Add(canvas);
            Children.Add(window);
            empty = Ui.Text("", 28, Ui.Soft, Ui.Normal);
            Children.Add(Ui.At(empty, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
            detail = Ui.Text("", 24, Ui.White, Ui.Semi);
            detail.MaxWidth = 1000;
            Children.Add(Ui.At(detail, HorizontalAlignment.Left, VerticalAlignment.Bottom, 96, 0, 0, 42));
            Refresh();
        }

        /// <summary>Everything measured for the size chosen in the settings.</summary>
        void Cut()
        {
            if (cut == S.Settings.TileSize) return;
            cut = S.Settings.TileSize;
            Func<double, double, double, double> z = (a, b, c) => HomeScreen.Sized(S.Settings, a, b, c);
            firstRow = 0;
            canvas.Children.Clear();
            live.Clear();
            spare.Clear();
            Columns = (int)z(9, 7, 6);
            fit = (int)z(2, 2, 1);
            CardW = z(170, 222, 263);
            CardH = z(255, 333, 395);
            GapX = z(24, 29, 29);
            GapY = z(26, 30, 30);
        }

        internal static bool Matches(Game g, string f)
        {
            if (f == "Apps") return g.IsApp;
            if (f == "Hidden") return g.Hidden;
            if (g.IsApp) return false;
            return f == "All" || (f == "Favorites" && g.Favorite) || (g.Platform == "PC" ? g.Source : g.Platform) == f;
        }

        /// <summary>The filters there is something for.</summary>
        internal static List<string> Wanted(List<Game> all, List<Game> hidden)
        {
            List<string> want = new List<string> { "All" };
            if (all.Any(g => g.Favorite && !g.IsApp)) want.Add("Favorites");
            want.AddRange(all.Where(g => !g.IsApp && g.Platform == "PC").Select(g => g.Source).Distinct().OrderBy(x => x));
            want.AddRange(all.Where(g => !g.IsApp && g.Platform != "PC").Select(g => g.Platform).Distinct().OrderBy(x => x));
            if (all.Any(g => g.IsApp)) want.Add("Apps");
            if (hidden.Count > 0) want.Add("Hidden");
            return want;
        }

        /// <summary>What has these letters in its name.</summary>
        internal static IEnumerable<Game> Find(IEnumerable<Game> q, string search)
        {
            string key = Titles.Key(search);
            // The loose key knows Latin letters only.
            if (search.Any(c => c > 0x24F && char.IsLetter(c))) return q.Where(g => g.Title.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
            return key.Length > 0 ? q.Where(g => Titles.Key(g.Title).Contains(key)) : q;
        }

        internal static IEnumerable<Game> Sorted(IEnumerable<Game> q, string sort)
        {
            switch (sort)
            {
                case "Name": return q.OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase);
                case "Most played": return q.OrderByDescending(g => g.TotalSeconds).ThenBy(g => g.Title);
                case "Newest": return q.OrderByDescending(g => g.Added).ThenBy(g => g.Title);
                default: return q.OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title);
            }
        }

        public override void Refresh()
        {
            Cut();
            Game keep = index < games.Count ? games[index] : null;
            List<Game> all = S.VisibleGames().ToList(), hidden = S.HiddenGames().ToList();

            List<string> want = Wanted(all, hidden);
            if (!want.Contains(filter)) filter = "All";
            if (!want.SequenceEqual(filters)) { filters = want; BuildChips(); }
            foreach (Pill p in chipList) p.Strong = false;
            chipList[filters.IndexOf(filter)].Strong = true;

            games = Sorted(Find((filter == "Hidden" ? hidden : all).Where(g => search.Length > 0 && filter == "All" ? true : Matches(g, filter)), search), S.Settings.Sort).ToList();
            sort.Caption = Lang.T(Sorts.Contains(S.Settings.Sort) ? S.Settings.Sort : Sorts[0]);
            find.Caption = search.Length > 0 ? Lang.F("\u201C{0}\u201D", search) : Lang.T("Search");
            heading.Text = Lang.T("Library") + "  \u00B7  " + games.Count;
            empty.Text = games.Count > 0 ? "" : search.Length > 0 ? Lang.F("Nothing matches \u201C{0}\u201D.", search) : Lang.T("No games here yet. Add one, or add a games folder in Settings.");

            int at = keep == null ? -1 : games.IndexOf(keep);
            index = at >= 0 ? at : Math.Max(0, Math.Min(index, games.Count - 1));
            foreach (Card c in live.Values) Recycle(c);
            live.Clear();
            Place(false);
        }

        void Tell()
        {
            Game g = index < games.Count ? games[index] : null;
            detail.Text = g == null ? "" : Lang.Name(g.Title) + (g.IsApp ? "" : "     " + g.PlayTimeText);
            if (S.IsFront(this)) S.Focus(g, true);
        }
        void BuildChips()
        {
            chips.Children.Clear();
            chipList.Clear();
            foreach (string f in filters)
            {
                string name = f;
                Pill p = new Pill(null, Lang.Maybe(f), () => SetFilter(name)) { Tab = true, Height = 54, MinWidth = 90, Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(24, 0, 24, 2) };
                chipList.Add(p);
                chips.Children.Add(p);
            }
        }

        void SetFilter(string f)
        {
            if (f == filter) return;
            filter = f;
            index = 0;
            S.Audio.Play(Sfx.Tab);
            Refresh();
            FrameworkElement chip = chipList[filters.IndexOf(f)];
            chips.UpdateLayout();
            double x = chip.TranslatePoint(new Point(0, 0), chips).X;
            Ui.To(chipSlide, TranslateTransform.XProperty, Math.Min(0, 1250 - x), 220);
        }

        void NextSort()
        {
            S.Settings.Sort = Sorts[(Array.IndexOf(Sorts, S.Settings.Sort) + 1) % Sorts.Length];
            S.Store.SaveSettings();
            S.Audio.Play(Sfx.Tab);
            index = 0;
            if (games.Count > 0) games.RemoveRange(0, games.Count);
            Refresh();
        }

        public void Search(string initial)
        {
            filter = "All"; // a search always covers the whole library
            S.ShowModal(new TextPrompt(S, Lang.T("Search your library"), initial, null, t => { search = t.Trim(); index = 0; Refresh(); }));
        }

        void Recycle(Card c) { c.Visibility = Visibility.Collapsed; c.Focused(false, 1); spare.Push(c); }

        void Place(bool animate)
        {
            int row = index / Columns;
            if (row < firstRow) firstRow = row;
            if (row > firstRow + fit - 1) firstRow = row - fit + 1;
            if (games.Count == 0) firstRow = 0;
            double y = -firstRow * (CardH + GapY);
            if (fit == 1) y = Math.Max(y, Math.Min(0, 716 - ((games.Count + Columns - 1) / Columns * (CardH + GapY) - GapY))); // under the last row there is nothing to see
            if (animate) Ui.To(offset, TranslateTransform.YProperty, y, 230);
            else { offset.BeginAnimation(TranslateTransform.YProperty, null); offset.Y = y; }

            int from = Math.Max(0, (firstRow - 1) * Columns), to = Math.Min(games.Count, (firstRow + Rows) * Columns);
            foreach (int k in live.Keys.Where(k => k < from || k >= to).ToList()) { Recycle(live[k]); live.Remove(k); }
            for (int i = from; i < to; i++)
            {
                Card c;
                if (!live.TryGetValue(i, out c))
                {
                    c = spare.Count > 0 ? spare.Pop() : NewCard();
                    c.Visibility = Visibility.Visible;
                    c.Tag = i;
                    Canvas.SetLeft(c, i % Columns * (CardW + GapX));
                    Canvas.SetTop(c, i / Columns * (CardH + GapY));
                    c.ShowGame(games[i], (int)Math.Max(444, CardW * 2), filter == "All" || filter == "Favorites" ? (games[i].Platform == "PC" ? null : games[i].Platform) : null);
                    live[i] = c;
                }
                c.Focused(i == index && zone == 1, 1.04);
            }
            Game g = index < games.Count ? games[index] : null;
            detail.Text = g == null ? "" : Lang.Name(g.Title) + (g.IsApp ? "" : "     " + g.PlayTimeText);
            if (S.IsFront(this)) S.Focus(g, true);
        }

        Card NewCard()
        {
            Card c = new Card(18) { Width = CardW, Height = CardH };
            c.MouseEnter += delegate { if (Shell.MouseMoved) { index = (int)c.Tag; Zone(1); } };
            Ui.OnClick(c, () => { index = (int)c.Tag; Zone(1); Open(); });
            c.MouseUp += delegate(object o, System.Windows.Input.MouseButtonEventArgs e) { if (e.ChangedButton == System.Windows.Input.MouseButton.Right || e.ChangedButton == System.Windows.Input.MouseButton.Middle) { index = (int)c.Tag; Zone(1); } };
            canvas.Children.Add(c);
            return c;
        }

        void Zone(int z)
        {
            zone = z;
            sort.HasFocus = z == 0 && headIndex == 0;
            find.HasFocus = z == 0 && headIndex == 1;
            // Hovering must not scroll the grid from under the pointer.
            foreach (KeyValuePair<int, Card> c in live) c.Value.Focused(c.Key == index && z == 1, 1.04);
            Tell();
        }

        void Open()
        {
            if (index >= games.Count) return;
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, games[index]));
        }

        public override void Shown() { Place(false); }

        public override bool OnText(string s)
        {
            if (s == "\b" || s.Trim().Length == 0) return false;
            Search(s);
            return true;
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Filter) { SetFilter(filters[(filters.IndexOf(filter) + 1) % filters.Count]); return; }
            if (n == Nav.Play) { if (index < games.Count) S.Launch(games[index]); return; }
            if (n == Nav.PrevTab || n == Nav.NextTab)
            {
                int i = filters.IndexOf(filter) + (n == Nav.PrevTab ? -1 : 1);
                if (i >= 0 && i < filters.Count) SetFilter(filters[i]);
                return;
            }
            if (n == Nav.Search) { Search(""); return; }
            if (n == Nav.Options) { if (index < games.Count) S.GameMenu(games[index]); return; }
            if (n == Nav.Back)
            {
                if (search.Length > 0) { search = ""; S.Audio.Play(Sfx.Back); Refresh(); }
                else S.GoBack();
                return;
            }
            if (zone == 0)
            {
                if (n == Nav.Accept) (headIndex == 0 ? sort : find).Click();
                else if (n == Nav.Down) { S.Audio.Play(Sfx.Move); Zone(1); }
                else if ((n == Nav.Left && headIndex == 1) || (n == Nav.Right && headIndex == 0)) { headIndex = 1 - headIndex; S.Audio.Play(Sfx.Move); Zone(0); }
                return;
            }
            if (n == Nav.Accept) { Open(); return; }
            int to = index;
            if (n == Nav.First) to = 0;
            else if (n == Nav.Last) to = Math.Max(0, games.Count - 1);
            else if (n == Nav.Left && index % Columns > 0) to--;
            else if (n == Nav.Right && index % Columns < Columns - 1) to++;
            else if (n == Nav.Up) { if (index < Columns) { S.Audio.Play(Sfx.Move); Zone(0); return; } to -= Columns; }
            else if (n == Nav.Down && index / Columns < (games.Count - 1) / Columns) to = Math.Min(games.Count - 1, index + Columns);
            if (to == index || to >= games.Count) return;
            index = to;
            S.Audio.Play(Sfx.Move);
            Place(true);
        }

        public override Hint[] Hints
        {
            get { return new[] { new Hint(Nav.NextTab, Lang.T("Filter")), new Hint(Nav.Play, Lang.T("Play")), new Hint(Nav.Accept, Lang.T("Details")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Back, Lang.T("Back")) }; }
        }
    }

    class Setting
    {
        public string Name, About;
        public Func<string> Value;
        public Action<int> Change; // -1, +1, or 0 for the accept button
        public Action<int> Set;    // levels only: straight to 0..10
        public Func<int> Now;      // levels only: 0..10
        public Func<bool> Is;      // on or off only
        public bool Turns;         // one of several: a list of them opens
        public Color[] Dots;       // colours to choose from, and which it is, and straight to one
        public Func<int> Dot;
        public Action<int> ToDot;
        public Func<string[]> Words; // everything Value can say, in the order Change goes through
        public bool Looks;           // the themes
        /// <summary>Left and right do something with it: a level, or off and on.</summary>
        public bool Slides { get { return Set != null || Is != null; } }
        public Setting Of(Func<string[]> words) { Words = words; return this; }
        public Setting Themes() { Looks = true; return this; }
    }

    public partial class SettingsScreen : View
    {
        readonly List<KeyValuePair<string, List<Setting>>> pages = new List<KeyValuePair<string, List<Setting>>>();
        readonly List<Pill> left = new List<Pill>();
        readonly StackPanel right = new StackPanel();
        readonly List<Border> rows = new List<Border>();
        readonly List<TextBlock> values = new List<TextBlock>();
        /// <summary>For the self-test.</summary>
        internal List<KeyValuePair<string, List<Setting>>> Every { get { return pages; } }
        int page, row = -1; // row -1: focus is on the page list

        public SettingsScreen(Shell s) : this(s, "Profile") { }

        /// <summary>at: the row to start on, or -1 for the list of pages.</summary>
        public SettingsScreen(Shell s, string start, int at = -1) : base(s)
        {
            Settings o = s.Settings;
            Page("Profile",
                Do(Lang.T("Name"), Lang.T("Shown when you start and on your hub."), () => S.PlayerName, () => S.EditName()),
                Do(Lang.T("Picture"), Lang.T("A ready-made logo, or a picture of your own."), () => Lang.T("Change"), () => S.ShowModal(new PickLogo(S))),
                Toggle(Lang.T("Welcome screen"), Lang.T("Greets you when the launcher starts."), () => o.Intro, v => o.Intro = v));
            Page("Look",
                Pick(Lang.T("Language"), Lang.T("English or Arabic. Changes right away."), () => Lang.Own[Lang.Rtl ? 1 : 0], d =>
                {
                    o.Language = Lang.All[Lang.Rtl ? 0 : 1];
                    S.ApplyLanguage();
                }).Of(() => Lang.Own),
                Dots(Pick(Lang.T("Color"), Lang.T("The light, the edges and the waves of the welcome screen. Works with every theme."), () => Lang.T(Theme.ColourOf(o)), d =>
                {
                    int i = Array.FindIndex(Theme.Colours, t => t.Name == Theme.ColourOf(o));
                    o.Theme = Theme.LookOf(o.Theme);
                    o.Color = Theme.Colours[(i + (d == 0 ? 1 : d) + Theme.Colours.Length) % Theme.Colours.Length].Name;
                    S.ApplyTheme();
                }), o),
                Pick(Lang.T("Game tiles"), Lang.T("How big the games are, on every page that shows them."), () => Lang.T(o.TileSize), d =>
                {
                    int i = Math.Max(0, Array.IndexOf(HomeScreen.Sizes, o.TileSize));
                    o.TileSize = HomeScreen.Sizes[(i + (d == 0 ? 1 : d) + 3) % 3];
                }).Of(() => HomeScreen.Sizes.Select(Lang.T).ToArray()),
                Toggle(Lang.T("Limit the Games page"), Lang.T("Off: all your games are in the row. On: only the first 20, a short row that is quick to look through; the others are in the Library."), () => o.RowLimit, v => o.RowLimit = v),
                Toggle(Lang.T("Full screen"), Lang.T("F11 also switches this."), () => o.Fullscreen, v => { o.Fullscreen = v; S.ApplyWindow(); }),
                Toggle(Lang.T("24-hour clock"), null, () => o.Clock24, v => { o.Clock24 = v; S.Home.Tick(); }));
            Page("Background",
                Pick(Lang.T("Theme"), Lang.T("How the pages look, and the menu music. The color stays."), () => Lang.T(Theme.LookOf(o.Theme)), d =>
                {
                    if (Theme.Colours.Any(t => t.Name == o.Theme)) o.Color = Theme.ColourOf(o); // up to 3.9.2 the theme was a colour
                    int i = Array.IndexOf(Theme.Looks, Theme.LookOf(o.Theme));
                    o.Theme = Theme.Looks[(i + (d == 0 ? 1 : d) + Theme.Looks.Length) % Theme.Looks.Length];
                    S.ApplyTheme();
                    S.AfterTheme();
                }).Themes(),
                Toggle(Lang.T("Moving background"), Lang.T("Everything below, and the moving light. Turn off to save a little power."), () => o.Motion, v => { o.Motion = v; S.ApplyTheme(); ground.Run(); }),
                Pick(Lang.T("Game background"), Lang.T("MP4 video: a short, silent part of the game's trailer. 3D picture: the game's own picture, moving in depth."), () => o.LivingPictures ? Lang.T("3D picture") : Lang.T("MP4 video"), d => { o.LivingPictures = !o.LivingPictures; S.ApplyPictures(); S.RestartClip(); }).Of(() => new[] { Lang.T("MP4 video"), Lang.T("3D picture") }),
                Pick(Lang.T("Picture upscaler"), Lang.T("AI makes old and small background pictures large and sharp, once for each game, on this PC."), () => Upscaler.NameOf(Upscaler.Chosen(o)), d =>
                {
                    int i = Array.IndexOf(Upscaler.Choices, Upscaler.Chosen(o));
                    o.Upscaler = Upscaler.Choices[(i + (d == 0 ? 1 : d) + Upscaler.Choices.Length) % Upscaler.Choices.Length];
                    S.UpscalerSoon();
                }).Of(() => Upscaler.Choices.Select(Upscaler.NameOf).ToArray()),
                Level(Lang.T("3D picture movement"), Lang.T("How far the 3D picture moves."), () => o.PictureMovement, v => { o.PictureMovement = v; S.ApplyPictures(); }),
                Level(Lang.T("Background blur"), Lang.T("Softens the picture and video behind a game."), () => o.Blur, v => { o.Blur = v; S.ApplyBlur(); }));
            Page("Sound",
                Level(Lang.T("Game music volume"), Lang.T("The music each game plays when you stop on it."), () => o.GameMusicVolume, v => { o.GameMusicVolume = v; S.ApplyVolume(); S.TryVolume(v); }),
                Level(Lang.T("Menu music volume"), null, () => o.MusicVolume, v => { o.MusicVolume = v; S.ApplyVolume(); }), // it plays here, so it is heard at once
                Level(Lang.T("Effects volume"), null, () => o.EffectsVolume, v => { o.EffectsVolume = v; S.ApplyVolume(); }),
                Toggle(Lang.T("Game music"), Lang.T("Change a game's track from its Options menu, or put a file named after the game in data\\music."), () => o.GameMusic, v => { o.GameMusic = v; S.Music.QueueMissing(); S.RestartMusic(); }),
                Toggle(Lang.T("Find game music online"), Lang.T("When a game's own files have no menu song: soundtracks, music by the community, then the trailer."), () => o.OnlineMusic, v => { o.OnlineMusic = v; S.Music.QueueMissing(); S.RestartMusic(); }),
                Do(Lang.T("Menu music"), Lang.T("The theme's song, or a track of your own."), () => string.IsNullOrEmpty(o.MenuMusic) ? Lang.T("Theme's song") : System.IO.Path.GetFileName(o.MenuMusic), () => S.PickMenuMusic()));
            Page("Controls",
                Pick(Lang.T("Controller icons"), Lang.T("Pick yours if a PlayStation pad shows Xbox buttons."), () => Lang.Maybe(o.PadIcons), d =>
                {
                    string[] all = { "Automatic", "Xbox", "PlayStation" };
                    o.PadIcons = all[(Math.Max(0, Array.IndexOf(all, o.PadIcons)) + (d == 0 ? 1 : d) + 3) % 3];
                    S.UpdateHints();
                }).Of(() => new[] { "Automatic", "Xbox", "PlayStation" }.Select(Lang.Maybe).ToArray()),
                Do(Lang.T("Change the keys"), Lang.T("Every action can have another key or controller button."), () => KeyMap.Changed ? Lang.T("Your own") : Lang.T("Change"), () => S.ShowModal(new KeyChanger(S, () => Open(page)))));
            Page("Library",
                Do(Lang.T("Scan now"), Lang.T("Look for new and removed games."), () => S.Scanning ? Lang.T("Scanning...") : "", () => S.Scan()),
                Toggle(Lang.T("Download artwork"), Lang.T("Looks up covers and descriptions by title or disc serial."), () => o.OnlineArt, v => { o.OnlineArt = v; if (v) S.Art.QueueMissing(); }),
                Do(Lang.T("Find everything missing"), Lang.T("Covers, backgrounds and music for games that have none yet."), () => { int n = S.StillFinding; return n == 0 ? "" : Lang.F("{0} left", n); }, () => S.FindMissing()),
                Do(Lang.T("Add a games folder"), Lang.T("For games or emulators in unusual places."), () => o.ExtraFolders.Count == 0 ? "" : Lang.F("{0} added", o.ExtraFolders.Count), () => S.PickFolder()),
                Do(Lang.T("Remove an added folder"), null, () => "", () => S.RemoveFolder()),
                Do(Lang.T("Add a program"), Lang.T("Any .exe, shortcut or script."), () => "", () => S.AddProgram(false)));
            Page("Emulators", EmulatorRows());
            Page("System",
                Toggle(Lang.T("Go online"), Lang.T("Covers, music, news, offers. Off: no website is asked."), () => o.Online, v => S.GoOnline(v)),
                Toggle(Lang.T("Start with Windows"), null, () => S.StartsWithWindows, v => S.StartsWithWindows = v),
                Toggle(Lang.T("Scan when starting"), Lang.T("Look for new and removed games."), () => o.ScanOnStart, v => o.ScanOnStart = v),
                Do(Lang.T("Open data folder"), Lang.T("Library, artwork, music and log."), () => "", () => S.OpenPath(Paths.Data)),
                Do(Lang.T("Return from a game"), Lang.T("Hold the guide or PS button, or press Ctrl + Alt + Home."), () => "", () => { }),
                Do(Lang.T("Version"), Lang.T("Press to look for a new one."), () => Updates.Newer == null ? AppInfo.Version : Lang.F("{0} is out", Updates.Newer), () => { if (Updates.Newer != null) S.AskUpdate(); else S.LookForUpdate(true); }));
            Page("Credits", // in this order
                Do("Crusher9games", Lang.T("This build is inspired by Crusher9games."), () => "", () => { }),
                Do("Playnite", Lang.T("It is also inspired by Playnite, a free, open-source launcher that brings all your games into one library."), () => "", () => { }),
                Do("Aniki ReMake", Lang.T("A theme for Playnite."), () => "", () => { }));

            Lay();
            row = at;
            if (tiled && (at >= 0 || start != "Profile")) { row = Math.Max(0, at); inside = true; page = Math.Max(0, pages.FindIndex(p => p.Key == start)); Focus1(true, false); }
            Open(Math.Max(0, pages.FindIndex(p => p.Key == start)));
        }

        /// <summary>The page itself. Anew when the theme changes to or from one with settings of its own.</summary>
        void Lay() { Lay1(); Lay2(); }

        void Lay1()
        {
            Children.Clear();
            left.Clear();
            airy = S.Airy;
            dusk = S.Horizon;
            tiled = S.Tiled;
            calm = S.Calm;
            if (calm) { LayWater(); return; }
            if (tiled) { LayTiles(); return; }
            if (airy) { LaySky(); return; }
            if (dusk) { LayDusk(); return; }
            right.Children.Clear();
            Background = Ui.Clear;
            Children.Add(Ui.At(Ui.Text(Lang.T("Settings"), 46, Ui.White, Ui.Light), HorizontalAlignment.Left, VerticalAlignment.Top, 96, 38, 0, 0));
            StackPanel list = new StackPanel { Width = 330 };
            for (int i = 0; i < pages.Count; i++)
            {
                int n = i;
                Pill p = new Pill(null, Lang.T(pages[i].Key), () => { row = -1; Open(n); }) { Tab = true, Margin = new Thickness(0, 0, 0, 12) };
                left.Add(p);
                list.Children.Add(p);
            }
            Children.Add(Ui.At(list, HorizontalAlignment.Left, VerticalAlignment.Top, 96, 160, 0, 0));
            right.Width = 1240;
            Children.Add(Ui.At(right, HorizontalAlignment.Left, VerticalAlignment.Top, 500, 160, 0, 0));
        }

        List<Emulator> listed;

        Setting[] EmulatorRows()
        {
            listed = Emulators.Found;
            List<Setting> all = listed.Count == 0
                ? new List<Setting> { Do(Lang.T("No emulators found"), Lang.T("Add the folder that holds yours under Library."), () => "", () => { }) }
                : listed.Select(e => Do(e.Def.Name, (e.Def.Platforms.Length == 0 ? "" : string.Join(", ", e.Def.Platforms.Take(4).Select(Lang.Maybe)) + "   ") + e.Exe, () => Lang.T("Open"), () => S.OpenEmulator(e))).ToList();
            all.Add(Do(Lang.T("Add an emulator"), Lang.T("If yours is not in the list, pick its program file."), () => "", () => S.AddEmulator()));
            return all.ToArray();
        }

        /// <summary>A scan has ended, or one was added, while this page is open.</summary>
        bool Relist()
        {
            if (listed == Emulators.Found) return false;
            int n = pages.FindIndex(p => p.Key == "Emulators");
            pages[n] = new KeyValuePair<string, List<Setting>>("Emulators", EmulatorRows().ToList());
            if (page != n) return false;
            Open(n);
            return true;
        }

        void Page(string name, params Setting[] s) { pages.Add(new KeyValuePair<string, List<Setting>>(name, s.ToList())); }

        static Setting Pick(string n, string a, Func<string> v, Action<int> c) { return new Setting { Name = n, About = a, Value = v, Change = c, Turns = true }; }
        static Setting Do(string n, string a, Func<string> v, Action run) { return new Setting { Name = n, About = a, Value = v, Change = d => { if (d == 0) run(); } }; }
        Setting Dots(Setting s, Settings o)
        {
            s.Dots = Theme.Colours.Select(t => Theme.AirOf(t.Name)).ToArray();
            s.Dot = () => Array.FindIndex(Theme.Colours, t => t.Name == Theme.ColourOf(o));
            s.ToDot = i => { o.Theme = Theme.LookOf(o.Theme); o.Color = Theme.Colours[i].Name; S.ApplyTheme(); };
            return s;
        }
        static Setting Toggle(string n, string a, Func<bool> get, Action<bool> set)
        {
            return new Setting { Name = n, About = a, Value = () => get() ? Lang.T("On") : Lang.T("Off"), Change = d => set(d == 0 ? !get() : d > 0), Is = get };
        }
        static Setting Level(string n, string a, Func<int> get, Action<int> set)
        {
            Setting level = Pick(n, a, () => get() == 0 ? Lang.T("Off") : new string('\u25CF', get()) + new string('\u25CB', 10 - get()),
                d => set(d == 0 ? (get() + 1) % 11 : Math.Max(0, Math.Min(10, get() + d))));
            level.Set = set;
            level.Now = get;
            level.Turns = false;
            return level;
        }

        void Open(int n)
        {
            bars.Clear();
            page = n;
            if (airy) { OpenSky(); return; }
            if (dusk) { OpenDusk(); return; }
            if (tiled) { OpenTiles(); return; }
            if (calm) { OpenWater(); return; }
            right.Children.Clear();
            fresh.Clear();
            rows.Clear();
            values.Clear();
            for (int i = 0; i < pages[n].Value.Count; i++)
            {
                int k = i;
                Setting s = pages[n].Value[i];
                StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Width = 800 };
                text.Children.Add(Ui.Text(s.Name, 27, Ui.White, Ui.Normal));
                if (s.About != null)
                {
                    TextBlock a = Ui.Text(s.About, 19, Ui.Dim, Ui.Normal);
                    a.TextWrapping = TextWrapping.Wrap;
                    text.Children.Add(a);
                }
                TextBlock v = Ui.Text(s.Set != null ? Grade(s) : s.Value(), 24, Ui.Soft, Ui.Semi);
                v.HorizontalAlignment = HorizontalAlignment.Right;
                v.MaxWidth = 340;
                Grid g = new Grid();
                g.Children.Add(text);
                if (s.Set == null) g.Children.Add(v);
                else
                {
                    v.Width = 74;
                    v.TextAlignment = TextAlignment.Right;
                    v.VerticalAlignment = VerticalAlignment.Center;
                    LevelBar bar = Pull(s, k, 300);
                    bar.Dress(Ui.PanelStrong, Ui.White, Ui.Dark);
                    fresh.Add(() => bar.Show(s.Now()));
                    bar.Show(s.Now());
                    StackPanel p = Ui.Row(bar, v);
                    p.HorizontalAlignment = HorizontalAlignment.Right;
                    g.Children.Add(p);
                }
                Border b = new Border { Child = g, MinHeight = 96, Padding = new Thickness(30, 12, 30, 14), Margin = new Thickness(0, 0, 0, 10), Cursor = System.Windows.Input.Cursors.Hand };
            b.SetResourceReference(Border.CornerRadiusProperty, Pill.RowCorner);
                b.MouseEnter += delegate { if (Shell.MouseMoved) { row = k; Paint(); } };
                Ui.OnClick(b, () => { row = k; Change(0); });
                rows.Add(b);
                values.Add(v);
                right.Children.Add(b);
            }
            if (pages[n].Key == "Controls") right.Children.Add(new ControlsTable(S.LastInput) { Margin = new Thickness(0, 8, 0, 0) });
            Paint();
        }

        void Paint()
        {
            if (airy) { PaintSky(); return; }
            if (dusk) { PaintDusk(); return; }
            if (tiled) { PaintTiles(); return; }
            if (calm) { PaintWater(); return; }
            for (int i = 0; i < left.Count; i++) { left[i].Strong = i == page; left[i].HasFocus = row < 0 && i == page; }
            for (int i = 0; i < rows.Count; i++) rows[i].Background = i == row ? Ui.PanelStrong : Ui.Panel;
        }

        internal void Change(int d)
        {
            Setting s = pages[page].Value[row];
            if (d == 0 && s.Turns) { S.Audio.Play(Sfx.Select); Choose(S, s, () => Changed(null)); return; }
            s.Change(d);
            Changed(d == 0 ? Sfx.Select : Sfx.Move);
        }

        /// <summary>All that this setting can be, in a list over the page.</summary>
        internal static void Choose(Shell S, Setting s, Action after)
        {
            if (s.Looks) { S.PickTheme(n => { s.Change(n); after(); }); return; }
            string[] words = s.Dots != null ? Theme.Colours.Select(t => Lang.T(t.Name)).ToArray() : s.Words();
            int now = s.Dot != null ? s.Dot() : Array.IndexOf(words, s.Value());
            S.PickOne(s.Name, words, now, s.Dots == null || S.Airy ? s.Dots : Theme.Colours.Select(t => Theme.FrameOf(t.Name)).ToArray(), n => { s.Change(now < 0 && n == 0 ? words.Length : n - Math.Max(0, now)); after(); });
        }

        /// <summary>A level in words: a number, or Off.</summary>
        static string Grade(Setting s) { return s.Now() == 0 ? Lang.T("Off") : Lang.Number(s.Now().ToString()); }

        /// <summary>The bar for a level. While it is pulled the level is heard or seen at once; it is saved when it is let go.</summary>
        LevelBar Pull(Setting s, int k, double wide)
        {
            LevelBar b = new LevelBar(wide, v =>
            {
                if (row != k) { row = k; held = false; S.UpdateHints(); }
                s.Set(v);
                S.Audio.Play(Sfx.Move);
                Refresh();
                Paint();
            }, () => S.Store.SaveSettings());
            bars.Add(b);
            return b;
        }
        readonly List<LevelBar> bars = new List<LevelBar>();
        /// <summary>For the self-test: the bars of the open part.</summary>
        internal List<LevelBar> Bars { get { return bars.Where(b => b.IsVisible).ToList(); } }

        /// <param name="sound">None: it was heard already.</param>
        void Changed(Sfx? sound)
        {
            if (sound != null) S.Audio.Play(sound.Value);
            S.Store.SaveSettings();
            ground.Dye();
            if (S.Made != null) return; // another page has taken its place
            if (airy != S.Airy || dusk != S.Horizon || tiled != S.Tiled || calm != S.Calm) { held = false; Lay(); Open(page); Shown(); S.UpdateHints(); return; }
            Refresh();
            Paint();
        }

        public override void Refresh() { if (Relist()) return; if (airy || dusk || tiled || calm) { foreach (Action a in fresh) a(); return; } for (int i = 0; i < values.Count; i++) values[i].Text = pages[page].Value[i].Set != null ? Grade(pages[page].Value[i]) : Lang.Name(pages[page].Value[i].Value()); foreach (Action a in fresh) a(); }
        /// <summary>No game is behind the settings: every theme has a picture of its own for them.</summary>
        public override void Shown() { S.Focus(null); if (airy) S.Painting.Show(null, Canvass.Settings); if (dusk) S.Evening.Show(null, Vista.Settings); if (tiled || calm) S.Evening.Show(null, Vista.Mist); S.Behind(S.Sky.Showing == -2); Refresh(); }
        Ground ground;
        /// <summary>For the self-test: whose picture is behind the page.</summary>
        public string Ground1 { get { return ground == null ? "" : ground.Theme1; } }
        void Lay2()
        {
            ground = new Ground(S);
            Children.Insert(0, ground);
        }
        /// <summary>The wheel turns a volume up or down while the pointer is on it.</summary>
        public override void OnWheel(int d) { if (airy) WheelSky(d); else if (dusk) WheelDusk(d); else if (tiled) WheelTiles(d); else if (calm) WheelWater(d); else if (row >= 0 && row < pages[page].Value.Count && pages[page].Value[row].Set != null) Change(d); }

        public override void OnNav(Nav n)
        {
            if (airy) { NavSky(n); return; }
            if (dusk) { NavDusk(n); return; }
            if (tiled) { NavTiles(n); return; }
            if (calm) { NavWater(n); return; }
            if (row < 0)
            {
                int to = page + (n == Nav.Up ? -1 : n == Nav.Down ? 1 : 0);
                if (n == Nav.Back) S.GoBack();
                else if (n == Nav.Right || n == Nav.Accept) { row = 0; S.Audio.Play(Sfx.Move); Paint(); }
                else if (to != page && to >= 0 && to < pages.Count) { S.Audio.Play(Sfx.Move); Open(to); }
                return;
            }
            if (n == Nav.Back && S.LastInput == PadKind.Mouse) S.GoBack();
            else if (n == Nav.Back) { row = -1; S.Audio.Play(Sfx.Back); Paint(); }
            else if (n == Nav.Up || n == Nav.Down)
            {
                int to = Math.Max(0, Math.Min(rows.Count - 1, row + (n == Nav.Up ? -1 : 1)));
                if (to != row) { row = to; S.Audio.Play(Sfx.Move); Paint(); }
            }
            else if (n == Nav.Left || n == Nav.Right)
            {
                if (pages[page].Value[row].Slides) Change(n == Nav.Left ? -1 : 1);
                else if (n == Nav.Left) { row = -1; S.Audio.Play(Sfx.Back); Paint(); }
            }
            else if (n == Nav.Accept) Change(0);
        }

        public override Hint[] Hints { get { return airy ? HintsSky() : dusk ? HintsDusk() : tiled ? HintsTiles() : calm ? HintsWater() : new[] { new Hint(Nav.Accept, Lang.T("Select")), new Hint(Nav.Back, Lang.T("Back")) }; } }
    }
}
