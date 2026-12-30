using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The pages of the Tiles theme. Each lays its tiles out in its own way; see Tiles.cs for the tiles and the games page.
namespace GVault
{
    /// <summary>What the pages of the theme share: the tiles that can be chosen, and going on to more of them.</summary>
    public abstract class TilePage : SkyPage
    {
        protected readonly Board B = new Board();

        protected TilePage(Shell s, string here) : base(s, here)
        {
            Children.Add(B);
            B.Moved = pointer => { Bar.SetActive(false); Told(); Paint(); if (pointer) S.UpdateHints(); };
        }

        /// <summary>For the self-test.</summary>
        public Board Board { get { return B; } }

        /// <summary>Another tile is the chosen one.</summary>
        protected virtual void Told() { }
        /// <summary>More of the same, if there is more: 1 or -1.</summary>
        protected virtual bool Flip(int d) { return false; }

        protected override bool Step(Nav n) { return B.Step(n) || (n == Nav.Down && Flip(1)) || (n == Nav.Up && Flip(-1)); }
        protected override void Paint() { B.Paint(!Bar.Active); }
        protected override void Accept() { if (B.Now != null) B.Now.Run(); }
        public override void OnWheel(int d) { Bar.SetActive(false); if (Flip(d > 0 ? -1 : 1)) S.Audio.Play(Sfx.Move); Paint(); }

        protected void Behind(string path) { if (S.IsFront(this)) S.Evening.Show(path ?? S.Home.Instead, Vista.Mist); }

        protected void Open(Game g) { S.Audio.Play(Sfx.Open); S.Push(new GameScreen(S, g)); }

        protected bool Typed(string s)
        {
            if (s == "\b" || s == "\0" || s.Trim().Length == 0) return false;
            S.OpenLibrary(true, s);
            return true;
        }
    }

    /// <summary>One of several to choose from: a name, and perhaps how many there are. The open one is light.</summary>
    class Choice : Pane
    {
        readonly TextBlock word, more;
        public Choice(double wide, double high, string text, string count, bool middle) : base(wide, high, 20)
        {
            word = Eve.Bold(text, 20);
            word.MaxWidth = wide - 34;
            if (middle) { word.HorizontalAlignment = HorizontalAlignment.Center; word.Margin = new Thickness(0, 0, 0, 3); In.Children.Add(word); return; }
            Put(word, 20, 15);
            more = Bits.Quiet(count, 18);
            more.MaxWidth = wide - 34;
            Put(more, 20, 48);
        }
        public void Mark(bool open)
        {
            Open = open;
            word.Foreground = open ? Ui.Dark : Ui.White;
            if (more != null) { more.Foreground = open ? (Brush)Ui.Dark : Ui.Soft; more.Opacity = open ? 0.7 : 1; }
        }
    }

    // ------------------------------------------------------------ Hub

    /// <summary>The front page: how much you played on the left, the news as pictures, the first one large.</summary>
    public class TileHub : TilePage
    {
        class Story { public Pane All; public Border Art; public TextBlock Title, From; public NewsItem Item; }
        const int Fit = 7;
        readonly List<Story> stories = new List<Story>();
        readonly List<UIElement> own = new List<UIElement>();
        List<NewsItem> library = Feeds.Known("library"), latest = Feeds.Known("latest");
        bool askedLibrary, askedLatest;
        int part, first, turn;

        public TileHub(Shell s) : base(s, "Hub")
        {
            double low = Board.Y0 + 584, bottom = Board.Down - 584, high = (Board.Down - 42) / 4;
            Add(new Pane(860, 570), 450, Board.Y0, 42, 50);
            Add(new Pane(423, bottom), 450, low, 22, 29);
            Add(new Pane(423, bottom), 887, low, 22, 29);
            for (int i = 0; i < 4; i++) Side(1324, Board.Y0 + i * (high + 14), high);
            Children.Add(Bar);
            Me();
            Tell();
            B.Choose(stories[0].All);
            List<Game> all = S.VisibleGames().ToList();
            Net.Later("Library news", () => Feeds.Library(all), r => { askedLibrary = true; bool other = Other(library, r); if (r != null && r.Count > 0) library = r; if (part == 0 && other) Tell(); });
            Net.Later("Latest news", () => Feeds.Latest(), r => { askedLatest = true; bool other = Other(latest, r); if (r != null && r.Count > 0) latest = r; if (part == 1 && other) Tell(); });
        }

        List<NewsItem> Now { get { return (part == 0 ? library : latest) ?? new List<NewsItem>(); } }

        /// <summary>Whether there is something else to show than before. Someone reading further along is left alone.</summary>
        bool Other(List<NewsItem> had, List<NewsItem> now) { return had == null || (now != null && now.Count > 0 && first == 0 && now[0].Link != had[0].Link); }

        void Add(Pane p, double x, double y, double size, double line)
        {
            Story t = new Story { All = p };
            p.Say(" ", " ", size).Lines(2, line).Deep();
            if (size > 30) p.Inset(38, 34, 160);
            B.Spot(p, x, y, () => Read(t));
            stories.Add(t);
        }

        void Side(double x, double y, double high)
        {
            Story t = new Story { All = new Pane(532, high), Title = Eve.Bold("", 22), From = Bits.Quiet("", 16) };
            t.Art = Ui.Unmirrored(new Border { Width = 200, Height = high - 24, CornerRadius = new CornerRadius(16) });
            t.All.Put(t.Art, 12, 12);
            t.Title.TextWrapping = TextWrapping.Wrap;
            t.Title.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            t.Title.LineHeight = 29;
            t.Title.MaxHeight = 3 * 29 + 3;
            t.Title.Width = 282;
            t.From.MaxWidth = 282;
            t.From.HorizontalAlignment = HorizontalAlignment.Left;
            t.From.Margin = new Thickness(0, 10, 0, 0);
            StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(232, 0, 0, 4) };
            words.Children.Add(t.Title);
            words.Children.Add(t.From);
            t.All.In.Children.Add(words);
            B.Spot(t.All, x, y, () => Read(t));
            stories.Add(t);
        }

        void Read(Story t) { if (t.Item == null) return; S.Audio.Play(Sfx.Open); S.OpenWeb(t.Item.Link); }

        /// <summary>The left side: the player.</summary>
        void Me()
        {
            Game keep = B.Now == null ? null : B.Now.Game;
            foreach (UIElement e in own) { Pane old = e as Pane; if (old != null) B.Remove(old); else B.Children.Remove(e); }
            own.Clear();
            List<Game> all = S.VisibleGames().Where(g => !g.IsApp).ToList();
            List<Play> plays;
            lock (S.Store.Gate) plays = S.Store.History.ToList();
            Dictionary<DateTime, long> days = plays.GroupBy(p => Clock.FromUnix(p.At).ToLocalTime().Date).ToDictionary(g => g.Key, g => g.Sum(p => p.Seconds));
            DateTime today = DateTime.Today;
            int row = 0;
            DateTime d = days.ContainsKey(today) ? today : today.AddDays(-1);
            while (days.ContainsKey(d)) { row++; d = d.AddDays(-1); }
            long week = Enumerable.Range(0, 7).Sum(i => days.ContainsKey(today.AddDays(-i)) ? days[today.AddDays(-i)] : 0);

            Pane hello = B.Put(new Pane(372, 240, 24, Pane.Kind.Tint), Board.X0, Board.Y0);
            own.Add(hello);
            TextBlock word = Eve.Bold(S.Greeting, 38), said = Bits.Quiet(row > 1 ? Lang.Streak(row) : week > 0 ? Lang.F("{0} this week", Lang.PlayTime(week)) : Lang.T("What do you want to play?"), 18, true);
            word.MaxWidth = said.MaxWidth = 318;
            hello.Put(word, 28, 24);
            hello.Put(said, 29, 82);
            TextBlock count = Bits.Quiet(Lang.F("in {0}", Lang.Games(all.Count)), 19, true);
            count.Margin = new Thickness(18, 14, 0, 0);
            hello.Put(Ui.Row(Eve.Bold(Lang.LongTime(all.Sum(g => g.TotalSeconds)), 50), count), 28, 138);

            Pane time = B.Put(new Pane(372, 316), Board.X0, Board.Y0 + 254);
            own.Add(time);
            time.Put(Eve.Bold(Lang.T("This week"), 20), 27, 20);
            long most = Math.Max(1, Enumerable.Range(0, 7).Max(i => days.ContainsKey(today.AddDays(-i)) ? days[today.AddDays(-i)] : 0));
            for (int i = 0; i < 7; i++)
            {
                DateTime at = today.AddDays(i - 6);
                long sec = days.ContainsKey(at) ? days[at] : 0;
                Grid bar = new Grid { Width = 30, Height = 172, ToolTip = sec > 0 ? Lang.PlayTime(sec) : null };
                bar.Children.Add(new Border { Background = Tints.Track, CornerRadius = new CornerRadius(10) });
                if (sec > 0) bar.Children.Add(new Border { Background = i == 6 ? (Brush)Ui.Ring : Tints.Quiet, CornerRadius = new CornerRadius(10), VerticalAlignment = VerticalAlignment.Bottom, Height = Math.Max(20, 172.0 * sec / most) });
                time.Put(bar, 28 + i * 47, 72);
                TextBlock letter = Bits.Quiet(Lang.Day(at.DayOfWeek), 15);
                letter.HorizontalAlignment = HorizontalAlignment.Center;
                if (i == 6) letter.Foreground = Ui.White;
                time.Put(new Grid { Width = 46, Children = { letter } }, 20 + i * 47, 256);
            }

            Pane best = B.Put(new Pane(372, 300), Board.X0, Board.Y0 + 584);
            own.Add(best);
            best.Put(Eve.Bold(Lang.T("Most played"), 20), 27, 20);
            List<Game> l = all.Where(g => g.TotalSeconds > 0).OrderByDescending(g => g.TotalSeconds).Take(3).ToList();
            if (l.Count == 0) best.Put(Bits.Quiet(Lang.T("Not played yet"), 17), 28, 62);
            for (int i = 0; i < l.Count; i++)
            {
                Game g = l[i];
                Pane p = new Pane(344, 72, 14, Pane.Kind.Window) { Game = g };
                Border art = Ui.Unmirrored(new Border { Width = 44, Height = 62, CornerRadius = new CornerRadius(8), Background = Card.Plain(g.Title) });
                if (g.CoverPath != null) Pane.Cut(g.CoverPath, 44, 62, true, () => true, b => { if (b != null) art.Background = b; });
                TextBlock name = Eve.Bold(Lang.Name(g.Title), 18);
                name.MaxWidth = 262;
                p.Put(art, 13, 5);
                p.Put(name, 73, 10);
                p.Put(Bits.Quiet(Lang.LongTime(g.TotalSeconds), 16), 73, 37);
                B.Spot(p, Board.X0 + 14, Board.Y0 + 584 + 61 + i * 74, () => Open(g));
                own.Add(p);
                if (g == keep) B.Choose(p);
            }
            if (B.Now == null) B.Choose(stories[0].All);
        }

        void Tell()
        {
            int mine = ++turn;
            List<NewsItem> l = Now;
            bool asked = part == 0 ? askedLibrary : askedLatest;
            // As many beside the large one as there are, and together as high as the page.
            int beside = Math.Max(1, Math.Min(4, l.Count - first - 3));
            if (l.Count == 0) beside = 4;
            double high = Math.Min(286, (Board.Down - 14 * (beside - 1)) / beside);
            for (int i = 0; i < stories.Count; i++)
            {
                Story t = stories[i];
                if (t.Art != null)
                {
                    double y = Board.Y0 + (i - 3) * (high + 14);
                    t.All.Height = high;
                    t.Art.Height = high - 24;
                    t.All.Where = new Rect(t.All.Where.X, y, t.All.Width, high);
                    Canvas.SetTop(t.All, y);
                }
                NewsItem x = t.Item = first + i < l.Count ? l[first + i] : null;
                t.All.Visibility = x != null || i == 0 ? Visibility.Visible : Visibility.Hidden;
                string title = x != null ? x.Title : Lang.T(!asked ? "Loading..." : Net.Why(part == 0 ? "No news for your games" : "News could not be loaded")), from = x == null ? "" : Lang.Name(x.From) + "  \u00B7  " + x.Age;
                if (t.Art == null) { t.All.Say(title, from, i == 0 ? 42 : 22); t.All.Bare(); }
                else { t.Title.Text = Lang.Name(title); t.From.Text = from; t.Art.Background = Tints.Track; }
                if (x == null) continue;
                string f = Sharp.Known(x);
                if (f != null) Art(t, f);
                else Net.Later("Picture of the news", () => Sharp.Find(x), y => { if (mine != turn) return; if (y != null) Art(t, y); if (B.Now == t.All) Told(); });
            }
            Told();
        }

        void Art(Story t, string path)
        {
            NewsItem x = t.Item;
            if (t.Art == null) t.All.Paint(path, x.Title);
            else Pane.Cut(path, t.Art.Width, t.Art.Height, false, () => t.Item == x, b => { if (b != null) t.Art.Background = b; });
        }

        protected override void Told()
        {
            Pane p = B.Now;
            Story t = stories.FirstOrDefault(x => x.All == p) ?? stories[0];
            if (p != null && p.Game != null) Behind(Shell.PictureOf(p.Game));
            else Behind(t.Item == null ? null : Sharp.Known(t.Item));
        }

        protected override bool Flip(int d)
        {
            if (B.Now != null && B.Now.Game != null && S.LastInput != PadKind.Mouse) return false;
            int to = first + d * Fit;
            if (to < 0 || to >= Now.Count) return false;
            first = to;
            B.Choose(stories[0].All);
            Tell();
            return true;
        }

        protected override void Turn(int d) { part = 1 - part; first = 0; S.Audio.Play(Sfx.Tab); Bar.SetActive(false); B.Choose(stories[0].All); Tell(); Paint(); S.UpdateHints(); }

        public override void Shown() { S.Focus(null, true); Told(); base.Shown(); }
        public override void Refresh() { base.Refresh(); Me(); Paint(); }
        public override bool OnText(string s) { return Typed(s); }

        /// <summary>For the self-test.</summary>
        public int Stories { get { return Now.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, B.Now != null && B.Now.Game != null ? Lang.T("Details") : Lang.T("Read")), new Hint(Nav.NextTab, Lang.T(part == 0 ? "Latest news" : "Library news")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Library

    /// <summary>The library: where the games are from along the top, and a wall of covers in which the chosen one grows to four places. The others make room and stay in order.</summary>
    public class TileLibrary : TilePage
    {
        class Cell { public Pane All; public TranslateTransform Place = new TranslateTransform(); public int Row = -99, Col; }
        readonly Canvas wall = new Canvas();
        readonly List<Choice> chips = new List<Choice>();
        readonly Dictionary<Game, Cell> live = new Dictionary<Game, Cell>();
        readonly Stack<Cell> spare = new Stack<Cell>();
        readonly TextBlock empty = Ui.Text("", 26, Ui.White, Ui.Normal);
        Choice sort;
        Pane large;
        readonly TranslateTransform largePlace = new TranslateTransform();
        readonly ScaleTransform largeSize = new ScaleTransform(1, 1);
        List<string> filters = new List<string>();
        List<Game> games = new List<Game>();
        string filter = "All", cut;
        int at, big, top, cols, rows, chip;
        bool head; // the choices along the top have the focus
        double cw, ch;

        public TileLibrary(Shell s) : base(s, "Library")
        {
            B.Put(wall, Board.X0, Board.Y0 + 106);
            B.Put(empty, Board.X0 + 6, Board.Y0 + 150);
            Children.Add(Bar);
            Refresh();
        }

        public Game Chosen { get { return at < games.Count ? games[at] : null; } }

        public override void Refresh()
        {
            base.Refresh();
            Game keep = Chosen;
            List<Game> all = S.VisibleGames().ToList(), hidden = S.HiddenGames().ToList();
            filters = LibraryScreen.Wanted(all, hidden);
            if (!filters.Contains(filter)) filter = "All";
            foreach (Choice c in chips) B.Children.Remove(c);
            chips.Clear();
            int many = filters.Count + 1;
            double wide = (Board.Across - 14 * (many - 1)) / many;
            for (int i = 0; i < many; i++)
            {
                int n = i;
                bool last = i == many - 1;
                string sorted = LibraryScreen.Sorts.Contains(S.Settings.Sort) ? S.Settings.Sort : LibraryScreen.Sorts[0];
                Choice c = last ? new Choice(wide, 92, Lang.T(sorted), Lang.T("Sorted by"), false) : new Choice(wide, 92, Lang.Maybe(filters[i]), Lang.Number((filters[i] == "Hidden" ? hidden : all).Count(g => LibraryScreen.Matches(g, filters[n])).ToString()), false);
                if (last) sort = c;
                c.Cursor = Cursors.Hand;
                Ui.OnHover(c, on => { c.Over = on; if (on) { Bar.SetActive(false); head = true; chip = n; Paint(); S.UpdateHints(); } });
                Ui.OnClick(c, () => { Bar.SetActive(false); head = true; chip = n; Accept(); });
                chips.Add(c);
                B.Put(c, Board.X0 + i * (wide + 14), Board.Y0);
            }
            chip = Math.Min(chip, many - 1);
            if (cut != S.Settings.TileSize)
            {
                cut = S.Settings.TileSize;
                cols = (int)HomeScreen.Sized(S.Settings, 12, 9, 7);
                rows = (int)HomeScreen.Sized(S.Settings, 4, 3, 2);
                cw = (Board.Across - 14 * (cols - 1)) / cols;
                ch = (Board.Down - 106 - 14 * (rows - 1)) / rows;
                wall.Children.Clear();
                live.Clear();
                spare.Clear();
                large = new Pane(2 * cw + 14, 2 * ch + 14, 18) { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { largeSize, largePlace } }, Cursor = Cursors.Hand, Background = Ui.Clear };
                large.Deep();
                large.MouseEnter += delegate { if (Shell.MouseMoved) Point(big); };
                Ui.OnClick(large, () => { Point(big); Accept(); });
                wall.Children.Add(large);
            }
            foreach (Cell c in live.Values) Away(c, false); // a cover may be another one now
            live.Clear();
            games = LibraryScreen.Sorted((filter == "Hidden" ? hidden : all).Where(g => LibraryScreen.Matches(g, filter)), S.Settings.Sort).ToList();
            empty.Text = games.Count > 0 ? "" : Lang.T("No games here yet. Add one, or add a games folder in Settings.");
            int i2 = keep == null ? -1 : games.IndexOf(keep);
            at = big = i2 >= 0 ? i2 : Math.Max(0, Math.Min(at, games.Count - 1));
            Lay(false);
            Tell();
            Paint();
        }

        void Away(Cell c, bool slowly)
        {
            c.All.On = false;
            c.All.IsHitTestVisible = false;
            c.Row = -99;
            if (!slowly) { c.All.BeginAnimation(OpacityProperty, null); c.All.Opacity = 0; c.All.Visibility = Visibility.Collapsed; spare.Push(c); return; }
            Ui.To(c.All, OpacityProperty, 0, 110, 0, () => { c.All.Visibility = Visibility.Collapsed; spare.Push(c); });
        }

        /// <summary>Every game to its place: in rows, round the chosen one.</summary>
        void Lay(bool animate)
        {
            large.Visibility = games.Count == 0 ? Visibility.Hidden : Visibility.Visible;
            if (games.Count == 0) { foreach (Cell c in live.Values) Away(c, false); live.Clear(); return; }
            int br = big / cols, bc = Math.Min(big % cols, cols - 2), total = Math.Max(br + 2, (games.Count + 3 + cols - 1) / cols);
            top = Math.Max(0, Math.Min(Math.Max(Math.Min(top, br), br + 2 - rows), Math.Max(0, total - rows)));
            List<Game> gone = live.Keys.ToList();
            int r = 0, k = 0;
            for (int i = 0; i < games.Count && r < top + rows; i++)
            {
                if (i == big) continue;
                while ((r == br || r == br + 1) && (k == bc || k == bc + 1)) k++;
                if (k >= cols) { k = 0; r++; while ((r == br || r == br + 1) && (k == bc || k == bc + 1)) k++; }
                int row = r, col = k++;
                if (k >= cols) { k = 0; r++; }
                if (row < top || row >= top + rows) continue;
                Game g = games[i];
                gone.Remove(g);
                Cell c;
                bool fresh = !live.TryGetValue(g, out c);
                if (fresh)
                {
                    c = spare.Count > 0 ? spare.Pop() : Make();
                    live[g] = c;
                    c.All.Visibility = Visibility.Visible;
                    c.All.IsHitTestVisible = true;
                    c.All.Show(g, null, 16);
                }
                double x = col * (cw + 14), y = (row - top) * (ch + 14);
                bool beside = !fresh && animate && (row - top == c.Row || col == c.Col); // along its row or its column, never across the wall
                if (beside) { if (row - top != c.Row || col != c.Col) { Ui.To(c.Place, TranslateTransform.XProperty, x, 240); Ui.To(c.Place, TranslateTransform.YProperty, y, 240); } }
                else
                {
                    Fix(c.Place, x, y);
                    c.All.BeginAnimation(OpacityProperty, null);
                    if (animate) { c.All.Opacity = 0; Ui.To(c.All, OpacityProperty, 1, 240); } else c.All.Opacity = 1;
                }
                c.Row = row - top;
                c.Col = col;
            }
            foreach (Game g in gone) { Away(live[g], animate); live.Remove(g); }

            double lx = bc * (cw + 14), ly = (br - top) * (ch + 14);
            Game now = games[big];
            if (large.Game != now || !animate)
            {
                large.Show(now, Bits.From(now) + (now.TotalSeconds > 0 ? "  \u00B7  " + Lang.PlayTime(now.TotalSeconds) : ""), cols > 9 ? 24 : 30, true);
                if (animate)
                {
                    foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) { largeSize.BeginAnimation(p, null); largeSize.SetValue(p, 0.9); Ui.To(largeSize, p, 1, 240); }
                    large.BeginAnimation(OpacityProperty, null);
                    large.Opacity = 0.4;
                    Ui.To(large, OpacityProperty, 1, 180);
                }
            }
            Fix(largePlace, lx, ly);
        }

        static void Fix(TranslateTransform t, double x, double y)
        {
            t.BeginAnimation(TranslateTransform.XProperty, null);
            t.BeginAnimation(TranslateTransform.YProperty, null);
            t.X = x;
            t.Y = y;
        }

        Cell Make()
        {
            Cell c = new Cell { All = new Pane(cw, ch, 14) { Cursor = Cursors.Hand, Background = Ui.Clear } };
            c.All.RenderTransform = c.Place;
            // The pointer only marks it. If it grew at once, it would run away from under the pointer.
            c.All.MouseEnter += delegate { if (Shell.MouseMoved && c.All.IsHitTestVisible) Point(games.IndexOf(c.All.Game)); };
            Ui.OnHover(c.All, on => c.All.Over = on);
            Ui.OnClick(c.All, () => { Point(games.IndexOf(c.All.Game)); Accept(); });
            wall.Children.Insert(0, c.All);
            return c;
        }

        void Point(int i)
        {
            if (i < 0) return;
            bool was = head || Bar.Active;
            Bar.SetActive(false);
            head = false;
            if (i != at) { at = i; Tell(); }
            Paint();
            if (was) S.UpdateHints();
        }

        void Go(int to)
        {
            at = big = to;
            Lay(true);
            Tell();
        }

        void Tell()
        {
            Game g = Chosen;
            if (!S.IsFront(this)) return;
            S.Focus(g, true);
            Behind(g == null ? null : Shell.PictureOf(g));
        }

        protected override void Paint()
        {
            bool on = !Bar.Active, wallOn = on && !head;
            for (int i = 0; i < chips.Count; i++) { chips[i].Mark(i < filters.Count && filters[i] == filter); chips[i].On = on && head && i == chip; }
            if (large != null) large.On = wallOn && at == big;
            Game now = Chosen;
            foreach (KeyValuePair<Game, Cell> c in live) c.Value.All.On = wallOn && at != big && c.Key == now;
        }

        protected override void Accept()
        {
            if (!head) { if (Chosen != null) Open(Chosen); return; }
            if (chip < filters.Count) { Filter(chip); return; }
            S.Settings.Sort = LibraryScreen.Sorts[(Array.IndexOf(LibraryScreen.Sorts, S.Settings.Sort) + 1) % LibraryScreen.Sorts.Length];
            S.Store.SaveSettings();
            Again();
        }

        void Filter(int n) { filter = filters[n]; chip = n; Again(); }
        void Again() { S.Audio.Play(Sfx.Tab); games = new List<Game>(); at = big = top = 0; Refresh(); S.UpdateHints(); }

        protected override void Turn(int d)
        {
            int n = filters.IndexOf(filter) + d;
            if (n < 0 || n >= filters.Count) return;
            head = false;
            Bar.SetActive(false);
            Filter(n);
        }

        protected override bool Step(Nav n)
        {
            if (head)
            {
                int to = chip + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
                if (n == Nav.Down && games.Count > 0) { head = false; return true; }
                if (to == chip || to < 0 || to >= chips.Count) return false;
                chip = to;
                return true;
            }
            int go = at;
            if (n == Nav.Left) go--;
            else if (n == Nav.Right) go++;
            else if (n == Nav.First) go = 0;
            else if (n == Nav.Last) go = games.Count - 1;
            else if (n == Nav.Down) { if (at / cols < (games.Count - 1) / cols) go = Math.Min(games.Count - 1, at + cols); }
            else if (n == Nav.Up) { if (at < cols) { head = true; chip = Math.Max(0, filters.IndexOf(filter)); return true; } go = at - cols; }
            if (go == at || go < 0 || go >= games.Count) return false;
            Go(go);
            return true;
        }

        public override void OnWheel(int d)
        {
            Bar.SetActive(false);
            head = false;
            int go = d > 0 ? at - cols : Math.Min(games.Count - 1, at + cols);
            if (go < 0 || go == at || go / cols == at / cols) return;
            S.Audio.Play(Sfx.Move);
            Go(go);
            Paint();
        }

        public override void OnNav(Nav n)
        {
            Game g = Chosen;
            if (n == Nav.Filter) { head = false; Filter((filters.IndexOf(filter) + 1) % filters.Count); }
            else if (n == Nav.Play) { if (g != null) S.Launch(g); }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else base.OnNav(n);
        }

        public override bool OnText(string s) { return Typed(s); }
        public override void Shown() { head = false; Tell(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return games.Count; } }
        public int Filters { get { return filters.Count; } }
        public Pane Large { get { return large; } }
        public int InSight { get { return live.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Play, Lang.T("Play")), new Hint(Nav.Accept, head ? Lang.T("Select") : Lang.T("Details")), new Hint(Nav.NextTab, Lang.T("Filter")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")) }; } }
    }

    // ------------------------------------------------------------ Store

    /// <summary>The store: the first offer as tall as the page, the others as a wall of wide pictures.</summary>
    public class TileStore : TilePage
    {
        const int Fit = 9;
        readonly List<Choice> tabs = new List<Choice>();
        readonly List<Pane> offers = new List<Pane>();
        readonly Pane main = new Pane(560, Board.Down);
        readonly TextBlock title = Eve.Bold("", 54), words = Eve.Para(20, 29, 500, 3), price = Eve.Bold("", 38), old = Bits.Quiet("", 24), less = Eve.Bold("", 34);
        readonly Border badge;
        readonly Pill open;
        List<StoreItem> items = new List<StoreItem>();
        int part, first, asked;

        public TileStore(Shell s) : base(s, "Store")
        {
            for (int i = 0; i < StoreScreen.Names.Length; i++)
            {
                int n = i;
                Choice c = new Choice(294, 66, Lang.T(StoreScreen.Names[i]), null, true);
                tabs.Add(c);
                B.Spot(c, 638 + i * 308, Board.Y0, () => { if (n != part) { S.Audio.Play(Sfx.Tab); Part(n); } });
            }
            old.TextDecorations = TextDecorations.Strikethrough;
            old.Margin = new Thickness(18, 6, 0, 0);
            price.Margin = new Thickness(20, 0, 0, 3);
            less.Foreground = Ui.Dark;
            badge = new Border { Background = Ui.Ring, CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 4, 18, 9), Child = less };
            open = new Pill(null, Lang.T("Open in Steam"), () => Buy(first)) { First = true };
            open.Evening(64, 21, 32);
            words.Foreground = Ui.White;
            title.HorizontalAlignment = words.HorizontalAlignment = HorizontalAlignment.Left;
            words.Margin = new Thickness(2, 10, 0, 26);
            StackPanel all = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(34, 0, 0, 46) };
            all.Children.Add(title);
            all.Children.Add(words);
            all.Children.Add(Ui.Row(open, price, old));
            main.Deep();
            main.In.Children.Add(all);
            main.Put(badge, 28, 28);
            Children.Add(Bar);
            Part(0);
        }

        void Part(int n)
        {
            part = n;
            int mine = ++asked;
            for (int i = 0; i < tabs.Count; i++) tabs[i].Mark(i == n);
            items = Feeds.Kept1(StoreScreen.Keys[n]) ?? new List<StoreItem>();
            first = 0;
            Build(items.Count == 0 ? Lang.T("Loading...") : null);
            Net.Later("Store", () => Feeds.Store(StoreScreen.Keys[n]), r =>
            {
                if (mine != asked) return;
                bool same = r != null && items.Count > 0 && r.Count == items.Count && r[0].Id == items[0].Id;
                items = r ?? new List<StoreItem>();
                if (!same) Build(items.Count > 0 ? null : Lang.T(Net.Why("The store could not be loaded. Check your connection and try again.")));
            });
        }

        void Build(string message)
        {
            bool atTabs = B.Now is Choice;
            foreach (Pane p in offers) B.Remove(p);
            offers.Clear();
            B.Remove(main);
            if (B.Children.Contains(main)) B.Children.Remove(main);
            B.Spot(main, Board.X0, Board.Y0, () => Buy(first));
            StoreItem x = first < items.Count ? items[first] : null;
            Eve.Titled(title, x == null ? message ?? "" : x.Name, 492, 54, 44, 36);
            words.Text = Lang.Name(x == null ? "" : x.About ?? "");
            Ui.Quote(words);
            words.Visibility = words.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            open.Visibility = x == null ? Visibility.Collapsed : Visibility.Visible;
            price.Text = x == null ? "" : Lang.Number(Lang.Maybe(x.Price));
            old.Text = x != null && x.Discount > 0 ? Lang.Number(x.OldPrice) : "";
            badge.Visibility = x != null && x.Discount > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (x != null) less.Text = Lang.Number("-" + x.Discount + "%");
            main.Bare();
            if (x != null) main.Web(new[] { x.Tall, x.Hero, x.Image }, x.Name, false);

            double high = (Board.Down - 80 - 42) / 4;
            for (int i = 0; i < Fit - 1 && first + 1 + i < items.Count; i++)
            {
                int n = first + 1 + i, line = i / 2;
                bool wide = (line + i) % 2 == 0;
                StoreItem o = items[n];
                double left = i % 2 == 0 ? 638 : 638 + (wide ? 478 : 726) + 14;
                Pane p = new Pane(wide ? 726 : 478, high);
                TextBlock cost = Eve.Bold(Lang.Number(Lang.Maybe(o.Price)), 22);
                cost.Measure(new Size(400, 60));
                p.Say(o.Name, null, 21).Inset(22, 22, 40 + cost.DesiredSize.Width).Web(new[] { o.Hero, o.Broad, o.Image }, o.Name, false);
                p.In.Children.Add(Ui.At(cost, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 22, 23));
                if (o.Discount > 0)
                {
                    TextBlock t = Eve.Bold(Lang.Number("-" + o.Discount + "%"), 17);
                    t.Foreground = Ui.Dark;
                    p.Put(new Border { Background = Ui.Ring, CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 2, 9, 5), Child = t }, 18, 16);
                }
                p.Number = n;
                B.Spot(p, left, Board.Y0 + 80 + line * (high + 14), () => Buy(n));
                offers.Add(p);
            }
            B.Choose(atTabs ? tabs[part] : main);
            Told();
            Paint();
        }

        void Buy(int n)
        {
            if (n >= items.Count) return;
            S.Audio.Play(Sfx.Open);
            S.OpenStorePage(items[n].Id);
        }

        int At { get { return B.Now != null && offers.Contains(B.Now) ? B.Now.Number : first; } }

        protected override void Told()
        {
            if (!S.IsFront(this)) return;
            StoreItem x = At < items.Count ? items[At] : null;
            string f = x == null ? null : Net.Kept(x.Hero) ?? Net.Kept(x.Broad) ?? Net.Kept(x.Image);
            if (f != null || x == null) { Behind(f); return; }
            int mine = asked;
            Net.Later("Picture", () => Net.Picture(x.Broad ?? x.Image), p => { if (mine == asked && p != null && At < items.Count && items[At] == x) Behind(p); });
        }

        protected override bool Flip(int d)
        {
            int to = first + d * Fit;
            if (to < 0 || to >= items.Count) return false;
            first = to;
            B.Choose(main);
            Build(null);
            return true;
        }

        protected override void Turn(int d)
        {
            int n = part + d;
            if (n < 0 || n >= tabs.Count) return;
            S.Audio.Play(Sfx.Tab);
            Bar.SetActive(false);
            if (B.Now is Choice) B.Choose(tabs[n]);
            Part(n);
        }

        public override void Shown() { S.Focus(null); Told(); base.Shown(); }
        public override bool OnText(string s) { return Typed(s); }

        /// <summary>For the self-test.</summary>
        public int Offers { get { return items.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, B.Now is Choice ? Lang.T("Select") : Lang.T("Open in Steam")), new Hint(Nav.NextTab, Lang.T("Next section")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Apps

    /// <summary>The apps along the bottom, the chosen one large above them, and beside it the games it plays.</summary>
    public class TileApps : TilePage
    {
        const double Side = (Board.Down - 28) / 3, Broad = (Board.Across - 70) / 6;
        readonly List<Pane> apps = new List<Pane>();
        readonly List<TextBlock> names = new List<TextBlock>();
        readonly List<Pane> covers = new List<Pane>();
        readonly List<UIElement> parts = new List<UIElement>();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly Canvas row = new Canvas();
        List<Game> all = new List<Game>();
        Pane main;
        int at, first, seen, line, fit;
        double coverTop, coverHigh;

        public TileApps(Shell s) : base(s, "Apps")
        {
            Children.Add(Bar);
            Refresh();
        }

        Game App { get { return at < all.Count ? all[at] : null; } }

        public override void Refresh()
        {
            base.Refresh();
            Game keep = App;
            bool below = B.Now != null && apps.Contains(B.Now);
            all = S.VisibleGames().Where(g => g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
            int i = keep == null ? -1 : all.IndexOf(keep);
            at = i >= 0 ? i : Math.Max(0, Math.Min(at, all.Count - 1));
            B.Clear();
            apps.Clear();
            names.Clear();
            parts.Clear();
            covers.Clear();
            seen = Math.Min(6, all.Count + 1);
            for (int n = 0; n <= all.Count; n++) AddApp(n);
            Sight();
            Show();
            B.Choose(below ? apps[at] : main);
            Told();
            Paint();
        }

        void AddApp(int n)
        {
            Game g = n < all.Count ? all[n] : null;
            Pane p = new Pane(Broad, Side, 30) { Number = n, Game = g };
            FrameworkElement icon = g == null ? (FrameworkElement)Ui.Icon(Glyph.Add, 50, Ui.White) : Face(g, 112);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            p.In.Children.Add(Ui.At(new Grid { Width = 120, Height = 120, Children = { icon } }, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 56, 0, 0));
            TextBlock t = Eve.Bold(g == null ? Lang.T("Add an app") : Lang.Name(g.Title), 21);
            t.MaxWidth = Broad - 36;
            p.In.Children.Add(Ui.At(t, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 200, 0, 0));
            names.Add(t);
            B.Spot(p, 0, Board.Y0 + 2 * (Side + 14), () => { if (g == null) S.AddProgram(true); else { S.Audio.Play(Sfx.Open); S.Launch(g); } });
            apps.Add(p);
        }

        /// <summary>Six are on the page at most.</summary>
        void Sight()
        {
            int now = B.Now != null && apps.Contains(B.Now) ? B.Now.Number : at;
            first = Math.Max(0, Math.Min(Math.Max(Math.Min(first, now), now - 5), Math.Max(0, apps.Count - 6)));
            for (int i = 0; i < apps.Count; i++)
            {
                Pane p = apps[i];
                p.Where = new Rect(Board.X0 + (i - first) * (Broad + 14), Board.Y0 + 2 * (Side + 14), Broad, Side);
                Canvas.SetLeft(p, p.Where.X);
                p.Visibility = i >= first && i < first + 6 ? Visibility.Visible : Visibility.Hidden;
            }
        }

        /// <summary>The icon of an app as it is, or its cover with round corners.</summary>
        internal static Border Face(Game g, double size)
        {
            Border b = Ui.Unmirrored(new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.24), VerticalAlignment = VerticalAlignment.Center });
            string path = g.CoverPath;
            TextBlock letter = Eve.Bold(g.Title.Length > 0 ? g.Title.Substring(0, 1).ToUpperInvariant() : "", size * 0.45);
            letter.HorizontalAlignment = HorizontalAlignment.Center;
            b.Background = Tints.Track;
            b.Child = letter;
            Images.Load(path, 256, p =>
            {
                if (p == null) return;
                b.Child = null;
                if (path.EndsWith("_icon.png"))
                {
                    b.Background = Ui.Clear;
                    Image i = new Image { Source = p, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                    b.Child = i;
                    return;
                }
                ImageBrush k = new ImageBrush(p) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
                k.Freeze();
                b.Background = k;
            });
            return b;
        }

        /// <summary>The games on this PC that an emulator plays.</summary>
        List<Game> Of(Game app, out EmulatorDef def) { return Of(S, app, out def); }
        internal static List<Game> Of(Shell S, Game app, out EmulatorDef def)
        {
            EmulatorDef d = def = app == null ? null : Emulators.Of(app);
            if (d == null) return new List<Game>();
            return S.VisibleGames().Where(g => !g.IsApp && d.Platforms.Contains(g.Platform)).Where(g => { Emulator e = Emulators.Choose(g); return e == null || e.Def.Id == d.Id; }).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
        }

        static readonly Brush Blue = Steel();
        static Brush Steel()
        {
            LinearGradientBrush b = new LinearGradientBrush(Color.FromArgb(210, 52, 70, 96), Color.FromArgb(210, 18, 26, 40), 60);
            b.Freeze();
            return b;
        }

        /// <summary>What there is about the chosen app: the large tile, its games, and what was last played with it.</summary>
        void Show()
        {
            foreach (UIElement e in parts) { Pane p = e as Pane; if (p != null) B.Remove(p); else B.Children.Remove(e); }
            foreach (Pane p in covers) B.Spots.Remove(p);
            parts.Clear();
            covers.Clear();
            line = 0;
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            slide.Y = 0;
            Game g = App;
            EmulatorDef def;
            List<Game> l = Of(g, out def);
            double wide = 2 * Broad + 14, tall = 2 * Side + 14;

            main = new Pane(wide, tall, 34) { Game = g };
            main.Fill(Blue);
            FrameworkElement icon = g == null ? (FrameworkElement)Ui.Icon(Glyph.Add, 110, Ui.White) : Face(g, 230);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            main.In.Children.Add(Ui.At(new Grid { Width = 236, Height = 236, Children = { icon } }, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 92, 0, 0));
            TextBlock name = Eve.Bold("", 52);
            Eve.Titled(name, g == null ? Lang.T("Add an app") : g.Title, wide - 60, 52, 40, 32);
            name.TextWrapping = TextWrapping.NoWrap;
            main.In.Children.Add(Ui.At(name, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 350 + (52 - name.FontSize) * 0.6, 0, 0));
            TextBlock info = Bits.Quiet(g == null ? "" : def != null ? Lang.Name(string.Join(", ", def.Platforms.Take(3).Select(Lang.Maybe))) + (l.Count > 0 ? "  \u00B7  " + Lang.Games(l.Count) : "") : Lang.T("Last opened") + "  \u00B7  " + g.LastPlayedText, 20);
            info.MaxWidth = wide - 60;
            main.In.Children.Add(Ui.At(info, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 422, 0, 0));
            Pill open = new Pill(g == null ? Glyph.Add : Glyph.Play, g == null ? Lang.T("Add an app") : Lang.T(S.IsRunning(g) ? "Resume" : "Open"), () => { if (g == null) S.AddProgram(true); else S.Launch(g); }) { First = true };
            open.Evening(64, 21, 32);
            StackPanel buttons = Ui.Row(open);
            if (g != null)
            {
                Pill options = new Pill(null, Lang.T("Options"), () => S.GameMenu(g)) { Margin = new Thickness(14, 0, 0, 0) };
                options.Evening(64, 21, 32);
                buttons.Children.Add(options);
            }
            main.In.Children.Add(Ui.At(buttons, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 478, 0, 0));
            B.Spot(main, Board.X0, Board.Y0, () => { if (g == null) S.AddProgram(true); else { S.Audio.Play(Sfx.Open); S.Launch(g); } });
            parts.Add(main);

            double x = Board.X0 + wide + 14, gw = Board.Across - wide - 14;
            Pane box = B.Put(new Pane(gw, tall), x, Board.Y0);
            parts.Add(box);
            TextBlock head = Eve.Bold(g == null ? Lang.T("Add an app") : l.Count > 0 ? Lang.F("Games in {0}", Lang.Name(g.Title)) : Lang.Name(g.Title), 25);
            head.MaxWidth = gw - 60;
            box.Put(head, 29, 23);
            if (l.Count == 0)
            {
                TextBlock say = Eve.Para(20, 30, 700, 5);
                say.Text = g == null ? Lang.T("Pick any program or shortcut, or drop files onto this window.") : g.Description != null ? Lang.Name(g.Description) : def != null ? Lang.T("No games for it yet. Add their folder in Settings.") : "";
                Ui.Quote(say);
                say.HorizontalAlignment = HorizontalAlignment.Left;
                box.Put(say, 30, 74);
                if (g != null && def == null)
                {
                    box.Low(Bits.Quiet(Lang.T("Playtime"), 19), 30, 116);
                    box.Low(Eve.Bold(Lang.PlayTime(g.TotalSeconds), 48), 29, 40);
                }
            }
            else
            {
                fit = (int)HomeScreen.Sized(S.Settings, 6, 4, 3);
                double cw = (gw - 60 - 20 * (fit - 1)) / fit;
                coverHigh = cw * 1.44;
                coverTop = Board.Y0 + 84;
                row.Children.Clear();
                row.RenderTransform = slide;
                Canvas clip = new Canvas { Width = gw - 16, Height = tall - 74 - 9, ClipToBounds = true };
                if (row.Parent != null) ((Canvas)row.Parent).Children.Remove(row);
                clip.Children.Add(row);
                B.Put(clip, x + 8, coverTop - 10);
                parts.Add(clip);
                for (int i = 0; i < l.Count; i++)
                {
                    Game one = l[i];
                    Pane c = new Pane(cw, coverHigh, 14).Show(one, null, 17);
                    double left = 22 + i % fit * (cw + 20), low = 10 + i / fit * (coverHigh + 20);
                    Canvas.SetLeft(c, left);
                    Canvas.SetTop(c, low);
                    c.Number = i;
                    c.Run = () => Open(one);
                    c.Cursor = Cursors.Hand;
                    c.Background = Ui.Clear;
                    c.Where = new Rect(x + 8 + left, coverTop - 10 + low, cw, coverHigh);
                    c.MouseEnter += delegate { if (Shell.MouseMoved) { B.Choose(c); B.Moved(true); } };
                    Ui.OnHover(c, on => c.Over = on);
                    Ui.OnClick(c, () => { B.Choose(c); Open(one); });
                    row.Children.Add(c);
                    covers.Add(c);
                    B.Spots.Add(c);
                }
            }

            double from = seen * (Broad + 14), rest = Board.Across - from;
            if (rest < 250) return;
            Game last = l.Count > 0 ? l[0] : g;
            if (last == null || last.LastPlayed <= 0) return;
            Pane tint = new Pane(rest, Side, 24, Pane.Kind.Tint) { Game = last };
            tint.Put(Bits.Quiet(Lang.T("Last used"), 19, true), 27, 22);
            TextBlock title = Eve.Bold("", 32);
            Eve.Titled(title, last.Title, rest - 54, 32, 26);
            tint.Put(title, 27, 62);
            TextBlock when = Bits.Quiet(last.LastPlayedText + (last.LastSession > 0 ? Lang.T(", ") + Lang.PlayTime(last.LastSession) : ""), 18, true);
            when.MaxWidth = rest - 54;
            tint.Low(when, 27, 28);
            B.Spot(tint, Board.X0 + from, Board.Y0 + 2 * (Side + 14), () => Open(last));
            parts.Add(tint);
        }

        protected override void Told()
        {
            Pane p = B.Now;
            int k = apps.IndexOf(p);
            if (k >= 0 && k != at) { at = k; Show(); }
            if (k >= 0) Sight();
            if (covers.Contains(p))
            {
                int now = p.Number / fit;
                if (S.LastInput != PadKind.Mouse && now != line) { double by = (now - line) * (coverHigh + 20); line = now; Ui.To(slide, TranslateTransform.YProperty, -line * (coverHigh + 20), 240); foreach (Pane c in covers) c.Where = new Rect(c.Where.X, c.Where.Y - by, c.Where.Width, c.Where.Height); }
            }
            if (!S.IsFront(this)) return;
            Game g = p != null && covers.Contains(p) ? p.Game : App;
            S.Focus(g);
            EmulatorDef def;
            Game with = Of(App, out def).FirstOrDefault(x => Shell.PictureOf(x) != null);
            Behind(p != null && covers.Contains(p) ? Shell.PictureOf(p.Game) : with != null ? Shell.PictureOf(with) : g != null ? g.HeroPath : null);
        }

        protected override void Paint()
        {
            base.Paint();
            for (int i = 0; i < apps.Count; i++) { apps[i].Open = i == at; names[i].Foreground = i == at ? Ui.Dark : Ui.White; }
        }

        protected override bool Step(Nav n)
        {
            // Those further along the row, and the covers, are not all in sight.
            int k = apps.IndexOf(B.Now), to = k + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (k >= 0 && to != k && to >= 0 && to < apps.Count) { B.Choose(apps[to]); B.Moved(false); return true; }
            if (k >= 0 && n == Nav.Up) { B.Choose(main); B.Moved(false); return true; }
            if (B.Now == main && n == Nav.Down) { B.Choose(apps[at]); B.Moved(false); return true; }
            int c = covers.IndexOf(B.Now);
            if (c >= 0 && n == Nav.Down && c / fit < (covers.Count - 1) / fit) { B.Choose(covers[Math.Min(covers.Count - 1, c + fit)]); B.Moved(false); return true; }
            if (c >= 0 && n == Nav.Down) { B.Choose(apps[at]); B.Moved(false); return true; }
            if (c >= 0 && n == Nav.Up) { if (c < fit) return false; B.Choose(covers[c - fit]); B.Moved(false); return true; }
            if (B.Now == main && n == Nav.Right && covers.Count > 0) { B.Choose(covers[line * fit]); B.Moved(false); return true; }
            return B.Step(n);
        }

        public override void OnWheel(int d)
        {
            int last = covers.Count == 0 ? 0 : (covers.Count - 1) / fit, to = Math.Max(0, Math.Min(last, line - d));
            if (to == line) return;
            double by = (to - line) * (coverHigh + 20);
            line = to;
            S.Audio.Play(Sfx.Move);
            Ui.To(slide, TranslateTransform.YProperty, -line * (coverHigh + 20), 240);
            foreach (Pane c in covers) c.Where = new Rect(c.Where.X, c.Where.Y - by, c.Where.Width, c.Where.Height);
        }

        protected override void Turn(int d) { S.Audio.Play(Sfx.Tab); S.Go(d < 0 ? "Games" : "Library"); }

        public override void OnNav(Nav n)
        {
            Game g = B.Now == null ? null : B.Now.Game;
            if (n == Nav.Play) { if (g != null) S.Launch(g); }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else base.OnNav(n);
        }

        public override bool OnText(string s) { return Typed(s); }
        public override void Shown() { B.Choose(main); Told(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return apps.Count; } }
        public Game Chosen { get { return App; } }
        public int Games { get { return covers.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, B.Now != null && covers.Contains(B.Now) ? Lang.T("Details") : Lang.T("Open")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Search

    /// <summary>Search: a light field with the letters under it, and what fits as pictures, the best one large.</summary>
    public class TileSearch : TilePage
    {
        const int Fit = 7;
        const double Top1 = 214, Half = 248; // where the found ones start, and a small one beside the large
        readonly Pane field = new Pane(1040, 82, 28), main = new Pane(1182, 2 * Half + 14);
        readonly List<Pane> hits = new List<Pane>();
        readonly TextBlock typed = Eve.Bold("", 34), count = Bits.Quiet("", 18), label = Bits.Quiet("", 19), title = Eve.Bold("", 56), none = Eve.Para(24, 34, 760, 3);
        readonly Pill play, details;
        readonly PopKeys keys;
        readonly RotateTransform arrow;
        List<Game> found = new List<Game>();
        string text = "";
        int first;
        bool plain; // nothing fits, or nothing is typed: the latest games are there

        public TileSearch(Shell s, string start) : base(s, "Search")
        {
            field.Open = true;
            TextBlock glass = Ui.Icon(Glyph.Search, 26, Ui.Dark);
            field.In.Children.Add(Ui.At(glass, HorizontalAlignment.Left, VerticalAlignment.Center, 30, 0, 0, 0));
            typed.Foreground = Ui.Dark;
            count.Foreground = Ui.Dark;
            count.Opacity = 0.7;
            typed.MaxWidth = 730;
            field.In.Children.Add(Ui.At(typed, HorizontalAlignment.Left, VerticalAlignment.Center, 80, 0, 0, 5));
            field.In.Children.Add(Ui.At(count, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 84, 2));
            field.In.Children.Add(Ui.At(Typing.Arrow(Ui.Dark, out arrow), HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 32, 0));
            B.Spot(field, 440, Board.Y0, () => Keys(!keys.Open));
            main.Deep();
            main.In.Children.Add(new Border { Background = Tints.Side, Opacity = 0.75, CornerRadius = new CornerRadius(24), IsHitTestVisible = false });
            StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(34, 0, 0, 40) };
            label.Foreground = Tints.Words;
            title.HorizontalAlignment = label.HorizontalAlignment = none.HorizontalAlignment = HorizontalAlignment.Left;
            words.Children.Add(label);
            words.Children.Add(title);
            main.In.Children.Add(words);
            none.Foreground = Ui.White;
            main.In.Children.Add(Ui.At(none, HorizontalAlignment.Left, VerticalAlignment.Top, 34, 32, 0, 0));
            play = new Pill(Glyph.Play, Lang.T("Play"), () => { if (main.Game != null) S.Launch(main.Game); }) { First = true };
            details = new Pill(null, Lang.T("Details"), () => { if (main.Game != null) Open(main.Game); }) { Margin = new Thickness(14, 0, 0, 0) };
            play.Evening(64, 21, 32);
            details.Evening(64, 21, 32);
            main.In.Children.Add(Ui.At(Ui.Row(play, details), HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 34, 34));
            B.Spot(main, Board.X0, Top1, () => { if (main.Game != null) Open(main.Game); });
            double low = Top1 + 2 * Half + 28, w4 = (Board.Across - 3 * 14) / 4.0;
            for (int i = 0; i < Fit - 1; i++)
            {
                Pane p = i < 2 ? new Pane(596, Half) : new Pane(w4, Board.Y0 + Board.Down - low);
                B.Spot(p, i < 2 ? 1260 : Board.X0 + (i - 2) * (w4 + 14), i < 2 ? Top1 + i * (Half + 14) : low, () => { if (p.Game != null) Open(p.Game); });
                hits.Add(p);
            }
            keys = new PopKeys(false, Press) { Changed = Opened, Taken = () => { Bar.SetActive(false); Paint(); } };
            Canvas.SetLeft(keys, (1920 - PopKeys.Wide) / 2);
            Canvas.SetTop(keys, low - 2);
            Panel.SetZIndex(keys, 20);
            B.Children.Add(keys);
            Children.Add(Bar);
            text = start ?? "";
            Find();
            B.Choose(text.Length > 0 ? main : field);
        }

        /// <summary>For the self-test.</summary>
        public PopKeys Board2 { get { return keys; } }

        void Keys(bool open)
        {
            if (open == keys.Open) return;
            S.Audio.Play(open ? Sfx.Open : Sfx.Back);
            keys.Pop(open, S.Settings.Motion);
        }

        /// <summary>The small games make room for the keyboard, and come back when it is gone.</summary>
        void Opened()
        {
            Ui.To(arrow, RotateTransform.AngleProperty, keys.Open ? 180 : 0, 260);
            for (int i = 2; i < hits.Count; i++) { hits[i].IsHitTestVisible = !keys.Open; Ui.To(hits[i], OpacityProperty, keys.Open ? 0 : 1, 200); }
            Told();
            Paint();
            S.UpdateHints();
        }

        void Press(int n)
        {
            if (n == PopKeys.Done) { B.Choose(main); Keys(false); return; }
            string was = text;
            text = Typing.Pressed(text, n);
            if (text == was) return;
            S.Audio.Play(Sfx.Move);
            Find();
        }

        public Game Chosen { get { Pane p = B.Now; return p != null && p.Game != null && p.Visibility == Visibility.Visible ? p.Game : main.Game; } }
        public List<Game> Found { get { return found; } }
        public bool Plain { get { return plain; } }

        void Find()
        {
            string s = text.Trim();
            List<Game> all = S.VisibleGames().ToList();
            found = Typing.Find(all, s, Fit, out plain);
            first = 0;
            typed.Text = text.Length == 0 ? Lang.T("Type to search") : Lang.Name(text + "|");
            typed.Opacity = text.Length == 0 ? 0.6 : 1;
            typed.FontSize = text.Length == 0 ? 24 : 34;
            count.Text = plain ? "" : Lang.Games(found.Count);
            none.Text = plain && s.Length > 0 ? Lang.F("Nothing matches \u201C{0}\u201D.", s) : "";
            Typing.Quiet(keys, all, s);
            Show();
        }

        void Show()
        {
            Game g = first < found.Count ? found[first] : null;
            label.Text = Lang.T(plain ? "Your latest games" : first == 0 ? "Best match" : "Also found");
            Eve.Titled(title, g == null ? "" : g.Title, 700, 56, 46, 38);
            play.Visibility = details.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            if (g != null) { main.Show(g).Say(null, null); play.Caption = Lang.T(g.IsApp ? "Open" : S.IsRunning(g) ? "Resume" : "Play"); } else { main.Game = null; main.Bare(); }
            for (int i = 0; i < hits.Count; i++)
            {
                Game x = first + 1 + i < found.Count ? found[first + 1 + i] : null;
                hits[i].Visibility = x == null ? Visibility.Hidden : Visibility.Visible;
                if (x == null) hits[i].Game = null; else hits[i].Show(x, Bits.From(x), 21, true);
            }
            if (B.Now != null && B.Now.Visibility != Visibility.Visible) B.Choose(main);
            Told();
            Paint();
            S.UpdateHints();
        }

        protected override void Told()
        {
            if (!S.IsFront(this)) return;
            Game g = keys.Open ? main.Game : Chosen;
            S.Focus(g, true);
            Behind(g == null ? null : Shell.PictureOf(g));
        }

        protected override void Paint() { B.Paint(!Bar.Active && !keys.Open); keys.Paint(!Bar.Active && keys.Open); }

        protected override bool Step(Nav n)
        {
            if (!keys.Open) return base.Step(n);
            if (keys.Step(n)) return true;
            if (n != Nav.Up) return false;
            B.Choose(main); // up and out of it: to what was found
            Keys(false);
            return false;
        }

        protected override void Accept() { if (keys.Open) keys.Press(); else base.Accept(); }

        protected override bool Flip(int d)
        {
            if (keys.Open) return false;
            int to = first + d * Fit;
            if (to < 0 || to >= found.Count) return false;
            first = to;
            B.Choose(main);
            Show();
            return true;
        }

        protected override void Leave()
        {
            if (keys.Open) { Keys(false); return; }
            if (text.Length == 0) { S.GoBack(); return; }
            text = "";
            S.Audio.Play(Sfx.Back);
            B.Choose(field);
            Find();
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Search) { Bar.SetActive(false); B.Choose(field); Keys(!keys.Open); Paint(); }
            else if (n == Nav.Play) { if (keys.Open) Press(PopKeys.Space); else if (Chosen != null) S.Launch(Chosen); }
            else if (n == Nav.Options) { if (keys.Open) Press(PopKeys.Delete); else if (Chosen != null) S.GameMenu(Chosen); }
            else base.OnNav(n);
        }

        public override bool TextMode { get { return true; } }
        public override bool OnText(string s)
        {
            string was = text;
            text = Typing.Typed(text, s);
            if (text == was) return true;
            Bar.SetActive(false);
            B.Choose(main);
            S.Audio.Play(Sfx.Move);
            keys.Pop(false, S.Settings.Motion); // there is a real one
            Find();
            return true;
        }

        public override void Shown() { Told(); base.Shown(); }
        public override void Refresh() { base.Refresh(); int keep = first; Find(); if (keep > 0 && keep < found.Count) { first = keep; Show(); } }

        public override Hint[] Hints
        {
            get
            {
                if (keys.Open) return new[] { new Hint(Nav.Accept, Lang.T("Type")), new Hint(Nav.Options, Lang.T("Delete")), new Hint(Nav.Back, Lang.T("Close")) };
                bool game = B.Now != null && B.Now.Game != null;
                List<Hint> l = new List<Hint> { new Hint(Nav.Accept, game ? Lang.T("Details") : Lang.T("Keyboard")) };
                if (S.UsingPad) l.Add(new Hint(Nav.Play, Lang.T("Play")));
                l.Add(new Hint(Nav.Options, Lang.T("Options")));
                l.Add(new Hint(Nav.Back, text.Length > 0 ? Lang.T("Clear") : Lang.T("Back")));
                return l.ToArray();
            }
        }
    }

    // ------------------------------------------------------------ One game

    /// <summary>One game's page: its picture clean on the largest tile, and round it what you can do and what there is to know.</summary>
    public class TileGame : BoardGame
    {
        readonly Shell S;
        readonly Board board = new Board();
        readonly TextBlock title = Eve.Bold("", 44), about = Eve.Para(19, 28, 440, 4), from = Bits.Quiet("", 18);
        readonly DayClock clock;
        readonly PlayerTag tag;
        readonly Pane play, time, won, song;
        readonly List<Pane> small = new List<Pane>();
        TextBlock songName;
        int ticket;
        string sung = "?";

        public TileGame(Shell s, Game g)
        {
            S = s;
            Game = g;
            Children.Add(board);
            Avatar face = new Avatar(s, 44) { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(0) };
            TextBlock who = Eve.Bold(Lang.Name(s.PlayerName), 23);
            tag = new PlayerTag(who, 15) { Margin = new Thickness(14, -3, 0, 0) };
            Children.Add(Ui.At(Ui.Row(face, tag), HorizontalAlignment.Left, VerticalAlignment.Top, 64, 34, 0, 0));
            clock = new DayClock(s, 21, Ui.Normal, 14);
            Children.Add(Ui.At(clock, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 32, 64, 0));
            TextBlock word = Eve.Bold(Lang.T("Back"), 21);
            word.Margin = new Thickness(12, -4, 0, 0);
            Border back = new Border { Child = Ui.Row(Ui.Icon(Glyph.Back, 19, Ui.White), word), Padding = new Thickness(20, 9, 22, 9), CornerRadius = new CornerRadius(17), Background = Ui.Clear, Cursor = Cursors.Hand };
            Ui.OnHover(back, on => back.Background = on ? (Brush)Ui.Panel : Ui.Clear);
            Ui.OnClick(back, () => S.GoBack());
            Children.Add(Ui.At(back, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 32, 0, 0));

            Pane text = board.Put(new Pane(500, 300), Board.X0, Board.Y0);
            title.HorizontalAlignment = about.HorizontalAlignment = HorizontalAlignment.Left;
            about.Margin = new Thickness(1, 8, 0, 0);
            StackPanel words = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(30, 22, 0, 0), Children = { title, about } };
            text.In.Children.Add(words);
            from.MaxWidth = 440;
            text.Low(from, 31, 24);
            play = new Pane(500, 172, 28);
            board.Spot(play, Board.X0, Board.Y0 + 314, () => S.Launch(Game));
            time = board.Put(new Pane(500, 176, 24, Pane.Kind.Tint), Board.X0, Board.Y0 + 708);
            won = board.Spot(new Pane(820, 176), 578, Board.Y0 + 708, () => { if (won.Number > 0) S.OpenAchievements(Game); });
            song = board.Spot(new Pane(444, 176), 1412, Board.Y0 + 708, () => { if (!Game.IsApp) S.MusicMenu(Game); });
            board.Choose(play);
            board.Moved = pointer => Paint();
            Show();
        }

        /// <summary>For the self-test.</summary>
        public Board Board { get { return board; } }

        public override void Shown() { S.Evening.Show(Shell.PictureOf(Game) ?? Game.CoverPath, Vista.TilePage); Paint(); }

        public override void Tick() { clock.Tick(); tag.Tick(null, null); Song(); }

        public override void Show()
        {
            Game g = Game;
            int mine = ++ticket;
            bool running = S.IsRunning(g);
            Eve.Titled(title, g.Title, 440, 44, 36, 30);
            title.Measure(new Size(440, 300));
            about.Text = Lang.Name(g.Description ?? "");
            about.MaxHeight = title.DesiredSize.Height > title.LineHeight * 1.5 ? 28 * 4 + 3 : 28 * 5 + 3;
            Ui.Quote(about);
            from.Text = (string.IsNullOrEmpty(g.Developer) ? "" : Lang.Name(g.Developer) + "  \u00B7  ") + Bits.From(g);

            play.In.Children.Clear();
            play.Fill(Ui.Ring);
            TextBlock go = Eve.Bold(running ? Lang.T("Resume") : g.IsApp ? Lang.T("Open") : Lang.T("Play"), 56), arrow = Ui.Icon(Glyph.Play, 46, Ui.Dark);
            go.Foreground = Ui.Dark;
            go.Margin = new Thickness(32, 0, 0, 10);
            play.In.Children.Add(Ui.At(Ui.Row(Ui.Unmirrored(arrow), go), HorizontalAlignment.Left, VerticalAlignment.Center, 40, 0, 0, 0));

            int chosen = small.IndexOf(board.Now);
            foreach (Pane p in small) board.Remove(p);
            small.Clear();
            List<KeyValuePair<string, KeyValuePair<string, Action>>> l = new List<KeyValuePair<string, KeyValuePair<string, Action>>>();
            Action<string, string, Action> add = (i, t, a) => l.Add(new KeyValuePair<string, KeyValuePair<string, Action>>(i, new KeyValuePair<string, Action>(t, a)));
            if (running) add(Glyph.Close, Lang.T("Close game"), () => S.AskCloseGame());
            add(g.Favorite ? Glyph.HeartFull : Glyph.Heart, Lang.T("Favorite"), () => { S.Audio.Play(Sfx.Select); S.ToggleFavorite(Game); });
            add(Glyph.More, Lang.T("More"), () => S.GameMenu(Game));
            add(Glyph.Picture, Lang.T("Pictures"), () => S.PictureMenu(Game));
            double wide = (500 - 14.0 * (l.Count - 1)) / l.Count;
            for (int i = 0; i < l.Count; i++)
            {
                Pane p = new Pane(wide, 194);
                p.Put(Ui.Icon(l[i].Key, 33, i == l.Count - 3 && g.Favorite ? (Brush)Ui.Ring : Ui.White), 21, 28);
                p.Say(l[i].Value.Key, null, l.Count > 3 ? 16 : 19).Lines(2, 23);
                board.Spot(p, Board.X0 + i * (wide + 14), Board.Y0 + 500, l[i].Value.Value);
                small.Add(p);
            }
            if (chosen >= 0) board.Choose(small[Math.Min(chosen, small.Count - 1)]);
            if (board.Now == null) board.Choose(play);

            time.In.Children.Clear();
            time.Put(Bits.Quiet(Lang.T("Playtime"), 18, true), 28, 16);
            TextBlock long1 = Eve.Bold(g.TotalSeconds > 0 ? Lang.PlayTime(g.TotalSeconds) : "\u2013", 46);
            long1.MaxWidth = 446;
            time.Put(long1, 27, 48);
            time.Low(Bits.Quiet(Bits.LastPlayed(g), 17, true), 28, 22);
            Won(Achievements.Known(g));
            Achievements.Get(g, a => { if (mine == ticket) Won(a); });
            sung = "?";
            Song();
            Paint();
        }

        void Won(AchievementSet a)
        {
            int mine = ticket;
            bool some = a != null && a.All.Count > 0;
            won.Number = some ? 1 : 0;
            won.Cursor = some ? Cursors.Hand : Cursors.Arrow;
            won.In.Children.Clear();
            won.Put(Bits.Quiet(Lang.T(Game.Platform == "PlayStation 3" ? "Trophies" : "Achievements"), 18), 28, 16);
            if (!some) { won.Put(Bits.Quiet(Lang.T("None on this PC"), 24), 28, 60); return; }
            won.Put(Eve.Bold(Lang.F("{0} of {1}", a.Done, a.All.Count), 40), 27, 50);
            won.Low(Bits.Line(764, 8, (double)a.Done / a.All.Count), 28, 27);
            // The latest ones, and the next one that is still to win.
            List<Achievement> l = a.All.Where(x => x.Done).OrderByDescending(x => x.When).Take(4).ToList();
            l.AddRange(a.All.Where(x => !x.Done).Take(5 - l.Count));
            for (int i = 0; i < l.Count; i++)
            {
                Achievement x = l[i];
                Border b = new Border { Width = 62, Height = 62, CornerRadius = new CornerRadius(14), Background = x.Done ? (Brush)Tints.Glow : Tints.Track, Child = x.Done ? (UIElement)Cup.Draw(28, Ui.Ring) : Ui.Icon("\uE72E", 24, Ui.Soft) };
                Ui.Unmirrored(b);
                won.Put(b, 792 - (l.Count - i) * 74 + 12, 34);
                if (!x.Done || x.Icon == null) continue;
                Net.Later("Achievement picture", () => Achievements.Picture(x.Icon), f => { if (f != null && mine == ticket) Images.Load(f, 128, p => { if (p == null) return; ImageBrush k = new ImageBrush(p) { Stretch = Stretch.UniformToFill }; k.Freeze(); b.Background = k; b.Child = null; }); });
            }
        }

        void Song()
        {
            string now = Game.IsApp ? null : S.SongOf(Game);
            if (now == sung) return;
            sung = now;
            song.In.Children.Clear();
            song.Put(Bits.Quiet(Lang.T("Now playing"), 18), 28, 16);
            songName = Eve.Bold(now == null ? Lang.T("Menu music") : Lang.Name(now), 27);
            songName.MaxWidth = 390;
            songName.TextWrapping = TextWrapping.Wrap;
            songName.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            songName.LineHeight = 33;
            songName.MaxHeight = 69;
            song.Put(songName, 27, 50);
            song.Low(Bits.Quiet(Lang.T(now == null ? "This game has no song yet" : "Game music"), 17), 28, 22);
        }

        void Paint() { board.Paint(true); }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Accept) { board.Now.Run(); return; }
            // From the picture's side back to the play button, not to a small one that is a little nearer.
            if (board.Step(n)) S.Audio.Play(Sfx.Move);
        }
    }
}
