using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// The pages of the Still water theme. Each has its shore somewhere else, and something else stands there; see Water.cs.
namespace GVault
{
    /// <summary>What the pages of the theme share.</summary>
    abstract class WaterPage : SkyPage
    {
        protected readonly Shore Place;
        readonly Vista vista;

        protected WaterPage(Shell s, string here, Vista vista, double line, double length, double strong, double swing) : base(s, here)
        {
            this.vista = vista;
            Place = new Shore(line, length, strong, swing);
            Children.Add(Place);
            Children.Add(Bar);
        }

        protected void Behind(string path) { if (S.IsFront(this)) S.Evening.Show(path ?? S.Home.Instead, vista); }
        protected void Open(Game g) { if (g == null) return; S.Audio.Play(Sfx.Open); S.Push(new GameScreen(S, g)); }

        /// <summary>By the pointer or the wheel.</summary>
        protected void Moved(bool sound = true) { Bar.SetActive(false); if (sound) S.Audio.Play(Sfx.Move); Paint(); S.UpdateHints(); }

        protected bool Typed(string s)
        {
            if (s == "\b" || s == "\0" || s.Trim().Length == 0) return false;
            S.OpenLibrary(true, s);
            return true;
        }

        /// <summary>On one line, in the first size that fits; a very long one on two, in the last size.</summary>
        internal static void OneLine(TextBlock t, string s, double wide, params double[] sizes)
        {
            t.Text = Lang.Name(s ?? "");
            t.MaxWidth = double.PositiveInfinity;
            t.TextWrapping = TextWrapping.NoWrap;
            foreach (double z in sizes)
            {
                t.FontSize = z;
                t.LineHeight = Math.Round(z * 1.13);
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (t.DesiredSize.Width > wide) continue;
                t.MaxHeight = double.PositiveInfinity;
                t.Measure(new Size(wide, double.PositiveInfinity));
                return;
            }
            Eve.Titled(t, s, wide, sizes[sizes.Length - 1]);
        }

        /// <summary>A cover that stands at the water. A click on it does this.</summary>
        internal static Pane Cover(double wide, double high, Action click)
        {
            Pane p = new Pane(wide, high, 9) { Cursor = Cursors.Hand, Background = Ui.Clear };
            Ui.OnHover(p, on => p.Over = on);
            Ui.OnClick(p, click);
            return p;
        }

        /// <summary>For the self-test.</summary>
        public Water Sea { get { return Place.Sea; } }
    }

    // ------------------------------------------------------------ Games

    /// <summary>The home page: the picture of the game nearly to the bottom, its words on it, and the covers in one straight row at a narrow strip of water.</summary>
    class WaterGames : BoardHome
    {
        readonly Shell S;
        readonly HomeScreen home;
        readonly TopBar bar;
        readonly Shore place = new Shore(880, 200, 0.55, 12);
        readonly Fleet fleet;
        readonly TextBlock title = Eve.Bold("", 74), about = Eve.Para(21, 30, 680, 3), song = Bits.Quiet("", 16), from = Bits.Quiet("", 19), time, last, won;
        readonly StackPanel words = new StackPanel { Width = 790, VerticalAlignment = VerticalAlignment.Bottom }, songLine, buttons;
        readonly Grid over = new Grid { Width = 790, Height = 330 }; // the words end right above the buttons, however many there are
        readonly Word play, details, heart, open, add;
        List<Game> games = new List<Game>();
        Game guest; // somebody else sent the user to this one, and it was not played lately
        int at, button = -1, ticket, all;
        double z = 1, first; // how far the row is moved along
        const double Rest = 0.86; // a cover that is not the chosen one is only a little smaller

        public WaterGames(Shell s, HomeScreen h)
        {
            S = s;
            home = h;
            bar = new TopBar(s, "Games");
            fleet = new Fleet(place.Bank, place.Edge);
            Children.Add(place);
            Children.Add(bar);
            title.HorizontalAlignment = about.HorizontalAlignment = HorizontalAlignment.Left;
            about.Margin = new Thickness(3, 10, 0, 0);
            about.Foreground = Eve.Words;
            words.Children.Add(title);
            StackPanel facts = Ui.Row(from);
            time = Fact(facts, "Playtime");
            last = Fact(facts, "Last played");
            won = Fact(facts, "Achievements");
            facts.Margin = new Thickness(3, 4, 0, 0);
            words.Children.Add(facts);
            words.Children.Add(about);
            over.Children.Add(words);
            place.Children.Add(over);
            Canvas.SetLeft(over, 98);
            play = new Word(Glyph.Play, Lang.T("Play"), () => { if (Chosen != null) S.Launch(Chosen); });
            details = new Word(null, Lang.T("Details"), () => Open(Chosen));
            heart = new Word(Glyph.Heart, null, () => { if (Chosen == null) return; S.Audio.Play(Sfx.Select); S.ToggleFavorite(Chosen); });
            open = new Word(Glyph.Library, Lang.T("Open"), Library);
            add = new Word(Glyph.Add, Lang.T("Add a game"), () => S.AddProgram(false));
            foreach (Word w in Buttons) w.Margin = new Thickness(0, 0, 14, 0);
            buttons = Ui.Row(play, details, heart, open, add);
            place.Children.Add(buttons);
            Canvas.SetLeft(buttons, 100);
            song.MaxWidth = 340;
            song.Margin = new Thickness(11, -2, 0, 0);
            songLine = Ui.Row(Ui.Icon(Glyph.Music, 14, Ui.Soft), song);
            songLine.Opacity = 0;
            place.Put(songLine, 102, 1026);
        }

        /// <summary>One of the facts on the line under the name; it is away while there is nothing to tell.</summary>
        static TextBlock Fact(StackPanel row, string name)
        {
            TextBlock label = Bits.Quiet(Lang.T(name), 19), value = Eve.Bold("", 19);
            value.Margin = new Thickness(9, 0, 0, 0);
            StackPanel both = Ui.Row(label, value);
            both.Margin = new Thickness(34, 0, 0, 0);
            both.Visibility = Visibility.Collapsed;
            row.Children.Add(both);
            return value;
        }

        static void Put(TextBlock value, string text)
        {
            value.Text = text ?? "";
            ((StackPanel)value.Parent).Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
        }

        Word[] Buttons { get { return new[] { play, details, heart, open, add }; } }
        List<Word> Shown1 { get { return Buttons.Where(b => b.Visibility == Visibility.Visible).ToList(); } }
        void Library() { S.Audio.Play(Sfx.Open); S.Go("Library"); }

        public override string Instead { get { Game g = S.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => x.LastPlayed).FirstOrDefault(x => Shell.PictureOf(x) != null); return g == null ? null : Shell.PictureOf(g); } }
        /// <summary>For the self-test. Null at the end of the row, where the library is.</summary>
        public Game Chosen { get { return at < games.Count ? games[at] : null; } }
        public Water Sea { get { return place.Sea; } }
        public int Count { get { return games.Count; } }

        public override void Tick() { bar.Tick(); }

        public override void Shown()
        {
            bar.Refresh();
            bar.SetActive(false);
            button = -1;
            Tell(false);
            Paint();
            S.UpdateHints();
        }

        public override void ShowSong(string name)
        {
            if (!string.IsNullOrEmpty(name)) song.Text = Lang.Name(name);
            Ui.To(songLine, OpacityProperty, string.IsNullOrEmpty(name) ? 0 : 1, 400);
        }

        public override void Refresh()
        {
            bar.Refresh();
            z = HomeScreen.Sized(S.Settings, 0.86, 1, 1.13);
            List<Game> mine = S.VisibleGames().Where(g => !g.IsApp).ToList();
            Game keep = Chosen;
            if (guest != null && !mine.Contains(guest)) guest = null;
            all = mine.Count;
            games = S.Row();
            if (guest != null && !games.Contains(guest)) games.Insert(0, guest);
            double w = Math.Round(232 * z), h = Math.Round(348 * z);
            double foot = place.Edge - h - 26; // the words end above the covers, whatever their size
            Canvas.SetTop(buttons, foot - 72);
            Canvas.SetTop(over, foot - 72 - 22 - over.Height);
            fleet.Clear();
            for (int i = 0; i <= games.Count; i++)
            {
                int n = i;
                Game g = i < games.Count ? games[i] : null;
                Func<Pane> make = () => WaterPage.Cover(w, h, () => { bar.SetActive(false); button = -1; if (n == at) Go1(); else To(n); });
                if (g != null) { fleet.Add(() => make().Show(g, null, 24).Lines(3, 29), h); continue; }
                Pane p = make();
                TileGames.Sign(p, Glyph.Library, Lang.T("All games"), Lang.F("{0} in your library", all));
                fleet.Add(p, h, null);
            }
            int i2 = keep == null ? -1 : games.IndexOf(keep);
            at = i2 >= 0 ? i2 : 0;
            Along();
            fleet.Lay(Where, false);
            Tell(false);
            Paint();
        }

        Berth Where(int i)
        {
            double large = Math.Round(232 * z), small = large * Rest;
            double x = 100 + i * (small + 22) + (i > at ? large - small : 0) - first;
            return new Berth(Math.Round(x), i == at ? 1 : Rest, x < -small - 60 || x > 2300 ? 0 : 1);
        }

        /// <summary>The row stays where it is as long as the chosen one and its neighbour are in sight.</summary>
        void Along()
        {
            double large = Math.Round(232 * z), step = large * Rest + 22, whole = games.Count * step + large;
            double least = (at + (at < games.Count ? 1 : 0)) * step + large - 1720, most = Math.Max(0, at - 1) * step;
            first = Math.Max(0, Math.Min(Math.Max(least, Math.Min(first, most)), Math.Max(0, whole - 1720)));
        }

        void To(int n)
        {
            if (n < 0 || n > games.Count || n == at) return;
            S.Audio.Play(Sfx.Move);
            at = n;
            Along();
            fleet.Lay(Where, true);
            Tell(true);
            Paint();
            S.UpdateHints();
        }

        void Go1() { if (Chosen != null) Open(Chosen); else if (games.Count == 0) S.AddProgram(false); else Library(); }

        void Open(Game g)
        {
            if (g == null) return;
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, g));
        }

        public override void Reveal(Game g)
        {
            if (!games.Contains(g)) { guest = g; Refresh(); }
            at = Math.Max(0, games.IndexOf(g));
            button = -1;
            bar.SetActive(false);
            Along();
            fleet.Lay(Where, false);
            Tell(false);
            Paint();
        }

        void Tell(bool animate)
        {
            Game g = Chosen;
            int mine = ++ticket;
            bool none = games.Count == 0;
            WaterPage.OneLine(title, g != null ? g.Title : Lang.T(none ? "No games yet" : "All games"), 790, 74, 64, 54, 42);
            about.Text = Lang.Name(g != null ? g.Description ?? "" : none ? Lang.T("Pick any program or shortcut, or drop files onto this window.") : Lang.F("{0} in your library", all));
            Ui.Quote(about);
            from.Text = g == null ? "" : Bits.From(g);
            ((FrameworkElement)from.Parent).Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            about.Visibility = about.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            play.Visibility = details.Visibility = heart.Visibility = g != null ? Visibility.Visible : Visibility.Collapsed;
            open.Visibility = g == null && !none ? Visibility.Visible : Visibility.Collapsed;
            add.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
            if (g != null) { play.Caption = S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Play"); heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart; }
            button = Math.Min(button, Shown1.Count - 1);
            if (animate) { Eve.Fade(words); }
            Put(time, g == null || g.TotalSeconds <= 0 ? null : Lang.LongTime(g.TotalSeconds));
            Put(last, g == null || g.LastPlayed <= 0 ? null : g.LastPlayedText);
            Won(g == null ? null : Achievements.Known(g));
            if (g != null) Achievements.Get(g, a => { if (mine == ticket) Won(a); });
            if (!S.IsFront(home)) return;
            S.Focus(g);
            S.Evening.Show(g == null ? Instead : Shell.PictureOf(g), Vista.WaterGames);
            S.Evening.Next(new[] { at + 1, at - 1, at + 2 }.Where(i => i >= 0 && i < games.Count).Select(i => Shell.PictureOf(games[i])));
        }

        void Won(AchievementSet a) { Put(won, a == null || a.All.Count == 0 ? null : Lang.F("{0} of {1}", a.Done, a.All.Count)); }

        void Paint()
        {
            for (int i = 0; i < fleet.Count; i++) if (fleet[i] != null) ((Pane)fleet[i]).On = i == at && button < 0 && !bar.Active;
            List<Word> l = Shown1;
            for (int i = 0; i < l.Count; i++) l[i].State = i == Math.Max(0, button) ? 2 : 0;
        }

        public override void OnWheel(int d) { bar.SetActive(false); button = -1; To(at - d); Paint(); }

        public override void OnNav(Nav n)
        {
            Game g = Chosen;
            if (n == Nav.NextTab) { S.Audio.Play(Sfx.Tab); S.Go("Apps"); return; }
            if (n == Nav.PrevTab) { S.Audio.Play(Sfx.Tab); S.Go("Hub"); return; }
            if (n == Nav.Play) { if (g != null) S.Launch(g); return; }
            if (n == Nav.Options) { if (g != null) S.GameMenu(g); return; }
            if (bar.Active && n != Nav.Back) { if (n == Nav.Down) { S.Audio.Play(Sfx.Move); bar.SetActive(false); Paint(); } else bar.OnNav(n); return; }
            if (n == Nav.Back)
            {
                if (at == 0 && button < 0 && !bar.Active) return;
                S.Audio.Play(Sfx.Back);
                bar.SetActive(false);
                button = -1;
                if (at != 0) { at = 0; Along(); fleet.Lay(Where, true); Tell(true); }
                Paint();
                S.UpdateHints();
                return;
            }
            if (n == Nav.Accept) { if (button < 0) Go1(); else Shown1[button].Run(); return; }
            if (button >= 0)
            {
                int to = button + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
                if (n == Nav.Up) bar.SetActive(true); // the words are above the covers
                if (n == Nav.Up || n == Nav.Down) to = -1;
                else if (to == button || to >= Shown1.Count || to < 0) return;
                button = to;
            }
            else if (n == Nav.Left) { To(at - 1); return; }
            else if (n == Nav.Right) { To(at + 1); return; }
            else if (n == Nav.First) { To(0); return; }
            else if (n == Nav.Last) { To(games.Count - 1); return; }
            else if (n == Nav.Up) button = 0;
            else return;
            S.Audio.Play(Sfx.Move);
            Paint();
            S.UpdateHints();
        }

        public override Hint[] Hints
        {
            get
            {
                Game g = Chosen;
                if (g == null) return new[] { new Hint(Nav.Accept, Lang.T(games.Count == 0 ? "Add a game" : "Open")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) };
                return new[] { new Hint(Nav.Play, S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Play")), new Hint(Nav.Accept, button < 0 ? Lang.T("Details") : Lang.T("Select")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) };
            }
        }
    }

    // ------------------------------------------------------------ Hub

    /// <summary>The front page: one piece of news with its picture over the whole page, the others in a row at the shore, and your own games in the water.</summary>
    class WaterHub : WaterPage
    {
        const double Small = 270, Low = 152, Rest = 0.86, Gap = 20;
        const int Fit = 7;
        readonly Fleet fleet;
        readonly TextBlock from = Bits.Quiet("", 20), title = Eve.Bold("", 58), number = Bits.Quiet("", 19), week, whole;
        readonly StackPanel words = new StackPanel { Width = 860, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left };
        readonly List<Word> tabs = new List<Word>();
        readonly Word read, favourite;
        readonly List<FrameworkElement> own = new List<FrameworkElement>();
        List<NewsItem> library = Feeds.Known("library"), latest = Feeds.Known("latest");
        bool askedLibrary, askedLatest;
        Game best;
        int part, at, first, turn, zone; // zone 1: the game played most

        public WaterHub(Shell s) : base(s, "Hub", Vista.WaterHub, 850, 130, 0.5, 10)
        {
            fleet = new Fleet(Place.Bank, Place.Edge);
            foreach (string name in new[] { "Library news", "Latest news" })
            {
                int n = tabs.Count;
                Word w = new Word(null, Lang.T(name), () => { if (n != part) Turn(1); }, 20, 50) { Margin = new Thickness(0, 0, 28, 0) };
                tabs.Add(w);
            }
            Place.Put(Ui.Row(tabs.ToArray()), 96, 124);
            // What it says, on its own picture: it ends right above the button, however long it is.
            Grid over = new Grid { Width = 860, Height = 370 };
            title.HorizontalAlignment = from.HorizontalAlignment = HorizontalAlignment.Left;
            title.Margin = new Thickness(0, 8, 0, 0);
            from.Foreground = Eve.Words;
            words.Children.Add(from);
            words.Children.Add(title);
            over.Children.Add(words);
            Place.Put(over, 100, 190);
            read = new Word(null, Lang.T("Read"), () => { zone = 0; Read(at); });
            number.Margin = new Thickness(28, 0, 0, 12);
            Place.Put(Ui.Row(read, number), 100, 588);
            // Your own games lie quietly in the water.
            week = Place.Fact(Lang.T("This week"), 100, 908, 330);
            Place.Put(Bits.Quiet(Lang.T("Most played"), 18), 640, 908);
            favourite = new Word(null, "", () => { if (best != null) Open(best); }, 26, 44, true) { Room = 460 };
            Place.Put(favourite, 640, 930);
            whole = Place.Fact(Lang.T("Playtime"), 1180, 908, 420);
            Me();
            Row();
            Tell(false);
            List<Game> all = S.VisibleGames().ToList();
            Net.Later("Library news", () => Feeds.Library(all), r => { askedLibrary = true; bool other = Other(library, r); if (r != null && r.Count > 0) library = r; if (part == 0) Came(other); });
            Net.Later("Latest news", () => Feeds.Latest(), r => { askedLatest = true; bool other = Other(latest, r); if (r != null && r.Count > 0) latest = r; if (part == 1) Came(other); });
        }

        List<NewsItem> Now { get { return (part == 0 ? library : latest) ?? new List<NewsItem>(); } }
        bool Other(List<NewsItem> had, List<NewsItem> now) { return had == null || (now != null && now.Count > 0 && at == 0 && now[0].Link != had[0].Link); }
        void Came(bool other) { if (other) { at = Math.Min(at, Math.Max(0, Now.Count - 1)); Row(); } Tell(false); Paint(); }

        void Read(int n) { if (n >= Now.Count) return; S.Audio.Play(Sfx.Open); S.OpenWeb(Now[n].Link); }

        /// <summary>The news as small pictures at the shore.</summary>
        void Row()
        {
            fleet.Clear();
            first = 0;
            for (int i = 0; i < Now.Count; i++)
            {
                int n = i;
                NewsItem x = Now[i];
                fleet.Add(() =>
                {
                    Pane p = Cover(Small, Low, () => { bool now = n == at; zone = 0; if (now) Read(n); else Go(n); Paint(); });
                    string f = Sharp.Known(x);
                    if (f != null) p.Paint(f, "");
                    else Net.Later("Picture of the news", () => Sharp.Find(x), y => { p.Paint(y, y == null ? x.Title : ""); if (n == at && Now.Count > n && Now[n] == x) Tell2(); });
                    p.On = n == at && zone == 0 && !Bar.Active;
                    return p;
                }, Low);
            }
            Slide(false);
        }

        /// <summary>The chosen one is as large as it is, the others a little smaller, and it is never at the edge while there are more.</summary>
        void Slide(bool animate)
        {
            first = Math.Max(0, Math.Min(Math.Min(Math.Max(first, at - Fit + 2), Math.Max(0, at - 1)), Math.Max(0, Now.Count - Fit)));
            double side = Small * Rest + Gap;
            fleet.Lay(i => { double x = 100 + (i - first) * side + (i > at ? Small * (1 - Rest) : 0); return new Berth(Math.Round(x), i == at ? 1 : Rest, i < first ? 0 : x > 1800 ? 0 : x > 1660 ? 0.35 : 1); }, animate);
        }

        void Me()
        {
            foreach (FrameworkElement e in own) Place.Children.Remove(e);
            own.Clear();
            List<Game> all = S.VisibleGames().Where(g => !g.IsApp).ToList();
            List<Play> plays;
            lock (S.Store.Gate) plays = S.Store.History.ToList();
            Dictionary<DateTime, long> days = plays.GroupBy(p => Clock.FromUnix(p.At).ToLocalTime().Date).ToDictionary(g => g.Key, g => g.Sum(p => p.Seconds));
            DateTime today = DateTime.Today;
            long[] by = Enumerable.Range(0, 7).Select(i => days.ContainsKey(today.AddDays(i - 6)) ? days[today.AddDays(i - 6)] : 0).ToArray();
            long top = Math.Max(1, by.Max()), sum = by.Sum();
            // Seven days: small lights, the longer one played the taller.
            for (int i = 0; i < 7; i++)
            {
                double high = by[i] > 0 ? 12 + 36.0 * by[i] / top : 6;
                own.Add(Place.Put(new Border { Width = 12, Height = high, CornerRadius = new CornerRadius(6), Background = i == 6 ? (Brush)Ui.Ring : Shoreline.Post, Opacity = by[i] > 0 || i == 6 ? 1 : 0.5, ToolTip = Lang.Day(today.AddDays(i - 6).DayOfWeek) + (by[i] > 0 ? "  " + Lang.PlayTime(by[i]) : "") }, 370 + i * 22, 966 - high));
            }
            week.Text = sum > 0 ? Lang.PlayTime(sum) : "\u2013";
            best = all.Where(g => g.TotalSeconds > 0).OrderByDescending(g => g.TotalSeconds).FirstOrDefault();
            favourite.Caption = best == null ? "\u2013" : best.Title;
            whole.Text = Lang.LongTime(all.Sum(g => g.TotalSeconds)) + " " + Lang.F("in {0}", Lang.Games(all.Count));
        }

        void Go(int to)
        {
            if (to < 0 || to >= Now.Count || to == at) return;
            at = to;
            Bar.SetActive(false);
            S.Audio.Play(Sfx.Move);
            Slide(true);
            Tell(true);
            Paint();
        }

        void Tell(bool animate)
        {
            List<NewsItem> l = Now;
            NewsItem x = at < l.Count ? l[at] : null;
            bool asked = part == 0 ? askedLibrary : askedLatest;
            from.Text = x == null ? "" : Lang.Name(x.From) + "  \u00B7  " + x.Age;
            Eve.Titled(title, x != null ? x.Title : Lang.T(!asked ? "Loading..." : Net.Why(part == 0 ? "No news for your games" : "News could not be loaded")), 860, 58, 50, 42);
            Ui.Quote(title);
            read.Visibility = number.Visibility = x != null ? Visibility.Visible : Visibility.Hidden;
            number.Text = x != null ? Lang.F("{0} of {1}", at + 1, l.Count) : "";
            if (animate) Eve.Fade(words);
            Tell2();
        }

        /// <summary>Its picture over the whole page; hurrying past, only the last one.</summary>
        void Tell2()
        {
            int mine = ++turn;
            NewsItem x = at < Now.Count ? Now[at] : null;
            string f = x == null ? null : Sharp.Known(x);
            if (f != null || x == null) { Behind(f); return; }
            Net.Later("Picture of the news", () => Sharp.Find(x), y => { if (mine == turn && y != null) Behind(y); });
        }

        protected override void Paint()
        {
            bool on = !Bar.Active;
            for (int i = 0; i < fleet.Count; i++) { Pane p = fleet[i] as Pane; if (p != null) p.On = on && zone == 0 && i == at; }
            for (int i = 0; i < 2; i++) tabs[i].State = i == part ? 1 : 0;
            read.State = 2;
            favourite.State = zone == 1 && on ? 2 : 0;
        }

        protected override void Accept() { if (zone == 1) Open(best); else Read(at); }

        protected override bool Step(Nav n)
        {
            if (zone == 1) { if (n == Nav.Up) { zone = 0; return true; } return false; }
            if (n == Nav.Down && best != null) { zone = 1; return true; }
            Go(n == Nav.Left ? at - 1 : n == Nav.Right ? at + 1 : n == Nav.First ? 0 : n == Nav.Last ? Now.Count - 1 : at); // it has its own sound
            return false;
        }

        public override void OnWheel(int d) { zone = 0; Bar.SetActive(false); Go(at - d); Paint(); }
        protected override void Turn(int d) { part = 1 - part; at = zone = 0; S.Audio.Play(Sfx.Tab); Bar.SetActive(false); Row(); Tell(true); Paint(); S.UpdateHints(); }

        public override void Shown() { S.Focus(null, true); Tell2(); base.Shown(); }
        public override void Refresh() { base.Refresh(); Me(); Paint(); }
        public override bool OnText(string s) { return Typed(s); }

        /// <summary>For the self-test.</summary>
        public int Stories { get { return Now.Count; } }
        public int Number { get { return at; } }
        public bool AtOwn { get { return zone == 1; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, zone == 1 ? Lang.T("Details") : Lang.T("Read")), new Hint(Nav.NextTab, Lang.T(part == 0 ? "Latest news" : "Library news")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Library

    /// <summary>The library: rows of covers, each at a shore of its own, one behind the other.</summary>
    class WaterLibrary : SkyPage
    {
        class Boat { public Pane All; public ScaleTransform Size = new ScaleTransform(1, 1); public TranslateTransform Place = new TranslateTransform(); public Game Game; }
        double grown = 1.18; // the chosen cover, but it stays clear of the words above
        readonly Canvas place = Eve.Stage(), wall = new Canvas { Width = 1920, Height = 1080 };
        readonly TranslateTransform roll = new TranslateTransform();
        readonly List<Boat> boats = new List<Boat>();
        readonly StackPanel head = Ui.Row();
        readonly List<Word> chips = new List<Word>();
        readonly TextBlock empty = Ui.Text("", 26, Ui.White, Ui.Normal), name = Eve.Bold("", 28), info = Bits.Quiet("", 19);
        Word sort;
        List<string> filters = new List<string>();
        List<Game> games = new List<Game>();
        string filter = "All", cut;
        int at, big, top, cols, rows, chip;
        bool atHead;
        double cw, ch, step;

        public WaterLibrary(Shell s) : base(s, "Library")
        {
            wall.RenderTransform = roll;
            place.Children.Add(wall);
            Eve.Set(place, new Rectangle { Width = 1920, Height = 116, Fill = Shoreline.Down(Color.FromArgb(0, 5, 7, 10), Color.FromArgb(225, 5, 7, 10)), IsHitTestVisible = false }, 0, 964);
            Eve.Set(place, head, 100, 118);
            Eve.Set(place, empty, 102, 230);
            name.MaxWidth = 460;
            info.MaxWidth = 420;
            info.Margin = new Thickness(18, 4, 0, 0);
            Eve.Set(place, Ui.Row(name, info), 100, 1014);
            Children.Add(place);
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
            foreach (Word c in chips) if (c != sort) head.Children.Remove(c);
            if (sort != null) place.Children.Remove(sort);
            chips.Clear();
            for (int i = 0; i < filters.Count; i++)
            {
                int n = i;
                Word w = new Word(null, Lang.Maybe(filters[i]), () => { atHead = true; Filter(n); }, 19, 50) { Margin = new Thickness(0, 0, 26, 0) };
                StackPanel inside = (StackPanel)w.Child;
                TextBlock many = Bits.Quiet(Lang.Number((filters[i] == "Hidden" ? hidden : all).Count(g => LibraryScreen.Matches(g, filters[n])).ToString()), 17);
                many.Margin = new Thickness(9, 1, 0, 3);
                inside.Children.Add(many);
                chips.Add(w);
                head.Children.Add(w);
            }
            head.Measure(new Size(double.PositiveInfinity, 100));
            head.LayoutTransform = head.DesiredSize.Width > 1440 ? new ScaleTransform(1440 / head.DesiredSize.Width, 1440 / head.DesiredSize.Width) : null;
            string sorted = LibraryScreen.Sorts.Contains(S.Settings.Sort) ? S.Settings.Sort : LibraryScreen.Sorts[0];
            sort = new Word(Glyph.Sort, Lang.T(sorted), Sort, 19, 50);
            chips.Add(sort);
            Eve.Right(place, sort, 100, 118);
            chip = Math.Min(chip, chips.Count - 1);
            if (cut != S.Settings.TileSize) Build();
            games = LibraryScreen.Sorted((filter == "Hidden" ? hidden : all).Where(g => LibraryScreen.Matches(g, filter)), S.Settings.Sort).ToList();
            empty.Text = games.Count > 0 ? "" : Lang.T("No games here yet. Add one, or add a games folder in Settings.");
            int i2 = keep == null ? -1 : games.IndexOf(keep);
            at = big = i2 >= 0 ? i2 : Math.Max(0, Math.Min(at, games.Count - 1));
            foreach (Boat b in boats) b.Game = null; // a cover may be another one now
            Lay(false);
            Tell();
            Paint();
        }

        /// <summary>As many places as fit, and a shore under each row.</summary>
        void Build()
        {
            cut = S.Settings.TileSize;
            cols = (int)HomeScreen.Sized(S.Settings, 12, 9, 6);
            rows = (int)HomeScreen.Sized(S.Settings, 4, 3, 2);
            step = 804.0 / rows;
            ch = Math.Round(step - 56);
            cw = Math.Round(ch * 0.735);
            grown = Math.Min(1.18, (960 - (rows - 1) * step - 186) / ch);
            wall.Children.Clear();
            boats.Clear();
            double gap = (1720 - cols * cw) / (cols - 1), reach = Math.Round(step * 0.2);
            for (int r = 0; r < rows; r++)
            {
                double line = Math.Round(960 - (rows - 1 - r) * step);
                Canvas bank = new Canvas { Width = 1920, Height = 1080 };
                Water sea = new Water(bank, 0.5, 7);
                sea.Lay(1920, line, reach);
                Eve.Set(wall, sea, 0, line);
                wall.Children.Add(bank);
                Eve.Set(wall, Shoreline.Line(1840, 150), 40, line - 1);
                for (int c = 0; c < cols; c++)
                {
                    int n = r * cols + c;
                    Boat b = new Boat { All = new Pane(Math.Round(cw * grown), Math.Round(ch * grown), 9) { Cursor = Cursors.Hand, Background = Ui.Clear } };
                    b.All.RenderTransformOrigin = new Point(0.5, 1);
                    b.Size.ScaleX = b.Size.ScaleY = 1 / grown;
                    b.All.RenderTransform = new TransformGroup { Children = { b.Size, b.Place } };
                            // The pointer only marks it: if it grew at once, it would move under the pointer.
                    b.All.MouseEnter += delegate { if (Shell.MouseMoved) Point(top * cols + n); };
                    Ui.OnHover(b.All, on => b.All.Over = on);
                    Ui.OnClick(b.All, () => { Point(top * cols + n); Accept(); });
                    Eve.Set(bank, b.All, Math.Round(100 + c * (cw + gap) - cw * (grown - 1) / 2), line - b.All.Height);
                    boats.Add(b);
                }
            }
        }

        void Lay(bool animate)
        {
            int row = big / cols, was = top, last = games.Count == 0 ? 0 : (games.Count - 1) / cols;
            top = Math.Max(0, Math.Min(Math.Min(Math.Max(top, row - rows + 1), row), Math.Max(0, last - rows + 1)));
            if (top != was && animate)
            {
                roll.BeginAnimation(TranslateTransform.YProperty, null);
                roll.Y = (top > was ? 1 : -1) * step * 0.3;
                Ui.To(roll, TranslateTransform.YProperty, 0, 300);
                wall.BeginAnimation(OpacityProperty, null);
                wall.Opacity = 0.25;
                Ui.To(wall, OpacityProperty, 1, 260);
            }
            bool still = !animate || top != was;
            for (int i = 0; i < boats.Count; i++)
            {
                Boat b = boats[i];
                int n = top * cols + i;
                Game g = n < games.Count ? games[n] : null;
                b.All.Visibility = g == null ? Visibility.Hidden : Visibility.Visible;
                if (g != null && g != b.Game) { b.All.Say(null, null); b.All.Show(g, null, 19).Lines(3, 23); }
                b.Game = g;
                bool here = n == big, near = n / cols == row && !here;
                Set(b.Size, ScaleTransform.ScaleXProperty, here ? 1 : 1 / grown, still);
                Set(b.Size, ScaleTransform.ScaleYProperty, here ? 1 : 1 / grown, still);
                Set(b.Place, TranslateTransform.XProperty, !near ? 0 : n < big ? -cw * 0.07 : cw * 0.07, still);
            }
        }

        static void Set(System.Windows.Media.Animation.Animatable e, DependencyProperty p, double to, bool still)
        {
            if (!still) { if (Math.Abs((double)e.GetValue(p) - to) > 0.0005) Ui.To(e, p, to, 220); return; }
            e.BeginAnimation(p, null);
            e.SetValue(p, to);
        }

        void Point(int n)
        {
            if (n >= games.Count) return;
            bool was = atHead || Bar.Active;
            Bar.SetActive(false);
            atHead = false;
            if (n != at) { at = n; Tell(); }
            Paint();
            if (was) S.UpdateHints();
        }

        void Go(int to) { at = big = to; Lay(true); Tell(); }

        void Tell()
        {
            Game g = Chosen;
            name.Text = g == null ? "" : Lang.Name(g.Title);
            info.Text = g == null ? "" : Bits.From(g) + (g.TotalSeconds > 0 ? "  \u00B7  " + Lang.PlayTime(g.TotalSeconds) : "");
            if (!S.IsFront(this)) return;
            S.Focus(g, true);
            S.Evening.Show((g == null ? null : Shell.PictureOf(g)) ?? S.Home.Instead, Vista.WaterLibrary);
        }

        protected override void Paint()
        {
            bool on = !Bar.Active;
            for (int i = 0; i < chips.Count; i++) chips[i].State = on && atHead && i == chip ? 2 : i < filters.Count && filters[i] == filter ? 1 : 0;
            for (int i = 0; i < boats.Count; i++) boats[i].All.On = on && !atHead && top * cols + i == at && at < games.Count;
        }

        protected override void Accept() { if (atHead) chips[chip].Run(); else if (Chosen != null) { S.Audio.Play(Sfx.Open); S.Push(new GameScreen(S, Chosen)); } }

        void Sort()
        {
            atHead = true;
            chip = chips.Count - 1;
            S.Settings.Sort = LibraryScreen.Sorts[(Array.IndexOf(LibraryScreen.Sorts, S.Settings.Sort) + 1) % LibraryScreen.Sorts.Length];
            S.Store.SaveSettings();
            Again();
        }

        void Filter(int n) { filter = filters[n]; chip = n; Again(); }
        void Again() { S.Audio.Play(Sfx.Tab); Bar.SetActive(false); games = new List<Game>(); at = big = top = 0; Refresh(); Eve.Fade(wall); S.UpdateHints(); }

        protected override void Turn(int d)
        {
            int n = filters.IndexOf(filter) + d;
            if (n < 0 || n >= filters.Count) return;
            atHead = false;
            Filter(n);
        }

        protected override bool Step(Nav n)
        {
            if (atHead)
            {
                int to = chip + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
                if (n == Nav.Down && games.Count > 0) { atHead = false; return true; }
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
            else if (n == Nav.Up) { if (at < cols) { atHead = true; chip = Math.Max(0, filters.IndexOf(filter)); return true; } go = at - cols; }
            if (go == at || go < 0 || go >= games.Count) return false;
            Go(go);
            return true;
        }

        public override void OnWheel(int d)
        {
            Bar.SetActive(false);
            atHead = false;
            int go = d > 0 ? at - cols : Math.Min(games.Count - 1, at + cols);
            if (go < 0 || go == at || go / cols == at / cols) return;
            S.Audio.Play(Sfx.Move);
            Go(go);
            Paint();
        }

        public override void OnNav(Nav n)
        {
            Game g = Chosen;
            if (n == Nav.Filter) { atHead = false; Filter((filters.IndexOf(filter) + 1) % filters.Count); }
            else if (n == Nav.Play) { if (g != null) S.Launch(g); }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else base.OnNav(n);
        }

        public override bool OnText(string s)
        {
            if (s == "\b" || s == "\0" || s.Trim().Length == 0) return false;
            S.OpenLibrary(true, s);
            return true;
        }
        public override void Shown() { atHead = false; Tell(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return games.Count; } }
        public int Filters { get { return filters.Count; } }
        public int InSight { get { return boats.Count(b => b.Game != null); } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Play, Lang.T("Play")), new Hint(Nav.Accept, atHead ? Lang.T("Select") : Lang.T("Details")), new Hint(Nav.NextTab, Lang.T("Filter")), new Hint(Nav.Search, Lang.T("Search")) }; } }
    }

    // ------------------------------------------------------------ Store

    /// <summary>The store: one offer in the middle, the others go off to both sides, round and round.</summary>
    class WaterStore : WaterPage
    {
        const double Wide = 360, High = 520;
        static readonly double[] wide = { 236, 206, 180 }, seen = { 0.94, 0.82, 0.68 };
        readonly List<Word> tabs = new List<Word>();
        readonly Fleet fleet;
        readonly TextBlock title, words = Eve.Para(20, 29, 760, 1), price = Eve.Bold("", 36), old = Bits.Quiet("", 23), less = Eve.Bold("", 30);
        readonly TextBlock[] names = new TextBlock[6], costs = new TextBlock[6];
        readonly StackPanel buy;
        readonly Canvas said = new Canvas { Width = 1920, Height = 1080 };
        readonly Word open;
        List<StoreItem> items = new List<StoreItem>();
        int part, at, asked;

        public WaterStore(Shell s) : base(s, "Store", Vista.WaterStore, 690, 380, 0.5, 24)
        {
            fleet = new Fleet(Place.Bank, Place.Edge);
            StackPanel row = Ui.Row();
            for (int i = 0; i < StoreScreen.Names.Length; i++)
            {
                int n = i;
                Word w = new Word(null, Lang.T(StoreScreen.Names[i]), () => { if (n != part) { S.Audio.Play(Sfx.Tab); Part(n); } }, 19, 50) { Margin = new Thickness(0, 0, 30, 0) };
                tabs.Add(w);
                row.Children.Add(w);
            }
            Place.Put(row, 100, 118);
            Place.Children.Add(said);
            for (int i = 0; i < 6; i++)
            {
                double x = Middle(i < 3 ? -1 - i : i - 2), w = wide[i % 3] + 18;
                names[i] = Text(19, true, x - w / 2, 712, w);
                costs[i] = Text(19, false, x - w / 2, 740, w);
                costs[i].Foreground = Ui.Ring;
            }
            title = Text(50, true, 460, 780, 1000);
            words.TextAlignment = TextAlignment.Center;
            Eve.Set(said, words, 580, 850);
            old.TextDecorations = TextDecorations.Strikethrough;
            less.Foreground = Ui.Ring;
            price.Margin = new Thickness(38, 0, 0, 3);
            old.Margin = new Thickness(20, 6, 0, 0);
            less.Margin = new Thickness(24, 0, 0, 0);
            open = new Word(null, Lang.T("Open in Steam"), () => Buy(at)) { State = 2 };
            buy = Ui.Row(open, price, old, less);
            buy.HorizontalAlignment = HorizontalAlignment.Center;
            Eve.Set(said, new Grid { Width = 1920, Children = { buy } }, 0, 902);
            Part(0);
        }

        TextBlock Text(double size, bool bold, double x, double y, double room)
        {
            TextBlock t = bold ? Eve.Bold("", size) : Bits.Quiet("", size);
            t.Width = room;
            t.TextAlignment = TextAlignment.Center;
            return Eve.Set(said, t, x, y);
        }

        /// <summary>The middle of the place so many to the right of the middle one.</summary>
        static double Middle(int k)
        {
            if (k == 0) return 960;
            double x = 960 + Wide / 2 + 34;
            for (int i = 1; i < Math.Abs(k) && i <= 3; i++) x += wide[i - 1] + 26;
            x += (Math.Abs(k) <= 3 ? wide[Math.Abs(k) - 1] : 150) / 2;
            return k > 0 ? x : 1920 - x;
        }

        int Off(int i)
        {
            int n = items.Count, k = i - at;
            if (n < 7) return k; // too few to go round
            return ((k + n / 2) % n + n) % n - n / 2;
        }

        Berth Where(int i)
        {
            int k = Off(i), a = Math.Abs(k);
            if (k == 0) return new Berth(960 - Wide / 2, 1, 1);
            double w = a <= 3 ? wide[a - 1] : 150;
            return new Berth(Math.Round(Middle(Math.Max(-4, Math.Min(4, k))) - w / 2), w / Wide, a <= 3 ? seen[a - 1] : 0);
        }

        void Part(int n)
        {
            part = n;
            int mine = ++asked;
            items = Feeds.Kept1(StoreScreen.Keys[n]) ?? new List<StoreItem>();
            at = 0;
            Build(items.Count == 0 ? Lang.T("Loading...") : null);
            Net.Later("Store", () => Feeds.Store(StoreScreen.Keys[n]), r =>
            {
                if (mine != asked) return;
                bool same = r != null && items.Count > 0 && r.Count == items.Count && r[0].Id == items[0].Id;
                items = r ?? new List<StoreItem>();
                if (!same) { at = 0; Build(items.Count > 0 ? null : Lang.T(Net.Why("The store could not be loaded. Check your connection and try again."))); }
            });
        }

        void Build(string message)
        {
            fleet.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                int n = i;
                StoreItem x = items[i];
                Pane p = Cover(Wide, High, () => { if (n == at) Buy(n); else { Go(n); Moved(false); } });
                fleet.Add(p, High, () => p.Web(new[] { x.Tall, x.Hero, x.Image }, x.Name, false));
            }
            fleet.Lay(Where, false);
            Tell(message, true);
            Paint();
        }

        void Go(int to)
        {
            int n = items.Count;
            if (n == 0) return;
            if (n >= 7) to = (to % n + n) % n;
            if (to < 0 || to >= n || to == at) return;
            at = to;
            S.Audio.Play(Sfx.Move);
            fleet.Lay(Where, true);
            Tell(null, true);
            Paint();
        }

        void Tell(string message, bool animate)
        {
            StoreItem x = at < items.Count ? items[at] : null;
            title.FontSize = 50;
            title.Text = Lang.Name(x == null ? message ?? "" : x.Name);
            title.Measure(new Size(double.PositiveInfinity, 200));
            words.Text = Lang.Name(x == null ? "" : x.About ?? "");
            buy.Visibility = x == null ? Visibility.Hidden : Visibility.Visible;
            price.Text = x == null ? "" : Lang.Number(Lang.Maybe(x.Price));
            old.Text = x != null && x.Discount > 0 ? Lang.Number(x.OldPrice) : "";
            less.Text = x != null && x.Discount > 0 ? Lang.Number("-" + x.Discount + "%") : "";
            for (int s = 0; s < 6; s++)
            {
                int k = s < 3 ? -1 - s : s - 2, i = Enumerable.Range(0, items.Count).Where(n => Off(n) == k).DefaultIfEmpty(-1).First();
                StoreItem o = i < 0 ? null : items[i];
                names[s].Text = o == null ? "" : Lang.Name(o.Name);
                costs[s].Text = o == null ? "" : (o.Discount > 0 ? Lang.Number("-" + o.Discount + "%") + "   " : "") + Lang.Number(Lang.Maybe(o.Price));
            }
            if (animate) Eve.Fade(said);
            Picture();
        }

        void Picture()
        {
            if (!S.IsFront(this)) return;
            StoreItem x = at < items.Count ? items[at] : null;
            string f = x == null ? null : Net.Kept(x.Hero) ?? Net.Kept(x.Broad) ?? Net.Kept(x.Image);
            if (f != null || x == null) { Behind(f); return; }
            int mine = asked;
            Net.Later("Picture", () => Net.Picture(x.Broad ?? x.Image), p => { if (mine == asked && p != null && at < items.Count && items[at] == x) Behind(p); });
        }

        void Buy(int n)
        {
            if (n >= items.Count) return;
            S.Audio.Play(Sfx.Open);
            S.OpenStorePage(items[n].Id);
        }

        protected override void Paint()
        {
            for (int i = 0; i < tabs.Count; i++) tabs[i].State = i == part ? 1 : 0;
            for (int i = 0; i < fleet.Count; i++) ((Pane)fleet[i]).On = i == at && !Bar.Active;
        }

        protected override void Accept() { Buy(at); }
        protected override bool Step(Nav n) { return false; }
        public override void OnNav(Nav n)
        {
            if (!Bar.Active && (n == Nav.Left || n == Nav.Right)) { Go(at + (n == Nav.Left ? -1 : 1)); return; }
            if (!Bar.Active && n == Nav.First) { Go(0); return; }
            if (!Bar.Active && n == Nav.Last) { Go(items.Count - 1); return; }
            base.OnNav(n);
        }
        public override void OnWheel(int d) { Bar.SetActive(false); Go(at - d); Paint(); }

        protected override void Turn(int d)
        {
            int n = part + d;
            if (n < 0 || n >= tabs.Count) return;
            S.Audio.Play(Sfx.Tab);
            Bar.SetActive(false);
            Part(n);
        }

        public override void Shown() { S.Focus(null); Picture(); base.Shown(); }
        public override bool OnText(string s) { return Typed(s); }

        /// <summary>For the self-test.</summary>
        public int Offers { get { return items.Count; } }
        public int Number { get { return at; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Open in Steam")), new Hint(Nav.NextTab, Lang.T("Next section")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }
}
