using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GVault
{
    /// <summary>A wide picture with words on it, for news and store items.</summary>
    public class WideCard : Grid
    {
        readonly Border picture = new Border(), rim = new Border();
        readonly ScaleTransform scale = new ScaleTransform(1, 1);
        readonly StackPanel words = new StackPanel();
        int ticket;

        public WideCard(Shell s, double w, double h, Action click, Action hover)
        {
            Width = w;
            Height = h;
            Cursor = Cursors.Hand;
            CornerRadius r = new CornerRadius(20);
            Children.Add(new Border { CornerRadius = r, Background = Ui.Solid(215, 14, 19, 30) });
            picture.CornerRadius = r;
            Ui.Unmirrored(picture);
            Children.Add(picture);
            LinearGradientBrush shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 6, 9, 15), 0.35));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(215, 6, 9, 15), 0.74));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(245, 6, 9, 15), 1));
            shade.Freeze();
            Children.Add(new Border { CornerRadius = r, Background = shade });
            Children.Add(Ui.At(words, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, 24, 0, 24, 20));
            rim.CornerRadius = r;
            rim.BorderThickness = new Thickness(1);
            Children.Add(rim);
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = scale;
            if (click != null) Ui.OnClick(this, click);
            MouseEnter += delegate { if (Shell.MouseMoved && hover != null) hover(); };
            Focused(false);
        }

        public void Picture(string url, int decode)
        {
            int mine = ++ticket;
            picture.Background = null;
            if (url == null) return;
            Net.Later("Picture", () => Net.Picture(url), f =>
            {
                if (f == null || mine != ticket) return;
                Images.Load(f, decode, b =>
                {
                    if (b == null || mine != ticket) return;
                    bool own = url[1] == ':'; // a game picture standing in for a missing one: keep it quiet
                    ImageBrush i = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
                    i.Freeze();
                    picture.Background = i;
                    picture.Opacity = 0;
                    Ui.To(picture, OpacityProperty, own ? 0.45 : 1, 300);
                });
            });
        }

        public void News(NewsItem n)
        {
            words.Children.Clear();
            TextBlock t = Ui.Quote(Ui.Text(n.Title, 24, Ui.White, Ui.Semi));
            t.TextWrapping = TextWrapping.Wrap;
            t.MaxHeight = 66;
            words.Children.Add(t);
            TextBlock f = Ui.Text(n.From + "  \u00B7  " + n.Age, 18, Ui.Soft, Ui.Normal);
            f.Margin = new Thickness(0, 5, 0, 0);
            words.Children.Add(f);
            Picture(n.Image, 760);
        }

        public void Item(StoreItem i)
        {
            words.Children.Clear();
            words.Children.Add(Ui.Quote(Ui.Text(i.Name, 23, Ui.White, Ui.Semi)));
            StackPanel p = PriceRow(i, 25);
            p.Margin = new Thickness(0, 6, 0, 0);
            words.Children.Add(p);
            Picture(i.Image, 616);
        }

        public static StackPanel PriceRow(StoreItem i, double size)
        {
            StackPanel p = Ui.Row();
            if (i.Discount > 0)
                p.Children.Add(new Border { Child = Ui.Text(Lang.Number("-" + i.Discount + "%"), size * 0.76, Ui.White, Ui.Semi), Background = Ui.RimDark, CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 3, 11, 5), Margin = new Thickness(0, 0, 13, 0) });
            p.Children.Add(Ui.Text(Lang.Number(Lang.Maybe(i.Price)), size, Ui.White, Ui.Semi));
            if (i.OldPrice != null)
            {
                TextBlock o = Ui.Text(Lang.Number(i.OldPrice), size * 0.76, Ui.Soft, Ui.Normal);
                o.TextDecorations = TextDecorations.Strikethrough;
                o.Margin = new Thickness(13, 2, 0, 0);
                p.Children.Add(o);
            }
            return p;
        }

        public void Focused(bool on)
        {
            rim.BorderBrush = on ? (Brush)Ui.Rim : Ui.PanelStrong;
            rim.BorderThickness = new Thickness(on ? 4 : 1);
            Ui.To(scale, ScaleTransform.ScaleXProperty, on ? 1.025 : 1, 180);
            Ui.To(scale, ScaleTransform.ScaleYProperty, on ? 1.025 : 1, 180);
            Panel.SetZIndex(this, on ? 5 : 0);
        }
    }

    /// <summary>What the hub says about the player.</summary>
    public class HubNumbers
    {
        public readonly string Kind, Total;
        public readonly string[][] All;

        public HubNumbers(Shell s)
        {
            List<Game> games = s.VisibleGames().Where(g => !g.IsApp).ToList();
            DateTime now = DateTime.Now;
            Func<long, bool> thisMonth = t => { if (t <= 0) return false; DateTime d = Clock.FromUnix(t).ToLocalTime(); return d.Year == now.Year && d.Month == now.Month; };
            long month;
            lock (s.Store.Gate) month = s.Store.History.Where(p => thisMonth(p.At)).Sum(p => p.Seconds);
            Kind = KindOf(games);
            Total = Lang.ShortTime(games.Sum(g => g.TotalSeconds));
            All = new[] {
                new[] { Lang.T("Games"), games.Count.ToString() }, new[] { Lang.T("Emulated"), games.Count(g => g.Platform != "PC").ToString() }, new[] { Lang.T("Favorites"), games.Count(g => g.Favorite).ToString() },
                new[] { Lang.T("Time this month"), Lang.ShortTime(month) }, new[] { Lang.T("Played this month"), games.Count(g => thisMonth(g.LastPlayed)).ToString() }, new[] { Lang.T("Never played"), games.Count(g => g.LastPlayed <= 0).ToString() } };
        }

        static string KindOf(List<Game> games)
        {
            if (games.Count == 0) return Lang.T("New here");
            int old = games.Count(g => g.Platform != "PC");
            if (old == games.Count) return Lang.T("Retro explorer");
            if (games.Select(g => g.Platform).Distinct().Count() > 2) return Lang.T("Variety gamer");
            return games.Count > 60 ? Lang.T("Collector") : old > 0 ? Lang.T("All-rounder") : Lang.T("PC gamer");
        }
    }

    /// <summary>Your numbers and the news. Three pages: overview, news about your games, gaming news.</summary>
    public class HubScreen : View
    {
        static readonly string[] Titles3 = { "", "Library news", "Latest news" };
        readonly TopBar bar;
        readonly Grid body = new Grid();
        readonly StackPanel dots = Ui.Row();
        readonly List<WideCard> cards = new List<WideCard>();
        readonly List<Action> opens = new List<Action>();
        readonly System.Windows.Threading.DispatcherTimer rotate = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        List<NewsItem> library, latest;
        bool loaded;
        int page, index, turn;

        public HubScreen(Shell s) : base(s)
        {
            Background = Ui.Clear;
            bar = new TopBar(s, "Hub");
            Children.Add(body);
            Children.Add(bar);
            Children.Add(Ui.At(dots, HorizontalAlignment.Center, VerticalAlignment.Bottom, 0, 0, 0, 48));
            Build();
            List<Game> games = S.VisibleGames().ToList();
            Net.Later("Library news", () => Feeds.Library(games), r => { library = r ?? new List<NewsItem>(); Arrived(); });
            Net.Later("Latest news", () => Feeds.Latest(), r => { latest = r ?? new List<NewsItem>(); Arrived(); });
            rotate.Tick += delegate { if (page != 0 || !S.IsFront(this) || !S.IsActive) return; turn++; Rotate(); };
            rotate.Start();
            Unloaded += delegate { rotate.Stop(); };
        }

        void Arrived() { loaded = library != null && latest != null; Build(); }

        public override void Shown() { S.Focus(null); bar.Refresh(); }
        public override void Refresh() { bar.Refresh(); Build(); }
        public override void Tick() { bar.Tick(); }

        void Build()
        {
            body.Children.Clear();
            cards.Clear();
            opens.Clear();
            if (page == 0) Overview(); else NewsPage(page == 1 ? library : latest);
            index = Math.Max(0, Math.Min(index, cards.Count - 1));
            dots.Children.Clear();
            for (int i = 0; i < 3; i++)
            {
                int to = i;
                Border dot = new Border { Background = Ui.Clear, Padding = new Thickness(9), Margin = new Thickness(0, -9, 0, -9), Cursor = Cursors.Hand, Child = new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Fill = Ui.White, Opacity = i == page ? 1 : 0.28 } };
                Ui.OnClick(dot, () => Turn(to - page));
                Ui.OnHover(dot, on => dot.Child.Opacity = to == page ? 1 : on ? 0.75 : 0.28);
                dots.Children.Add(dot);
            }
            Paint();
        }

        void Overview()
        {
            HubNumbers numbers = new HubNumbers(S);

            StackPanel who = new StackPanel { Width = 300, VerticalAlignment = VerticalAlignment.Center };
            Avatar face = new Avatar(S, 120) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) };
            who.Children.Add(face);
            who.Children.Add(Ui.Text(S.PlayerName, 36, Ui.White, Ui.Semi));
            who.Children.Add(Ui.Text(numbers.Kind, 25, Ui.Soft, Ui.Semi));
            TextBlock total = Ui.Text(Lang.F("Total play time: {0}", numbers.Total), 21, Ui.Soft, Ui.Normal);
            total.Margin = new Thickness(0, 8, 0, 0);
            who.Children.Add(total);

            WrapPanel stats = new WrapPanel { Width = 540 };
            foreach (string[] x in numbers.All)
            {
                StackPanel p = new StackPanel();
                p.Children.Add(Ui.Text(x[0], 16.5, Ui.Soft, Ui.Normal));
                TextBlock v = Ui.Text(x[1], x[1].Length > 6 ? 28 : 36, Ui.White, Ui.Semi);
                v.Margin = new Thickness(0, 14, 0, 0);
                p.Children.Add(v);
                stats.Children.Add(new Border { Child = p, Width = 170, Height = 122, Margin = new Thickness(5), Padding = new Thickness(16, 12, 2, 8), CornerRadius = new CornerRadius(16), Background = Ui.Panel, BorderBrush = Ui.Panel, BorderThickness = new Thickness(1) });
            }
            Framed box = new Framed { Child = Ui.Row(who, stats), Width = 930, Height = 320, Padding = new Thickness(40, 0, 24, 0) };
            stats.VerticalAlignment = VerticalAlignment.Center;
            body.Children.Add(Ui.At(box, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 124, 0, 0));

            for (int i = 0; i < 2; i++)
            {
                int n = i;
                double x = i == 0 ? 218 : 984;
                TextBlock h = Ui.Text(Lang.T(Titles3[i + 1]), 31, Ui.Rim, Ui.Semi);
                h.Width = 718;
                h.TextAlignment = TextAlignment.Center;
                body.Children.Add(Ui.At(h, HorizontalAlignment.Left, VerticalAlignment.Top, x, 478, 0, 0));
                WideCard c = new WideCard(S, 718, 420, () => { index = n; Open(); }, () => Hover(n));
                cards.Add(c);
                opens.Add(null);
                body.Children.Add(Ui.At(c, HorizontalAlignment.Left, VerticalAlignment.Top, x, 538, 0, 0));
            }
            Rotate();
        }

        void Rotate()
        {
            if (page != 0 || cards.Count < 2) return;
            for (int i = 0; i < 2; i++)
            {
                List<NewsItem> l = i == 0 ? library : latest;
                if (l == null || l.Count == 0)
                {
                    cards[i].News(new NewsItem { Title = l == null ? Lang.T("Loading...") : i == 0 ? Lang.T(Net.Why("No news for your games")) : Lang.T(Net.Why("News could not be loaded")), From = i == 0 ? Lang.T("From Steam") : (Net.Online ? Lang.T("Check your connection") : "G-Port"), When = DateTime.UtcNow });
                    opens[i] = null;
                    continue;
                }
                if (turn > 0 && l.Count == 1) continue;
                NewsItem n = l[turn % l.Count];
                cards[i].News(n);
                opens[i] = () => S.OpenWeb(n.Link);
            }
        }

        void NewsPage(List<NewsItem> l)
        {
            TextBlock h = Ui.Text(Lang.T(Titles3[page]), 38, Ui.Rim, Ui.Semi);
            body.Children.Add(Ui.At(h, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 116, 0, 0));
            if (l == null || l.Count == 0)
            {
                body.Children.Add(Ui.At(Ui.Text(loaded ? Lang.T("Nothing to show right now.") : Lang.T("Loading..."), 26, Ui.Soft, Ui.Normal), HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
                return;
            }
            for (int i = 0; i < Math.Min(6, l.Count); i++)
            {
                int k = i;
                NewsItem n = l[i];
                WideCard c = new WideCard(S, 560, 370, () => { index = k; Open(); }, () => Hover(k));
                c.News(n);
                cards.Add(c);
                opens.Add(() => S.OpenWeb(n.Link));
                body.Children.Add(Ui.At(c, HorizontalAlignment.Left, VerticalAlignment.Top, 90 + i % 3 * 590, 188 + i / 3 * 396, 0, 0));
            }
        }

        void Hover(int n) { bar.SetActive(false); index = n; Paint(); }
        void Paint() { for (int i = 0; i < cards.Count; i++) cards[i].Focused(i == index && !bar.Active); }
        void Open() { if (index < opens.Count && opens[index] != null) { S.Audio.Play(Sfx.Select); opens[index](); } }

        void Turn(int d)
        {
            int to = page + d;
            if (to < 0 || to > 2) return;
            page = to;
            index = 0;
            S.Audio.Play(Sfx.Tab);
            Build();
            body.BeginAnimation(OpacityProperty, null);
            body.Opacity = 0;
            Ui.To(body, OpacityProperty, 1, 260);
        }

        public override void OnWheel(int d) { Turn(-d); }

        public override void OnNav(Nav n)
        {
            if (n == Nav.PrevTab) { Turn(-1); return; }
            if (n == Nav.NextTab) { Turn(1); return; }
            if (n == Nav.Back) { S.GoBack(); return; }
            if (bar.Active)
            {
                if (n == Nav.Down) { S.Audio.Play(Sfx.Move); bar.SetActive(false); Paint(); } else bar.OnNav(n);
                return;
            }
            int across = page == 0 ? 2 : 3, to = index;
            if (n == Nav.Accept) { Open(); return; }
            if (n == Nav.Up) { if (index < across) { S.Audio.Play(Sfx.Move); bar.SetActive(true); Paint(); return; } to -= across; }
            else if (n == Nav.Down) to += across;
            else if (n == Nav.Left) { if (index % across > 0) to--; else { Turn(-1); return; } }
            else if (n == Nav.Right) { if (index % across < across - 1 && index + 1 < cards.Count) to++; else { Turn(1); return; } }
            if (to == index || to < 0 || to >= cards.Count) return;
            index = to;
            S.Audio.Play(Sfx.Move);
            Paint();
        }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.NextTab, Lang.T("Switch page")), new Hint(Nav.Accept, Lang.T("Read")), new Hint(Nav.Back, Lang.T("Games")) }; } }
    }

    /// <summary>What is on offer on Steam. Choosing something opens its Steam page; nothing is bought from here.</summary>
    public class StoreScreen : View
    {
        internal static readonly string[] Names = { "Deals", "New", "Popular", "Upcoming" }, Keys = { "specials", "new_releases", "top_sellers", "coming_soon" };
        const double CardW = 524, CardH = 246, Step = 560;
        readonly TopBar bar;
        readonly List<Pill> tabs = new List<Pill>();
        readonly Framed spot = new Framed();
        readonly Border spotArt = new Border(), spotPicture = Ui.Unmirrored(new Border { CornerRadius = new CornerRadius(20) });
        readonly StackPanel spotWords = new StackPanel();
        readonly ScaleTransform spotScale = new ScaleTransform(1, 1);
        readonly Canvas row = new Canvas();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly List<WideCard> cards = new List<WideCard>();
        readonly TextBlock message;
        List<StoreItem> items = new List<StoreItem>();
        int tab, index, ticket, picture; // index 0 is the spotlight, the rest are in the row

        public StoreScreen(Shell s) : base(s)
        {
            Background = Ui.Clear;
            bar = new TopBar(s, "Store");

            Grid big = new Grid();
            spotArt.Child = spotPicture; // the fade is mirrored with the page, the picture is not
            spotArt.HorizontalAlignment = HorizontalAlignment.Right;
            spotArt.Width = 1180;
            LinearGradientBrush fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.5));
            fade.Freeze();
            spotArt.OpacityMask = fade;
            big.Children.Add(spotArt);
            Ui.At(spotWords, HorizontalAlignment.Left, VerticalAlignment.Center, 52, 0, 0, 0);
            spotWords.Width = 700;
            big.Children.Add(spotWords);
            spot.Child = big;
            spot.Width = 1700;
            spot.Height = 400;
            spot.Cursor = Cursors.Hand;
            spot.RenderTransformOrigin = new Point(0.5, 0.5);
            spot.RenderTransform = spotScale;
            Ui.OnClick(spot, () => { Hover(0); Open(); });
            spot.MouseEnter += delegate { if (Shell.MouseMoved) Hover(0); };
            Children.Add(Ui.At(spot, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 192, 0, 0));

            StackPanel names = Ui.Row();
            for (int i = 0; i < Names.Length; i++)
            {
                int n = i;
                Pill p = new Pill(null, Lang.T(Names[i]), () => Open(n)) { Tab = true, Height = 54, Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(26, 0, 26, 2) };
                tabs.Add(p);
                names.Children.Add(p);
            }
            Children.Add(Ui.At(names, HorizontalAlignment.Left, VerticalAlignment.Top, 110, 114, 0, 0));
            Children.Add(Ui.At(Ui.Text(Lang.T("Steam Store"), 24, Ui.Soft, Ui.Semi), HorizontalAlignment.Right, VerticalAlignment.Top, 0, 122, 112, 0));

            row.RenderTransform = slide;
            row.Height = CardH;
            Children.Add(Ui.At(row, HorizontalAlignment.Stretch, VerticalAlignment.Top, 0, 668, 0, 0));
            message = Ui.Text("", 26, Ui.Soft, Ui.Normal);
            Children.Add(Ui.At(message, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
            Children.Add(bar);
            Open(0);
        }

        void Open(int n)
        {
            tab = n;
            index = 0;
            items = new List<StoreItem>();
            for (int i = 0; i < tabs.Count; i++) tabs[i].Strong = i == n;
            message.Text = Lang.T("Loading...");
            Build();
            int mine = ++ticket;
            Net.Later("Store", () => Feeds.Store(Keys[n]), r =>
            {
                if (mine != ticket) return;
                items = r ?? new List<StoreItem>();
                message.Text = items.Count == 0 ? Lang.T(Net.Why("The store could not be loaded. Check your connection and try again.")) : "";
                Build();
            });
        }

        void Build()
        {
            row.Children.Clear();
            cards.Clear();
            spot.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Hidden;
            if (items.Count > 0) Spotlight(items[0]);
            for (int i = 1; i < items.Count; i++)
            {
                int n = i;
                WideCard c = new WideCard(S, CardW, CardH, () => { Hover(n); Open(); }, () => Hover(n));
                c.Item(items[i]);
                Canvas.SetLeft(c, 110 + (i - 1) * Step);
                cards.Add(c);
                row.Children.Add(c);
            }
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            slide.X = 0;
            Paint();
        }

        void Spotlight(StoreItem i)
        {
            spotWords.Children.Clear();
            spotWords.Children.Add(new Border { Child = Ui.Text(Lang.T("Spotlight"), 19, Ui.Rim, Ui.Semi), BorderBrush = Ui.Rim, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 3, 14, 6), HorizontalAlignment = HorizontalAlignment.Left });
            TextBlock t = Ui.Quote(Ui.Text(i.Name, 52, Ui.White, Ui.Semi));
            t.TextWrapping = TextWrapping.Wrap;
            t.MaxHeight = 142;
            t.Margin = new Thickness(0, 14, 0, 0);
            spotWords.Children.Add(t);
            if (!string.IsNullOrEmpty(i.About))
            {
                TextBlock a = Ui.Quote(Ui.Text(i.About, 20, Ui.Soft, Ui.Normal));
                a.TextWrapping = TextWrapping.Wrap;
                a.MaxHeight = 78;
                a.Margin = new Thickness(0, 8, 0, 0);
                spotWords.Children.Add(a);
            }
            StackPanel p = WideCard.PriceRow(i, 30);
            p.Margin = new Thickness(0, 20, 0, 0);
            spotWords.Children.Add(p);

            int mine = ++picture;
            spotPicture.Background = null;
            string url = i.Hero ?? i.Image;
            Net.Later("Spotlight", () => Net.Picture(url), f => Images.Load(f, 1600, b =>
            {
                if (b == null || mine != picture) return;
                spotPicture.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
            }));
        }

        void Hover(int n) { bar.SetActive(false); index = n; Paint(); }

        void Paint()
        {
            bool on = !bar.Active;
            spot.BorderThickness = new Thickness(on && index == 0 ? 4 : 1.5);
            Ui.To(spotScale, ScaleTransform.ScaleXProperty, on && index == 0 ? 1.012 : 1, 180);
            Ui.To(spotScale, ScaleTransform.ScaleYProperty, on && index == 0 ? 1.012 : 1, 180);
            for (int i = 0; i < cards.Count; i++) cards[i].Focused(on && i == index - 1);
        }

        void Move(int to)
        {
            if (to == index || to < 0 || to >= items.Count) return;
            index = to;
            S.Audio.Play(Sfx.Move);
            int first = Math.Max(0, Math.Min(index - 2, items.Count - 4));
            Ui.To(slide, TranslateTransform.XProperty, -first * Step, 240);
            Paint();
        }

        void Open()
        {
            if (index >= items.Count) return;
            S.Audio.Play(Sfx.Select);
            S.OpenStorePage(items[index].Id);
        }

        void Turn(int d)
        {
            int to = tab + d;
            if (to < 0 || to >= Names.Length) return;
            S.Audio.Play(Sfx.Tab);
            Open(to);
        }

        public override void Shown() { S.Focus(null); bar.Refresh(); }
        public override void Refresh() { bar.Refresh(); }
        public override void Tick() { bar.Tick(); }
        public override void OnWheel(int d) { bar.SetActive(false); Move(index - d); }

        public override void OnNav(Nav n)
        {
            if (n == Nav.PrevTab) Turn(-1);
            else if (n == Nav.NextTab) Turn(1);
            else if (n == Nav.Back) S.GoBack();
            else if (bar.Active) { if (n == Nav.Down) { S.Audio.Play(Sfx.Move); bar.SetActive(false); Paint(); } else bar.OnNav(n); }
            else if (n == Nav.Accept) Open();
            else if (n == Nav.Up) { if (index == 0) { S.Audio.Play(Sfx.Move); bar.SetActive(true); Paint(); } else Move(0); }
            else if (n == Nav.Down) { if (index == 0) Move(1); }
            else if (n == Nav.Left) { if (index > 1) Move(index - 1); }
            else if (n == Nav.Right) { if (index > 0) Move(index + 1); }
        }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.NextTab, Lang.T("Switch section")), new Hint(Nav.Accept, Lang.T("Open in Steam")), new Hint(Nav.Back, Lang.T("Games")) }; } }
    }
}
