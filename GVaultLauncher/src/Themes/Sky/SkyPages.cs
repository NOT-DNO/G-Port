using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

// The pages of the Sky theme. Each has a layout of its own; the painting, the page out of focus and the bar are what they share.
namespace GVault
{
    /// <summary>Soft shadows on the sky.</summary>
    static class Shade
    {
        static ImageBrush under;

        /// <summary>For a cover. Drawn once: a real shadow under every cover would cost too much.</summary>
        public static Border Under()
        {
            if (under == null)
            {
                const int W = 126, H = 178;
                byte[] a = new byte[W * H * 4];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        double dx = Math.Max(0, Math.Abs(x - W / 2.0) - (W / 2.0 - 24)), dy = Math.Max(0, Math.Abs(y - H / 2.0) - (H / 2.0 - 24)), v = Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy) / 23);
                        v = 0.3 * v * v * (3 - 2 * v);
                        int o = (y * W + x) * 4;
                        a[o] = (byte)(92 * v);
                        a[o + 1] = (byte)(70 * v);
                        a[o + 2] = (byte)(24 * v);
                        a[o + 3] = (byte)(255 * v);
                    }
                BitmapSource b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, a, W * 4);
                b.Freeze();
                under = new ImageBrush(b) { Stretch = Stretch.Fill };
                under.Freeze();
            }
            return new Border { Background = under, Margin = new Thickness(-17, -8, -17, -30), IsHitTestVisible = false };
        }

        public static readonly Brush Slip = Ui.Solid(178, 255, 255, 255);
    }

    /// <summary>The soft shadow of a slip that lies higher. Drawn as shapes: they stay smooth while it moves, which a computed shadow does not.</summary>
    class Lift : FrameworkElement
    {
        const int Steps = 14;
        static readonly Brush Veil = Ui.Solid(6, 24, 62, 84);
        readonly double round;
        public Lift(double round) { this.round = round; IsHitTestVisible = false; }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 8 || h < 8) return;
            for (int i = 0; i < Steps; i++)
            {
                double by = 20 - i * 1.9; // from the outside in
                Rect r = new Rect(0, 9, w, h);
                if (w + 2 * by < 4 || h + 2 * by < 4) return;
                r.Inflate(by, by);
                d.DrawRoundedRectangle(Veil, null, r, Math.Max(2, round + by), Math.Max(2, round + by));
            }
        }
    }

    /// <summary>A white slip with round corners. The one with the focus is whiter and lies higher.</summary>
    class Slip : Grid
    {
        readonly Lift back;
        readonly Border face;
        public readonly Grid In = new Grid();
        bool on, over;

        public Slip(double wide, double high, double round, Action click, Action hover)
        {
            Width = wide;
            Height = high;
            CornerRadius r = new CornerRadius(round);
            back = new Lift(round) { Opacity = 0 };
            face = new Border { CornerRadius = r, Background = Shade.Slip, BorderThickness = new Thickness(3), BorderBrush = Ui.Clear, Child = In };
            Children.Add(back);
            Children.Add(face);
            if (click == null) return;
            Cursor = Cursors.Hand;
            Ui.OnClick(this, click);
            if (hover != null) MouseEnter += delegate { if (Shell.MouseMoved) hover(); };
            else Ui.OnHover(this, yes => { over = yes; Ui.To(back, OpacityProperty, on ? 1 : over ? 0.7 : 0, 160); Fill(); });
        }

        /// <summary>One shape and one colour, never one over another: that would show at the corners. One that is white already gets an edge under the pointer.</summary>
        void Fill()
        {
            face.Background = on && Ink ? Ui.White : on || over ? Ui.Paper : Shade.Slip;
            // The dark one needs no edge of its own: two of the same colour still show a hairline where they meet.
            face.BorderThickness = new Thickness(on && Ink ? 0 : 3);
            In.Margin = new Thickness(on && Ink ? 3 : 0);
            face.BorderBrush = on && (Edged || Ink) ? Ui.White : on && over ? Ui.Soft : on || over ? (Brush)Ui.Paper : Ui.Clear;
        }

        /// <summary>Its shadow reaches out of it. With a width that is no whole number of dots it would be cut off at its edge, as a dark square behind the round corners.</summary>
        protected override Geometry GetLayoutClip(Size room) { return null; }

        public bool Edged, Ink; // Ink: the open one is dark, with light words
        public bool On
        {
            get { return on; }
            set
            {
                bool same = value == on;
                on = value;
                Fill();
                if (same) return;
                Ui.To(back, OpacityProperty, on ? 1 : 0, 180);
                Panel.SetZIndex(this, on ? 5 : 0);
            }
        }
    }

    /// <summary>What the pages of the Sky theme share: the bar, the keys, and a picture painted on the sky.</summary>
    public abstract class SkyPage : View
    {
        protected readonly TopBar Bar;
        int ticket;

        protected SkyPage(Shell s, string here) : base(s)
        {
            Background = Ui.Clear;
            Bar = new TopBar(s, here);
        }

        protected abstract void Accept();
        /// <summary>False if there is nothing that way.</summary>
        protected abstract bool Step(Nav n);
        protected virtual void Paint() { }
        /// <summary>The keys that go to another part: -1 or 1.</summary>
        protected virtual void Turn(int d) { }
        protected virtual void Leave() { S.GoBack(); }

        protected void Put(FrameworkElement e, double x, double y) { Children.Add(Ui.At(e, HorizontalAlignment.Left, VerticalAlignment.Top, x, y, 0, 0)); }
        protected static TextBlock Bold(string s, double size) { TextBlock t = Ui.Text(s, size, Ui.White, Ui.Semi); t.FontWeight = FontWeights.Bold; return t; }

        /// <summary>A name in very large letters. Long ones are smaller; there is room for so many lines.</summary>
        protected static void Titled(TextBlock t, string s, double[] sizes, int[] upTo, double wide)
        {
            int i = 0;
            while (i < upTo.Length && s.Length > upTo[i]) i++;
            t.Text = Lang.Name(s);
            t.FontSize = sizes[i];
            t.LineHeight = Math.Round(sizes[i] * 1.2);
            t.MaxWidth = wide;
            bool two = i == upTo.Length;
            t.TextWrapping = two ? TextWrapping.Wrap : TextWrapping.NoWrap;
            t.MaxHeight = two ? 2 * t.LineHeight + 2 : double.PositiveInfinity;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
        }

        protected static void Fade(UIElement e) { e.BeginAnimation(OpacityProperty, null); e.Opacity = 0; Ui.To(e, OpacityProperty, 1, 340, 60, null); }

        /// <summary>Paints a picture that may still have to come from the web.</summary>
        protected void Sky(string url, Canvass shape)
        {
            int mine = ++ticket;
            string f = Net.Kept(url);
            if (f != null || url == null) { S.Painting.Show(f, shape); return; }
            S.Painting.Melt();
            Ui.After(140, () =>
            {
                if (mine != ticket || !S.IsFront(this)) return;
                Net.Later("Picture", () => Net.Picture(url), x => { if (x != null && mine == ticket && S.IsFront(this)) S.Painting.Show(x, shape); });
            });
        }

        protected void Ahead(IEnumerable<string> urls)
        {
            List<string> l = urls.Where(x => x != null).Take(3).ToList();
            if (l.All(x => Net.Kept(x) != null)) { S.Painting.Next(l.Select(Net.Kept)); return; }
            Net.Later("Pictures ahead", () => { foreach (string x in l) Net.Picture(x); return ""; }, x => { if (S.IsFront(this)) S.Painting.Next(l.Select(Net.Kept)); });
        }

        public override bool Paints { get { return true; } }
        public override double HintsFromBottom { get { return 46; } }
        public override void Shown() { Bar.Refresh(); Bar.SetActive(false); Paint(); }
        public override void Refresh() { Bar.Refresh(); }
        public override void Tick() { Bar.Tick(); }
        public override void OnWheel(int d) { Bar.SetActive(false); if (Step(d > 0 ? Nav.Up : Nav.Down)) S.Audio.Play(Sfx.Move); Paint(); }

        public override void OnNav(Nav n)
        {
            if (n == Nav.PrevTab || n == Nav.NextTab) Turn(n == Nav.PrevTab ? -1 : 1);
            else if (n == Nav.Back) Leave();
            else if (Bar.Active) { if (n == Nav.Down) { S.Audio.Play(Sfx.Move); Bar.SetActive(false); Paint(); } else Bar.OnNav(n); }
            else if (n == Nav.Accept) Accept();
            else if (Step(n)) { S.Audio.Play(Sfx.Move); Paint(); S.UpdateHints(); }
            else if (n == Nav.Up) { S.Audio.Play(Sfx.Move); Bar.SetActive(true); Paint(); }
        }
    }

    /// <summary>The hub: the news as a row of pictures, of which the chosen one opens wide, and under it what you play most.</summary>
    public class SkyHub : SkyPage
    {
        const double Wide = 1716, Narrow = 166, Gap = 18, High = 486;
        const int Fit = 5;
        class Story { public NewsItem Item; public Border All; public StackPanel Words; public Slip Under; public bool Asked, Painted; }
        readonly Canvas row = new Canvas { Width = Wide, Height = High };
        readonly List<Border> tabs = new List<Border>();
        readonly List<Story> stories = new List<Story>();
        readonly StackPanel shelf = Ui.Row();
        readonly List<Slip> mine = new List<Slip>();
        readonly TextBlock message = Ui.Text("", 28, Ui.White, Ui.Normal);
        List<Game> most = new List<Game>();
        List<NewsItem> library = Feeds.Known("library"), latest = Feeds.Known("latest");
        bool askedLibrary, askedLatest, below; // below: the selection is among the games
        int at, first, own, part;

        public SkyHub(Shell s) : base(s, "Hub")
        {
            StackPanel names = Ui.Row();
            foreach (string name in new[] { "Library news", "Latest news" })
            {
                int n = tabs.Count;
                Border b = new Border { Child = Bold(Lang.T(name), 32), Background = Ui.Clear, Padding = new Thickness(0, 4, 0, 6), Margin = new Thickness(0, 0, 40, 0), Cursor = Cursors.Hand };
                Ui.OnClick(b, () => { if (n != part) Turn(1); });
                Ui.OnHover(b, on => Ui.To(b.Child, OpacityProperty, n == part ? 1 : on ? 0.85 : 0.45, 120));
                tabs.Add(b);
                names.Children.Add(b);
            }
            Put(names, 102, 108);
            Put(row, 102, 178);
            Put(message, 102, 380);
            Put(shelf, 102, 738);
            Put(Ui.Text(Lang.T("Most played"), 24, Ui.White, Ui.Semi), 102, 688);
            Children.Add(Bar);
            Me();
            Open();
            List<Game> games = S.VisibleGames().ToList();
            Net.Later("Library news", () => Feeds.Library(games), r => { askedLibrary = true; bool other = Other(library, r); if (r != null && r.Count > 0) library = r; if (part == 0 && other) Open(); });
            Net.Later("Latest news", () => Feeds.Latest(), r => { askedLatest = true; bool other = Other(latest, r); if (r != null && r.Count > 0) latest = r; if (part == 1 && other) Open(); });
        }

        /// <summary>Whether there is something else to show than before. Someone reading further along is left alone.</summary>
        bool Other(List<NewsItem> had, List<NewsItem> now) { return had == null || (now != null && now.Count > 0 && at == 0 && now[0].Link != had[0].Link); }

        void Me()
        {
            shelf.Children.Clear();
            mine.Clear();
            List<Game> all = S.VisibleGames().Where(g => !g.IsApp).ToList();
            most = all.Where(g => g.TotalSeconds > 0).OrderByDescending(g => g.TotalSeconds).Take(4).ToList();
            own = Math.Max(0, Math.Min(own, most.Count - 1));
            if (most.Count == 0) below = false;
            Slip total = new Slip(330, 190, 24, null, null) { Margin = new Thickness(0, 0, 16.5, 0) };
            total.In.Children.Add(new Border { Background = Ui.White, CornerRadius = new CornerRadius(22) });
            StackPanel sum = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(28, 0, 16, 6) };
            TextBlock big = Bold(Lang.LongTime(all.Sum(g => g.TotalSeconds)), 68);
            foreach (TextBlock t in new[] { Ui.Text(Lang.T("Playtime"), 20, Ui.Dark, Ui.Normal), big, Ui.Text(Lang.F("in {0}", Lang.Games(all.Count)), 20, Ui.Dark, Ui.Normal) }) { t.Foreground = Ui.Dark; sum.Children.Add(t); }
            total.In.Children.Add(sum);
            shelf.Children.Add(total);
            for (int i = 0; i < most.Count; i++)
            {
                int n = i;
                Game g = most[i];
                Slip x = new Slip(330, 190, 24, () => { below = true; own = n; Accept(); }, () => { Bar.SetActive(false); below = true; own = n; Paint(); S.UpdateHints(); }) { Margin = new Thickness(0, 0, 16.5, 0), Edged = true };
                Border cover = Ui.Unmirrored(new Border { Width = 106, Height = 156, CornerRadius = new CornerRadius(12), Background = Card.Plain(g.Title) });
                Images.Load(g.CoverPath, 240, b =>
                {
                    if (b == null) return;
                    ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                    k.Freeze();
                    cover.Background = k;
                });
                x.In.Children.Add(Ui.At(cover, HorizontalAlignment.Left, VerticalAlignment.Center, 14, 0, 0, 0));
                TextBlock name = Ui.Lines(g.Title, 23, 90, Ui.White, Ui.Semi), time = Ui.Text(Lang.ShortTime(g.TotalSeconds), 21, Ui.Soft, Ui.Normal);
                time.Margin = new Thickness(0, 6, 0, 0);
                StackPanel words = new StackPanel { Width = 176 };
                words.Children.Add(name);
                words.Children.Add(time);
                x.In.Children.Add(Ui.At(words, HorizontalAlignment.Left, VerticalAlignment.Center, 136, 0, 0, 0));
                mine.Add(x);
                shelf.Children.Add(x);
            }
        }

        void Open()
        {
            List<NewsItem> news = (part == 0 ? library : latest) ?? new List<NewsItem>();
            for (int i = 0; i < tabs.Count; i++) { tabs[i].Child.BeginAnimation(OpacityProperty, null); tabs[i].Child.Opacity = i == part ? 1 : tabs[i].IsMouseOver ? 0.85 : 0.45; }
            at = first = 0;
            over = -1;
            row.Children.Clear();
            stories.Clear();
            foreach (NewsItem item in news.Take(24))
            {
                int n = stories.Count;
                Story x = new Story { Item = item };
                x.Under = new Slip(10, 112, 18, null, null) { On = true, Opacity = 0, IsHitTestVisible = false };
                TextBlock title = Ui.Lines(item.Title, 27, 68, Ui.White, Ui.Semi), from = Ui.Text(Lang.Name(item.From) + "  \u00B7  " + item.Age, 19, Ui.Soft, Ui.Normal);
                title.FontWeight = FontWeights.Bold;
                if (item.Title.Length > 58) { title.FontSize = 22; title.LineHeight = 27; title.MaxHeight = 56; }
                Ui.Quote(title);
                from.Margin = new Thickness(0, 4, 0, 0);
                x.Words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(26, 0, 26, 2) };
                x.Words.Children.Add(title);
                x.Words.Children.Add(from);
                x.Under.In.Children.Add(x.Words);
                x.All = new Border { Height = High, CornerRadius = new CornerRadius(28), BorderThickness = new Thickness(6), BorderBrush = Ui.Clear, Background = Ui.Panel, Cursor = Cursors.Hand, Child = new Grid { ClipToBounds = true, Children = { Ui.At(x.Under, HorizontalAlignment.Left, VerticalAlignment.Bottom, 14, 0, 0, 14) } } };
                Ui.OnClick(x.All, () => { Bar.SetActive(false); below = false; if (n == at) Accept(); else { S.Audio.Play(Sfx.Move); Go(n); Paint(); S.UpdateHints(); } });
                Ui.OnHover(x.All, on => { over = on ? n : over == n ? -1 : over; Paint(); });
                stories.Add(x);
                row.Children.Add(x.All);
            }
            bool any = stories.Count > 0, asked = part == 0 ? askedLibrary : askedLatest;
            message.Text = any ? "" : !asked ? Lang.T("Loading...") : Lang.T(Net.Why(part == 0 ? "No news for your games" : "News could not be loaded"));
            Place(false);
            if (S.IsFront(this)) Picture();
            Paint();
            S.UpdateHints();
        }

        int over = -1; // the story under the pointer
        double Broad { get { return Wide - (Math.Min(Fit, stories.Count) - 1) * (Narrow + Gap); } }

        static void Set(FrameworkElement e, DependencyProperty p, double to, bool animate) { if (animate) Ui.To(e, p, to, 360); else { e.BeginAnimation(p, null); e.SetValue(p, to); } }

        /// <summary>The chosen one is wide. A closed one opens where it was clicked, so it never leaves the pointer.</summary>
        void Place(bool animate)
        {
            first = Math.Max(0, Math.Min(Math.Max(first, at - Fit + 1), Math.Min(at, Math.Max(0, stories.Count - Fit))));
            double broad = Broad;
            for (int i = 0; i < stories.Count; i++)
            {
                Story x = stories[i];
                bool seen = i >= first && i < first + Fit, open = i == at, move = animate && i >= first - 2 && i < first + Fit + 2;
                Set(x.All, Canvas.LeftProperty, (i - first) * (Narrow + Gap) + (i > at ? broad - Narrow : 0), move);
                Set(x.All, WidthProperty, open ? broad : Narrow, move);
                Set(x.All, OpacityProperty, seen ? 1 : 0, move);
                x.All.IsHitTestVisible = seen;
                x.Under.Width = broad - 40;
                if (animate) Ui.To(x.Under, OpacityProperty, open ? 1 : 0, open ? 240 : 90, open ? 170 : 0, null);
                else Set(x.Under, OpacityProperty, open ? 1 : 0, false);
                if (i >= first - 1 && i <= first + Fit) Load(x);
            }
        }

        void Load(Story x)
        {
            if (x.Asked) return;
            x.Asked = true;
            if (x.Item.Image == null) { x.All.Background = Card.Plain(x.Item.From ?? ""); x.Painted = true; return; }
            int wide = (int)(1000 * Math.Max(1, BigPicture.ScreenHeight / 1080.0));
            Net.Later("Picture", () => Net.Picture(x.Item.Image), f => Images.Load(f, wide, b =>
            {
                if (b == null) { x.All.Background = Card.Plain(x.Item.From ?? ""); return; }
                ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                if (Lang.Rtl) k.RelativeTransform = new ScaleTransform(-1, 1, 0.5, 0.5); // the page is mirrored, the picture is not
                k.Freeze();
                x.All.Background = k;
                x.Painted = true;
            }));
        }

        void Go(int to) { at = to; Place(true); Picture(); }

        void Picture()
        {
            if (stories.Count == 0) { S.Painting.Show(S.Home.Instead, null); return; }
            Sky(stories[at].Item.Image, null); // out of focus behind the page
            Ahead(new[] { at + 1, at - 1 }.Where(i => i >= 0 && i < stories.Count).Select(i => stories[i].Item.Image));
        }

        protected override void Turn(int d)
        {
            part = 1 - part; // there are only two
            below = false;
            S.Audio.Play(Sfx.Tab);
            Bar.SetActive(false);
            Open();
            Fade(row);
        }

        protected override bool Step(Nav n)
        {
            int d = n == Nav.Right ? 1 : n == Nav.Left ? -1 : 0;
            if (below)
            {
                if (n == Nav.Up && stories.Count > 0) { below = false; return true; }
                if (d == 0 || own + d < 0 || own + d >= most.Count) return false;
                own += d;
                return true;
            }
            if (n == Nav.Down && most.Count > 0) { below = true; return true; }
            int to = n == Nav.First ? 0 : n == Nav.Last ? stories.Count - 1 : at + d;
            if (to == at || to < 0 || to >= stories.Count) return false;
            Go(to);
            return true;
        }

        public override void OnWheel(int d)
        {
            int to = at - d;
            if (to < 0 || to >= stories.Count) return;
            Bar.SetActive(false);
            below = false;
            S.Audio.Play(Sfx.Move);
            Go(to);
            Paint();
        }

        protected override void Paint()
        {
            for (int i = 0; i < stories.Count; i++) stories[i].All.BorderBrush = i == at && !below && !Bar.Active ? Ui.Paper : i == over ? Shade.Slip : Ui.Clear;
            for (int i = 0; i < mine.Count; i++) mine[i].On = i == own && below && !Bar.Active;
        }

        protected override void Accept()
        {
            if (below) { S.Audio.Play(Sfx.Open); S.Push(new GameScreen(S, most[own])); }
            else if (at < stories.Count) { S.Audio.Play(Sfx.Select); S.OpenWeb(stories[at].Item.Link); }
        }

        public override void Shown() { S.Focus(null, true); Picture(); base.Shown(); }
        public override void Refresh() { base.Refresh(); Me(); Paint(); }

        /// <summary>For the self-test.</summary>
        public int Stories { get { return stories.Count; } }
        public int At { get { return at; } }
        public bool AtGames { get { return below; } }
        public bool Painted { get { return stories.Skip(first).Take(Fit).All(x => x.Painted); } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, below ? Lang.T("Details") : Lang.T("Read")), new Hint(Nav.NextTab, Lang.T(part == 0 ? "Latest news" : "Library news")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }
    /// <summary>The store: the offers as white slips on the left, the chosen one painted large with its price.</summary>
    public class SkyStore : SkyPage
    {
        const double RowW = 640, Low = 112, High = 132, Pitch = 128;
        const int Fit = 6;
        class Row { public Slip All; public TextBlock Name, Price; }
        readonly Canvas list = new Canvas();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly List<Border> tabs = new List<Border>();
        readonly List<Row> rows = new List<Row>();
        readonly TextBlock head = Bold("", 72), about = Ui.Text("", 22, Ui.White, Ui.Normal), price = Bold("", 36), old = Ui.Text("", 25, Ui.Soft, Ui.Normal), message = Ui.Text("", 26, Ui.White, Ui.Normal);
        readonly StackPanel words = new StackPanel { Width = 900, Visibility = Visibility.Hidden };
        List<StoreItem> items = new List<StoreItem>();
        int part, at, first, asked;

        public SkyStore(Shell s) : base(s, "Store")
        {
            StackPanel names = Ui.Row();
            for (int i = 0; i < StoreScreen.Names.Length; i++)
            {
                int n = i;
                Border b = new Border { Child = Ui.Text(Lang.T(StoreScreen.Names[i]), 24, Ui.White, Ui.Normal), BorderThickness = new Thickness(0, 0, 0, 4), Background = Ui.Clear, Padding = new Thickness(0, 4, 0, 6), Margin = new Thickness(0, 0, 36, 0), Cursor = Cursors.Hand };
                Ui.OnClick(b, () => { S.Audio.Play(Sfx.Tab); Bar.SetActive(false); Open(n); });
                Ui.OnHover(b, on => { if (n == part) return; b.BorderBrush = on ? Ui.Soft : Ui.Clear; ((TextBlock)b.Child).Foreground = on ? Ui.White : Ui.Soft; });
                tabs.Add(b);
                names.Children.Add(b);
            }
            Put(names, 102, 118);
            list.RenderTransform = slide;
            Grid window = new Grid { ClipToBounds = true, Width = 720, Height = 6 + Fit * Pitch + 22, Children = { list } };
            Put(window, 62, 184);

            about.TextWrapping = TextWrapping.Wrap;
            about.LineHeight = 30;
            about.MaxHeight = 62;
            about.MaxWidth = 860;
            about.HorizontalAlignment = head.HorizontalAlignment = HorizontalAlignment.Left;
            about.Margin = new Thickness(2, 8, 0, 0);
            Pill open = new Pill(null, Lang.T("Open in Steam"), Accept) { Height = 62, MinWidth = 230, Strong = true, First = true };
            price.Margin = new Thickness(28, -2, 0, 0);
            old.TextDecorations = TextDecorations.Strikethrough;
            old.Margin = new Thickness(20, 4, 0, 0);
            StackPanel buy = Ui.Row(open, price, old);
            buy.Margin = new Thickness(0, 24, 0, 0);
            foreach (UIElement e in new UIElement[] { head, about, buy }) words.Children.Add(e);
            Put(words, 902, 700);
            message.TextWrapping = TextWrapping.Wrap;
            message.Width = 560;
            Put(message, 102, 210);
            Children.Add(Bar);
            Open(0);
        }

        void Open(int n)
        {
            part = n;
            for (int i = 0; i < tabs.Count; i++)
            {
                tabs[i].BorderBrush = i == n ? (Brush)Ui.White : Ui.Clear;
                TextBlock t = (TextBlock)tabs[i].Child;
                t.FontWeight = i == n ? FontWeights.Bold : FontWeights.Normal;
                t.Foreground = i == n ? Ui.White : Ui.Soft;
            }
            message.Text = Lang.T("Loading...");
            Fill(new List<StoreItem>());
            int mine = ++asked;
            Net.Later("Store", () => Feeds.Store(StoreScreen.Keys[n]), r =>
            {
                if (mine != asked) return;
                message.Text = r == null || r.Count == 0 ? Lang.T(Net.Why("The store could not be loaded. Check your connection and try again.")) : "";
                Fill(r ?? new List<StoreItem>());
            });
        }

        void Fill(List<StoreItem> l)
        {
            items = l;
            at = first = 0;
            list.Children.Clear();
            rows.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                int n = i;
                StoreItem x = items[i];
                Row r = new Row { All = new Slip(RowW, Low, 22, () => { Bar.SetActive(false); if (at == n) Accept(); else { Choose(n); Paint(); } }, () => { Bar.SetActive(false); Choose(n); Paint(); }) };
                Border picture = Ui.Unmirrored(new Border { Width = 148, Height = 84, CornerRadius = new CornerRadius(12), Background = Card.Plain(x.Name) });
                if (x.Image != null)
                    Net.Later("Picture", () => Net.Picture(x.Image), f => Images.Load(f, 320, b =>
                    {
                        if (b == null) return;
                        ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                        k.Freeze();
                        picture.Background = k;
                    }));
                r.All.In.Children.Add(Ui.At(picture, HorizontalAlignment.Left, VerticalAlignment.Center, 12, 0, 0, 0));
                r.Name = Ui.Lines(x.Name, 23, 62, Ui.White, Ui.Semi);
                r.Name.Width = 252;
                r.All.In.Children.Add(Ui.At(r.Name, HorizontalAlignment.Left, VerticalAlignment.Center, 182, 0, 0, 2));
                r.Price = Ui.Text(Lang.Number(Lang.Maybe(x.Price)), 23, Ui.White, Ui.Semi);
                r.Price.MaxWidth = 170;
                StackPanel cost = Ui.Row();
                if (x.Discount > 0)
                {
                    TextBlock off = Ui.Text(Lang.Number("-" + x.Discount + "%"), 20, Ui.Soft, Ui.Normal);
                    off.Margin = new Thickness(0, 0, 18, 0);
                    cost.Children.Add(off);
                }
                cost.Children.Add(r.Price);
                r.All.In.Children.Add(Ui.At(cost, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 26, 0));
                Canvas.SetLeft(r.All, 40);
                rows.Add(r);
                list.Children.Add(r.All);
            }
            Place(false);
            Tell();
            Paint();
        }

        static void Move(FrameworkElement e, DependencyProperty p, double to, bool animate) { if (animate) Ui.To(e, p, to, 200); else { e.BeginAnimation(p, null); e.SetValue(p, to); } }

        /// <summary>The chosen one is a little higher, downwards, so it never leaves the pointer.</summary>
        void Place(bool animate)
        {
            first = Math.Max(0, Math.Min(Math.Max(first, at - Fit + 1), Math.Min(at, Math.Max(0, items.Count - Fit))));
            for (int i = 0; i < rows.Count; i++)
            {
                Move(rows[i].All, Canvas.TopProperty, 12 + i * Pitch + (i > at ? High - Low : 0), animate);
                Move(rows[i].All, HeightProperty, i == at ? High : Low, animate);
            }
            double y = -first * Pitch;
            if (animate) { Ui.To(slide, TranslateTransform.YProperty, y, 220); return; }
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            slide.Y = y;
        }

        void Choose(int n)
        {
            if (n == at || n < 0 || n >= items.Count) return;
            at = n;
            Place(true);
            Tell();
        }

        static string Best(StoreItem i) { return i.Hero ?? i.HeroSmall ?? i.Image; }

        void Tell()
        {
            words.Visibility = at < items.Count ? Visibility.Visible : Visibility.Hidden;
            if (at >= items.Count) { if (S.IsFront(this)) S.Painting.Melt(); return; }
            StoreItem i = items[at];
            Titled(head, i.Name, new[] { 72.0, 54, 42 }, new[] { 20, 32 }, 900);
            Ui.Quote(head);
            about.Text = Lang.Name(i.About ?? "");
            Ui.Quote(about);
            about.Visibility = string.IsNullOrEmpty(i.About) ? Visibility.Collapsed : Visibility.Visible;
            price.Text = Lang.Number(Lang.Maybe(i.Price));
            old.Text = i.OldPrice == null ? "" : Lang.Number(i.OldPrice);
            Fade(words);
            if (S.IsFront(this)) Picture();
        }

        void Picture()
        {
            if (at >= items.Count) { S.Painting.Show(S.Home.Instead, null); return; }
            Sky(Best(items[at]), Canvass.Store);
            Ahead(items.Skip(at + 1).Take(2).Concat(items.Take(at).Skip(at - 1)).Select(Best));
        }

        protected override void Turn(int d)
        {
            int to = part + d;
            if (to < 0 || to >= tabs.Count) return;
            S.Audio.Play(Sfx.Tab);
            Bar.SetActive(false);
            Open(to);
        }

        protected override bool Step(Nav n)
        {
            int to = n == Nav.Up ? at - 1 : n == Nav.Down ? at + 1 : n == Nav.First ? 0 : n == Nav.Last ? items.Count - 1 : at;
            if (n == Nav.Left || n == Nav.Right) { Turn(n == Nav.Left ? -1 : 1); return false; }
            if (to == at || to < 0 || to >= items.Count) return false;
            Choose(to);
            return true;
        }

        protected override void Paint() { for (int i = 0; i < rows.Count; i++) { rows[i].All.Edged = !Bar.Active; rows[i].All.On = i == at; } }

        protected override void Accept()
        {
            if (at >= items.Count) return;
            S.Audio.Play(Sfx.Select);
            S.OpenStorePage(items[at].Id);
        }

        public override void Shown() { S.Focus(null); Picture(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Offers { get { return rows.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Open in Steam")), new Hint(Nav.NextTab, Lang.T("Switch section")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    /// <summary>The library: the chosen game as a wide horizon, and all covers in rows under it.</summary>
    public class SkyLibrary : SkyPage
    {
        int Columns = 8;
        double CardW = 197, CardH = 295, PitchX = 217, PitchY = 325; // by the size chosen in the settings
        const double Lead = 34;
        string cut;
        readonly Grid window;
        readonly Canvas canvas = new Canvas();
        readonly TranslateTransform offset = new TranslateTransform(), chipSlide = new TranslateTransform();
        readonly Dictionary<int, Card> live = new Dictionary<int, Card>();
        readonly Stack<Card> spare = new Stack<Card>();
        readonly TextBlock title = Bold("", 62), empty = Ui.Text("", 28, Ui.White, Ui.Normal);
        readonly StackPanel chips = Ui.Row(), tools = Ui.Row();
        readonly List<Border> chipList = new List<Border>();
        readonly Border band;
        readonly Pill sort;
        List<Game> games = new List<Game>();
        List<string> filters = new List<string>();
        string filter = "All";
        int index, zone = 1; // -1: how they are sorted, 0: the filters, 1: the covers

        public SkyLibrary(Shell s) : base(s, "Library")
        {
            canvas.RenderTransform = offset;
            window = new Grid { ClipToBounds = true, Height = 516, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 478, 0, 0), Children = { canvas } };
            Children.Add(window);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid name = new Grid { Height = 84, Children = { title } };
            title.HorizontalAlignment = HorizontalAlignment.Left;
            Put(name, 102, 396);

            sort = new Pill(Glyph.Sort, "", NextSort) { Height = 58, Strong = true, Margin = new Thickness(0, 0, 16, 0), Padding = new Thickness(24, 0, 26, 0) };
            sort.Hover = () => Zone(-1);
            chips.RenderTransform = chipSlide;
            band = new Border { Height = 58, MaxWidth = 940, CornerRadius = new CornerRadius(29), Background = Ui.PanelStrong, BorderThickness = new Thickness(3), Padding = new Thickness(5, 0, 5, 0), Child = new Grid { ClipToBounds = true, Children = { chips } } };
            tools.Children.Add(sort);
            tools.Children.Add(band);
            Children.Add(Ui.At(tools, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 408, 100, 0));
            Children.Add(Ui.At(empty, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 640, 0, 0));
            Children.Add(Bar);
            Refresh();
        }

        public override void Refresh()
        {
            base.Refresh();
            Cut();
            Game keep = index < games.Count ? games[index] : null;
            List<Game> all = S.VisibleGames().ToList(), hidden = S.HiddenGames().ToList(), had = games;
            List<string> want = LibraryScreen.Wanted(all, hidden);
            if (!want.Contains(filter)) filter = "All";
            games = LibraryScreen.Sorted((filter == "Hidden" ? hidden : all).Where(g => LibraryScreen.Matches(g, filter)), S.Settings.Sort).ToList();
            sort.Caption = Lang.T(LibraryScreen.Sorts.Contains(S.Settings.Sort) ? S.Settings.Sort : LibraryScreen.Sorts[0]);
            if (!want.SequenceEqual(filters)) { filters = want; Chips(); }
            empty.Text = games.Count > 0 ? "" : Lang.T("No games here yet. Add one, or add a games folder in Settings.");
            int at = keep == null ? -1 : games.IndexOf(keep);
            index = at >= 0 ? at : Math.Max(0, Math.Min(index, games.Count - 1));
            foreach (Card c in live.Values) { c.Visibility = Visibility.Collapsed; c.Focused(false, 1); spare.Push(c); }
            live.Clear();
            Place(false);
            Paint();
        }

        /// <summary>Everything measured for the size chosen in the settings.</summary>
        void Cut()
        {
            if (cut == S.Settings.TileSize) return;
            cut = S.Settings.TileSize;
            Func<double, double, double, double> z = (a, b, c) => HomeScreen.Sized(S.Settings, a, b, c);
            Columns = (int)z(11, 8, 6);
            CardW = z(141, 197, 264);
            CardH = z(211, 295, 396);
            PitchX = z(157.5, 217, 290.4);
            PitchY = z(234, 325, 430);
            canvas.Children.Clear();
            live.Clear();
            spare.Clear();
            LinearGradientBrush fade = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, 516) };
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.012));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.03));
            fade.GradientStops.Add(new GradientStop(Colors.Black, z(0.94, 0.72, 0.9)));
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.99));
            fade.Freeze();
            window.OpacityMask = fade;
        }

        void Chips()
        {
            chips.Children.Clear();
            chipList.Clear();
            foreach (string f in filters)
            {
                string name = f;
                TextBlock t = Ui.Text(Lang.Maybe(f), 21, Ui.White, Ui.Normal);
                Border b = new Border { Child = t, Height = 42, CornerRadius = new CornerRadius(21), Padding = new Thickness(20, 0, 20, 2), Background = Ui.Clear, Cursor = Cursors.Hand };
                Ui.OnClick(b, () => { zone = 1; Bar.SetActive(false); Filter(name); });
                Ui.OnHover(b, on => { if (name != filter) b.Background = on ? Shade.Slip : Ui.Clear; });
                chipList.Add(b);
                chips.Children.Add(b);
            }
        }

        void Filter(string f)
        {
            if (f == filter) return;
            filter = f;
            index = 0;
            games = new List<Game>();
            S.Audio.Play(Sfx.Tab);
            Refresh();
            chips.UpdateLayout();
            Border chip = chipList[filters.IndexOf(f)];
            double x = chip.TranslatePoint(new Point(0, 0), chips).X, room = ((Grid)band.Child).ActualWidth;
            Ui.To(chipSlide, TranslateTransform.XProperty, Math.Min(0, Math.Max(room - chips.ActualWidth, room / 2 - x)), 220);
        }

        void NextSort()
        {
            S.Settings.Sort = LibraryScreen.Sorts[(Array.IndexOf(LibraryScreen.Sorts, S.Settings.Sort) + 1) % LibraryScreen.Sorts.Length];
            S.Store.SaveSettings();
            S.Audio.Play(Sfx.Tab);
            index = 0;
            games = new List<Game>();
            Refresh();
        }

        void Zone(int z) { Bar.SetActive(false); zone = z; Paint(); }

        /// <summary>The row of the chosen game is always the upper one; the next one fades out under it.</summary>
        void Place(bool animate)
        {
            int row = index / Columns;
            double y = -row * PitchY;
            if (animate) Ui.To(offset, TranslateTransform.YProperty, y, 280);
            else { offset.BeginAnimation(TranslateTransform.YProperty, null); offset.Y = y; }
            int from = Math.Max(0, (row - 1) * Columns), to = Math.Min(games.Count, (row + 3) * Columns);
            foreach (int k in live.Keys.Where(k => k < from || k >= to).ToList()) { Card c = live[k]; c.Visibility = Visibility.Collapsed; c.Focused(false, 1); spare.Push(c); live.Remove(k); }
            for (int i = from; i < to; i++)
            {
                Card c;
                if (live.TryGetValue(i, out c)) continue;
                c = spare.Count > 0 ? spare.Pop() : NewCard();
                c.Visibility = Visibility.Visible;
                c.Tag = i;
                Canvas.SetLeft(c, 102 + i % Columns * PitchX);
                Canvas.SetTop(c, Lead + i / Columns * PitchY);
                c.ShowGame(games[i], CardW > 200 ? 560 : 400, null);
                live[i] = c;
            }
            Tell(animate);
        }

        Card NewCard()
        {
            Card c = new Card(14) { Width = CardW, Height = CardH, KeepTop = true };
            // Only in the upper row: one below would run up from under the pointer.
            c.MouseEnter += delegate { int n = (int)c.Tag; if (Shell.MouseMoved && n / Columns == index / Columns) Pick(n, false); };
            Ui.OnClick(c, () => { int n = (int)c.Tag; if (n == index) { Zone(1); Accept(); } else Pick(n, true); });
            c.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) Pick((int)c.Tag, true); };
            canvas.Children.Add(c);
            return c;
        }

        void Pick(int n, bool sound)
        {
            Bar.SetActive(false);
            zone = 1;
            if (n != index) { index = n; if (sound) S.Audio.Play(Sfx.Move); Place(true); }
            Paint();
        }

        void Tell(bool animate)
        {
            Game g = index < games.Count ? games[index] : null;
            string s = g == null ? "" : g.Title;
            tools.Measure(new Size(double.PositiveInfinity, 60));
            double room = 1716 - tools.DesiredSize.Width - 30;
            double size = Math.Min(62, room / Math.Max(1, s.Length) / 0.56);
            title.FontSize = Math.Max(34, size);
            title.MaxWidth = Math.Max(200, room);
            title.Text = Lang.Name(s);
            if (animate) Fade(title);
            if (S.IsFront(this)) Picture(g);
        }

        void Picture(Game g)
        {
            S.Focus(g, true);
            S.Painting.Show(g == null ? S.Home.Instead : Shell.PictureOf(g), g == null ? null : Canvass.Library);
            S.Painting.Next(new[] { index + 1, index - 1, index + Columns }.Where(i => i >= 0 && i < games.Count).Select(i => Shell.PictureOf(games[i])));
        }

        protected override void Paint()
        {
            foreach (KeyValuePair<int, Card> c in live) c.Value.Focused(c.Key == index && zone == 1 && !Bar.Active, 1.085);
            sort.HasFocus = zone == -1 && !Bar.Active;
            band.BorderBrush = zone == 0 && !Bar.Active ? (Brush)Ui.White : Ui.Clear;
            for (int i = 0; i < chipList.Count; i++)
            {
                bool on = filters[i] == filter;
                TextBlock t = (TextBlock)chipList[i].Child;
                chipList[i].Background = on ? (Brush)Ui.White : Ui.Clear;
                t.Foreground = on ? Ui.Dark : Ui.White;
                t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                t.Text = Lang.Maybe(filters[i]) + (on ? "  " + games.Count : "");
            }
        }

        protected override void Accept()
        {
            if (zone == -1) { sort.Click(); return; }
            if (zone == 0) { Zone(1); return; }
            if (index >= games.Count) return;
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, games[index]));
        }

        protected override void Turn(int d)
        {
            int i = filters.IndexOf(filter) + d;
            if (i < 0 || i >= filters.Count) return;
            Bar.SetActive(false);
            Filter(filters[i]);
        }

        protected override bool Step(Nav n)
        {
            if (zone < 1)
            {
                if (n == Nav.Down) { zone = 1; return true; }
                if (zone == -1) { if (n != Nav.Right) return false; zone = 0; return true; }
                if (n == Nav.Left && filter == filters[0]) { zone = -1; return true; }
                if (n == Nav.Left || n == Nav.Right) Turn(n == Nav.Left ? -1 : 1);
                return false;
            }
            int to = index;
            if (n == Nav.First) to = 0;
            else if (n == Nav.Last) to = games.Count - 1;
            else if (n == Nav.Left && index % Columns > 0) to--;
            else if (n == Nav.Right && index % Columns < Columns - 1) to++;
            else if (n == Nav.Up) { if (index < Columns) { zone = 0; return true; } to -= Columns; }
            else if (n == Nav.Down && index / Columns < (games.Count - 1) / Columns) to = Math.Min(games.Count - 1, index + Columns);
            if (to == index || to < 0 || to >= games.Count) return false;
            index = to;
            Place(true);
            return true;
        }

        public override void OnWheel(int d)
        {
            int to = index - d * Columns;
            if (to < 0 || (to >= games.Count && index / Columns >= (games.Count - 1) / Columns)) return;
            Pick(Math.Min(games.Count - 1, to), true);
        }

        public override void OnNav(Nav n)
        {
            Game g = index < games.Count ? games[index] : null;
            if (n == Nav.Filter) { Bar.SetActive(false); Filter(filters[(filters.IndexOf(filter) + 1) % filters.Count]); }
            else if (n == Nav.Play) { if (g != null) S.Launch(g); }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else base.OnNav(n);
        }

        public override bool OnText(string s)
        {
            if (s == "\b" || s.Trim().Length == 0) return false;
            S.OpenLibrary(true, s);
            return true;
        }

        public override void Shown() { zone = 1; Tell(false); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public Game Chosen { get { return index < games.Count ? games[index] : null; } }
        public int Count { get { return games.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Play, Lang.T("Play")), new Hint(Nav.Accept, Lang.T("Details")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.NextTab, Lang.T("Filter")), new Hint(Nav.Search, Lang.T("Search")) }; } }
    }

    /// <summary>Search: a line to write on, and everything that fits under it as large pictures, three in a row.</summary>
    public class SkySearch : SkyPage
    {
        int Columns = 3, fit = 2; // fit: rows that are whole in sight
        double CardW = 556, CardH = 300, PitchX = 580, PitchY = 376; // by the size chosen in the settings
        const double Lead = 16;
        string cut;
        class Found1 { public Grid All = new Grid { Background = Ui.Clear, Cursor = Cursors.Hand }; public Border Art; public Image Icon; public TextBlock Title, From; public ScaleTransform Size = new ScaleTransform(1, 1); public int At; public string Wanted; }
        readonly Slip box;
        readonly TextBlock typed = Bold("", 38), count = Ui.Text("", 22, Ui.Soft, Ui.Normal), empty = Ui.Text("", 28, Ui.White, Ui.Normal);
        readonly Canvas canvas = new Canvas();
        readonly TranslateTransform offset = new TranslateTransform();
        readonly Dictionary<int, Found1> live = new Dictionary<int, Found1>();
        readonly Stack<Found1> spare = new Stack<Found1>();
        List<Game> found = new List<Game>();
        string text = "";
        int at, first;
        bool write; // the focus is on the line

        public SkySearch(Shell s, string start) : base(s, "Search")
        {
            box = new Slip(1716, 96, 26, () => { write = true; Bar.SetActive(false); Paint(); Keys(); }, null) { On = true };
            box.In.Children.Add(Ui.At(Ui.Icon(Glyph.Search, 32, Ui.White), HorizontalAlignment.Left, VerticalAlignment.Center, 34, 0, 0, 0));
            typed.TextTrimming = TextTrimming.CharacterEllipsis;
            typed.MaxWidth = 1250;
            box.In.Children.Add(Ui.At(typed, HorizontalAlignment.Left, VerticalAlignment.Center, 92, 0, 0, 3));
            box.In.Children.Add(Ui.At(count, HorizontalAlignment.Right, VerticalAlignment.Center, 0, 0, 36, 0));
            canvas.RenderTransform = offset;
            LinearGradientBrush fade = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, 752) };
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.008));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.975));
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
            fade.Freeze();
            Children.Add(new Grid { ClipToBounds = true, OpacityMask = fade, Height = 752, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 232, 0, 0), Children = { canvas } });
            Put(box, 102, 116);
            Children.Add(Ui.At(empty, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 520, 0, 0));
            Children.Add(Bar);
            text = start ?? "";
            Find();
            if (S.UsingPad && text.Length == 0) Ui.After(1, Keys); // letters from a controller
        }

        Game Now { get { return at < found.Count ? found[at] : null; } }

        void Keys() { if (S.IsFront(this) && !(S.Front is TextPrompt)) S.ShowModal(new TextPrompt(S, Lang.T("Search your library"), text, null, t => { if (t == text) return; text = t; Find(); })); }

        void Find()
        {
            string s = text.Trim();
            if (cut != S.Settings.TileSize)
            {
                cut = S.Settings.TileSize;
                Func<double, double, double, double> z = (a, b, c) => HomeScreen.Sized(S.Settings, a, b, c);
                Columns = (int)z(4, 3, 2);
                fit = (int)z(2, 2, 1);
                CardW = z(411, 556, 846);
                CardH = z(222, 300, 456);
                PitchX = z(435, 580, 870);
                PitchY = z(298, 376, 532);
                canvas.Children.Clear();
                live.Clear();
                spare.Clear();
            }
            found = LibraryScreen.Find(S.VisibleGames().Where(g => s.Length > 0 || !g.IsApp), s).OrderByDescending(g => s.Length > 0 && g.Title.StartsWith(s, StringComparison.CurrentCultureIgnoreCase)).ThenByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
            at = first = 0;
            typed.Text = text.Length == 0 ? Lang.T("Type to search") : Lang.Name(text + "|");
            typed.Opacity = text.Length == 0 ? 0.5 : 1;
            count.Text = s.Length == 0 ? Lang.T("Your latest games") : Lang.Games(found.Count);
            empty.Text = found.Count > 0 ? "" : Lang.F("Nothing matches \u201C{0}\u201D.", s);
            foreach (Found1 c in live.Values) Away(c);
            live.Clear();
            Place(false);
            Paint();
            if (S.IsFront(this)) Picture();
        }

        void Away(Found1 c) { c.All.Visibility = Visibility.Collapsed; spare.Push(c); }

        void Place(bool animate)
        {
            int line = at / Columns, last = Math.Max(0, (found.Count - 1) / Columns + 1 - fit);
            first = Math.Max(0, Math.Min(Math.Max(Math.Min(first, line), line + 1 - fit), last));
            double y = -first * PitchY;
            if (fit == 1) y = Math.Max(y, Math.Min(0, 742 - Lead - ((found.Count - 1) / Columns * PitchY + CardH + 42))); // under the last row there is nothing to see
            if (animate) Ui.To(offset, TranslateTransform.YProperty, y, 280);
            else { offset.BeginAnimation(TranslateTransform.YProperty, null); offset.Y = y; }
            int from = Math.Max(0, (first - 1) * Columns), to = Math.Min(found.Count, (first + 3) * Columns);
            foreach (int k in live.Keys.Where(k => k < from || k >= to).ToList()) { Away(live[k]); live.Remove(k); }
            for (int i = from; i < to; i++)
            {
                if (live.ContainsKey(i)) continue;
                Found1 c = spare.Count > 0 ? spare.Pop() : NewCard();
                c.At = i;
                c.All.Visibility = Visibility.Visible;
                Canvas.SetLeft(c.All, 102 + i % Columns * PitchX);
                Canvas.SetTop(c.All, Lead + i / Columns * PitchY);
                Fill(c, found[i]);
                live[i] = c;
            }
        }

        Found1 NewCard()
        {
            Found1 c = new Found1();
            c.All.Width = CardW;
            c.All.Height = CardH + 42;
            c.Icon = new Image { Width = 130, Height = 130, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(c.Icon, BitmapScalingMode.HighQuality);
            c.Art = Ui.Unmirrored(new Border { Height = CardH, CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(6), Child = c.Icon, RenderTransform = c.Size, RenderTransformOrigin = new Point(0.5, 0.5) });
            c.Title = Ui.Text("", 24, Ui.White, Ui.Semi);
            c.Title.TextTrimming = TextTrimming.CharacterEllipsis;
            c.Title.MaxWidth = CardW - 176;
            c.From = Ui.Text("", 19, Ui.Soft, Ui.Normal);
            c.All.Children.Add(Ui.At(c.Art, HorizontalAlignment.Stretch, VerticalAlignment.Top, 0, 0, 0, 0));
            c.All.Children.Add(Ui.At(c.Title, HorizontalAlignment.Left, VerticalAlignment.Bottom, 6, 0, 0, 0));
            c.All.Children.Add(Ui.At(c.From, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 6, 2));
            c.All.MouseEnter += delegate { if (Shell.MouseMoved) Pick(c.At, false); };
            Ui.OnClick(c.All, () => { Pick(c.At, false); Accept(); });
            c.All.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) Pick(c.At, true); };
            canvas.Children.Add(c.All);
            return c;
        }

        void Fill(Found1 c, Game g)
        {
            c.Title.Text = Lang.Name(g.Title);
            c.From.Text = Lang.Maybe(g.Platform == "PC" ? g.Source : g.Platform);
            c.Icon.Source = null;
            c.Art.Background = Card.Plain(g.Title);
            string path = c.Wanted = Shell.PictureOf(g) ?? g.CoverPath;
            if (path == null) return;
            Images.Load(path, (int)(CardW * 1.05 * Math.Max(1, BigPicture.ScreenHeight / 1080.0)), b =>
            {
                if (b == null || c.Wanted != path) return;
                if (path.EndsWith("_icon.png")) { c.Art.Background = Shade.Slip; c.Icon.Source = b; return; }
                ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                k.Freeze();
                c.Art.Background = k;
            });
        }

        void Pick(int n, bool sound)
        {
            Bar.SetActive(false);
            write = false;
            if (n != at) { at = n; if (sound) S.Audio.Play(Sfx.Move); Place(true); Picture(); }
            Paint();
        }

        void Picture()
        {
            Game g = Now;
            S.Focus(g, true);
            S.Painting.Show(g == null ? null : Shell.PictureOf(g) ?? S.Home.Instead, null); // out of focus behind the page
        }

        protected override void Paint()
        {
            box.Edged = write && !Bar.Active;
            box.On = true;
            foreach (KeyValuePair<int, Found1> c in live)
            {
                bool on = c.Key == at && !write && !Bar.Active;
                c.Value.Art.BorderBrush = on ? Ui.Paper : Ui.Clear;
                Ui.To(c.Value.Size, ScaleTransform.ScaleXProperty, on ? 1.03 : 1, 160);
                Ui.To(c.Value.Size, ScaleTransform.ScaleYProperty, on ? 1.03 : 1, 160);
            }
        }

        protected override void Accept()
        {
            if (write) { Keys(); return; }
            if (Now == null) return;
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, Now));
        }

        protected override bool Step(Nav n)
        {
            if (write) { if (n != Nav.Down || found.Count == 0) return false; write = false; return true; }
            int to = at;
            if (n == Nav.Up) { if (at < Columns) { write = true; return true; } to -= Columns; }
            else if (n == Nav.Down && at / Columns < (found.Count - 1) / Columns) to = Math.Min(found.Count - 1, at + Columns);
            else if (n == Nav.Left && at % Columns > 0) to--;
            else if (n == Nav.Right && at % Columns < Columns - 1) to++;
            else if (n == Nav.First) to = 0;
            else if (n == Nav.Last) to = found.Count - 1;
            if (to == at || to < 0 || to >= found.Count) return false;
            at = to;
            Place(true);
            Picture();
            return true;
        }

        public override void OnWheel(int d)
        {
            int to = at - d * Columns;
            if (to < 0 || (to >= found.Count && at / Columns >= (found.Count - 1) / Columns)) return;
            Pick(Math.Min(found.Count - 1, to), true);
        }

        protected override void Leave()
        {
            if (text.Length == 0) { S.GoBack(); return; }
            text = "";
            S.Audio.Play(Sfx.Back);
            Find();
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Search) Keys();
            else if (n == Nav.Play) { if (Now != null) S.Launch(Now); }
            else if (n == Nav.Options) { if (Now != null) S.GameMenu(Now); }
            else base.OnNav(n);
        }

        public override bool TextMode { get { return true; } }
        public override bool OnText(string s)
        {
            string was = text;
            if (s == "\0") text = "";
            else if (s == "\b") { if (text.Length > 0) text = text.Substring(0, text.Length - 1); }
            else if (text.Length < 60) text = (text + s).TrimStart();
            if (text == was) return true;
            write = false;
            Bar.SetActive(false);
            S.Audio.Play(Sfx.Move);
            Find();
            return true;
        }

        public override void Shown() { Picture(); base.Shown(); }
        public override void Refresh() { base.Refresh(); Game keep = Now; Find(); int i = found.IndexOf(keep); if (i > 0) { at = i; Place(false); Paint(); } }

        /// <summary>For the self-test.</summary>
        public List<Game> Found { get { return found; } }
        public Game Chosen { get { return Now; } }

        public override Hint[] Hints
        {
            get
            {
                List<Hint> l = new List<Hint> { new Hint(Nav.Accept, write ? Lang.T("Type") : Lang.T("Details")) };
                if (S.UsingPad) l.Insert(0, new Hint(Nav.Play, Lang.T("Play")));
                l.Add(new Hint(Nav.Options, Lang.T("Options")));
                l.Add(new Hint(Nav.Back, Lang.T("Back")));
                return l.ToArray();
            }
        }
    }
    /// <summary>The apps: white discs in a ring, the chosen one large in the middle, with the games it plays under it.</summary>
    public class SkyApps : SkyPage
    {
        class Disc
        {
            public Game App;
            public Grid All = new Grid { Width = 310, Height = 310, RenderTransformOrigin = new Point(0.5, 0.5), Background = null, Cursor = Cursors.Hand, Opacity = 0 };
            public ScaleTransform Size = new ScaleTransform(0.61, 0.61);
            public TranslateTransform Place = new TranslateTransform();
            public int At = int.MinValue;
        }
        const double Small = 190 / 310.0;
        static readonly Brush Shadow = MakeShadow();
        static Brush MakeShadow()
        {
            RadialGradientBrush b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(Color.FromArgb(105, 24, 70, 92), 0.6));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(46, 24, 70, 92), 0.82));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 24, 70, 92), 1));
            b.Freeze();
            return b;
        }

        readonly Grid ring = new Grid { Height = 420, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 160, 0, 0) };
        readonly List<Disc> discs = new List<Disc>();
        readonly TextBlock title = Bold("", 74), facts = Ui.Text("", 23, Ui.White, Ui.Normal);
        readonly Pill open, options;
        readonly StackPanel buttons, games = Ui.Row(), middle = new StackPanel();
        readonly List<Card> covers = new List<Card>();
        int index, zone = 1, button, cover; // zones: 1 discs, 2 buttons, 3 games

        public SkyApps(Shell s) : base(s, "Apps")
        {
            Children.Add(ring);
            title.HorizontalAlignment = facts.HorizontalAlignment = HorizontalAlignment.Center;
            open = new Pill(Glyph.Play, Lang.T("Open"), () => S.Launch(Now)) { Height = 62, MinWidth = 180, Strong = true, First = true };
            options = new Pill(null, Lang.T("Options"), () => S.GameMenu(Now)) { Height = 62, MinWidth = 170, Strong = true, Margin = new Thickness(20, 0, 0, 0) };
            open.Hover = () => { Bar.SetActive(false); zone = 2; button = 0; Paint(); };
            options.Hover = () => { Bar.SetActive(false); zone = 2; button = 1; Paint(); };
            buttons = Ui.Row(open, options);
            buttons.HorizontalAlignment = games.HorizontalAlignment = HorizontalAlignment.Center;
            buttons.Margin = new Thickness(0, 18, 0, 0);
            games.Margin = new Thickness(0, 26, 0, 0);
            facts.Margin = new Thickness(0, 2, 0, 0);
            foreach (UIElement e in new UIElement[] { title, facts, buttons, games }) middle.Children.Add(e);
            Children.Add(Ui.At(middle, HorizontalAlignment.Center, VerticalAlignment.Top, 0, 552, 0, 0));
            Children.Add(Bar);
            Refresh();
        }

        Game Now { get { return index < discs.Count ? discs[index].App : null; } }

        public override void Refresh()
        {
            base.Refresh();
            Game keep = Now;
            double z = HomeScreen.Sized(S.Settings, 0.82, 1, 1.12);
            ring.RenderTransformOrigin = new Point(0.5, 0.5);
            ring.RenderTransform = new ScaleTransform(z, z);
            ring.Children.Clear();
            discs.Clear();
            foreach (Game g in S.VisibleGames().Where(g => g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title)) Add(g);
            Add(null);
            int at = keep == null ? -1 : discs.FindIndex(d => d.App == keep);
            index = at >= 0 ? at : Math.Max(0, Math.Min(index, discs.Count - 1));
            Place(0, false);
        }

        void Add(Game g)
        {
            Disc d = new Disc { App = g };
            int n = discs.Count;
            if (g == null)
            {
                Ellipse e = new Ellipse { StrokeThickness = 4.5, StrokeDashArray = new DoubleCollection { 2.4, 2 }, Stroke = Ui.Dim, Fill = Ui.Panel };
                d.All.Children.Add(e);
                d.All.Children.Add(Ui.Icon(Glyph.Add, 76, Ui.White));
            }
            else
            {
                d.All.Children.Add(new Ellipse { Margin = new Thickness(-30, -10, -30, -50), Fill = Shadow, IsHitTestVisible = false });
                Ellipse face = new Ellipse { Fill = Ui.Paper };
                Image icon = Ui.Unmirrored(new Image { Stretch = Stretch.Uniform, Width = 164, Height = 164 });
                RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
                d.All.Children.Add(face);
                d.All.Children.Add(icon);
                TextBlock letter = Bold(g.Title.Length > 0 ? g.Title.Substring(0, 1).ToUpperInvariant() : "", 120);
                letter.HorizontalAlignment = HorizontalAlignment.Center;
                d.All.Children.Add(letter);
                string path = g.CoverPath;
                Images.Load(path, 340, b =>
                {
                    if (b == null) return;
                    letter.Visibility = Visibility.Collapsed;
                    if (path.EndsWith("_icon.png")) { icon.Source = b; return; }
                    ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
                    k.Freeze();
                    face.Fill = k; // a real cover fills the disc
                    face.Stroke = Ui.Paper;
                    face.StrokeThickness = 9;
                    Ui.Unmirrored(face);
                });
            }
            d.All.RenderTransform = new TransformGroup { Children = { d.Size, d.Place } };
            // The pointer only marks one: if it chose it, it would run away from under it.
            d.All.MouseEnter += delegate { if (Shell.MouseMoved && n != index) Grow(d, Small * 1.08, 160); };
            d.All.MouseLeave += delegate { if (n != index) Grow(d, Small, 160); };
            Ui.OnClick(d.All, () => { Bar.SetActive(false); zone = 1; if (n == index) Accept(); else { S.Audio.Play(Sfx.Move); Go(n); } });
            d.All.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) { zone = 1; Bar.SetActive(false); Go(n); } };
            discs.Add(d);
            ring.Children.Add(d.All);
        }

        static void Grow(Disc d, double to, int ms) { Ui.To(d.Size, ScaleTransform.ScaleXProperty, to, ms); Ui.To(d.Size, ScaleTransform.ScaleYProperty, to, ms); }

        /// <summary>How far from the middle, with the ring closed.</summary>
        int Off(int i) { int n = discs.Count, k = ((i - index) % n + n) % n; return k > n / 2 ? k - n : k; }

        void Go(int to)
        {
            if (to == index) { Paint(); return; }
            int step = Off(to);
            index = to;
            Place(step, true);
            Paint();
        }

        void Place(int step, bool animate)
        {
            for (int i = 0; i < discs.Count; i++)
            {
                Disc d = discs[i];
                int k = Off(i), was = d.At;
                double x = k * 330 + Math.Sign(k) * 24, size = k == 0 ? 1 : Small, seen = Math.Abs(k) <= 2 ? 1 : 0;
                d.At = k;
                Panel.SetZIndex(d.All, k == 0 ? 5 : 0);
                d.All.IsHitTestVisible = seen > 0;
                if (!animate)
                {
                    d.Place.BeginAnimation(TranslateTransform.XProperty, null);
                    d.Place.X = x;
                    Grow(d, size, 1);
                    d.All.BeginAnimation(OpacityProperty, null);
                    d.All.Opacity = seen;
                }
                else if (k != was - step) // round the back of the ring
                {
                    d.All.BeginAnimation(OpacityProperty, null);
                    d.All.Opacity = 0;
                    d.Place.BeginAnimation(TranslateTransform.XProperty, null);
                    d.Place.X = x + Math.Sign(step) * 90;
                    Ui.To(d.Place, TranslateTransform.XProperty, x, 380);
                    Grow(d, size, 1);
                    Ui.To(d.All, OpacityProperty, seen, 380);
                }
                else
                {
                    Ui.To(d.Place, TranslateTransform.XProperty, x, 380);
                    Grow(d, size, 380);
                    Ui.To(d.All, OpacityProperty, seen, 260);
                }
            }
            Tell(animate);
        }

        /// <summary>The games on this PC that an emulator plays.</summary>
        List<Game> Of(Game app)
        {
            if (app == null || app.Platform != "Emulator") return new List<Game>();
            EmulatorDef def = Emulators.Of(app);
            if (def == null) return new List<Game>();
            return S.VisibleGames().Where(g => !g.IsApp && def.Platforms.Contains(g.Platform)).Where(g => { Emulator e = Emulators.Choose(g); return e == null || e.Def.Id == def.Id; }).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
        }

        void Tell(bool animate)
        {
            Game g = Now;
            List<Game> l = Of(g);
            string name = g == null ? Lang.T("Add an app") : g.Title;
            Titled(title, name, new[] { 74.0, 54, 40 }, new[] { 26, 40 }, 1300);
            EmulatorDef def = Emulators.Of(g);
            facts.Text = g == null ? Lang.T("Pick any program or shortcut, or drop files onto this window.") : def != null ? Lang.Name(string.Join(", ", def.Platforms.Take(3))) + (l.Count > 0 ? "  \u00B7  " + Lang.Games(l.Count) : "") : Lang.T("Last opened") + "  \u00B7  " + g.LastPlayedText;
            open.Caption = g != null && S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Open");
            buttons.Visibility = g == null ? Visibility.Hidden : Visibility.Visible;
            games.Children.Clear();
            covers.Clear();
            cover = 0;
            foreach (Game x in l.Take(7))
            {
                int n = covers.Count;
                Card c = new Card(12) { Width = HomeScreen.Sized(S.Settings, 108, 134, 146), Height = HomeScreen.Sized(S.Settings, 153, 190, 207), KeepTop = true, Margin = new Thickness(7, 0, 7, 0) };
                c.ShowGame(x, 300, null);
                Ui.OnClick(c, () => { zone = 3; cover = n; Accept(); });
                c.MouseEnter += delegate { if (!Shell.MouseMoved) return; Bar.SetActive(false); zone = 3; cover = n; Paint(); };
                covers.Add(c);
                games.Children.Add(c);
            }
            if (animate) Fade(middle);
            if (!S.IsFront(this)) return;
            S.Focus(g);
            Game with = l.FirstOrDefault(x => x.HeroPath != null);
            S.Painting.Show(with != null ? with.HeroPath : g != null && g.HeroPath != null ? g.HeroPath : S.Home.Instead, null); // out of focus behind the page; nothing is painted here
        }

        protected override void Paint()
        {
            if (zone == 3 && covers.Count == 0) zone = 2;
            if (zone == 2 && Now == null) zone = 1;
            open.HasFocus = zone == 2 && button == 0 && !Bar.Active;
            options.HasFocus = zone == 2 && button == 1 && !Bar.Active;
            for (int i = 0; i < covers.Count; i++) covers[i].Focused(zone == 3 && i == cover && !Bar.Active, 1.07);
        }

        protected override void Accept()
        {
            if (zone == 2) { (button == 0 ? open : options).Click(); return; }
            S.Audio.Play(Sfx.Open);
            if (zone == 3) S.Push(new GameScreen(S, covers[cover].Game));
            else if (Now == null) S.AddProgram(true);
            else S.Launch(Now);
        }

        protected override void Turn(int d) { if (d < 0) { S.Audio.Play(Sfx.Tab); S.Go("Games"); } }

        protected override void Leave()
        {
            if (zone == 1 || S.LastInput == PadKind.Mouse) { S.GoBack(); return; }
            zone = 1;
            S.Audio.Play(Sfx.Back);
            Paint();
        }

        protected override bool Step(Nav n)
        {
            int d = n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0;
            if (n == Nav.Up && zone > 1) { zone--; return true; }
            if (n == Nav.Down)
            {
                if (zone == 1 && Now != null) { zone = 2; button = 0; return true; }
                if (zone == 2 && covers.Count > 0) { zone = 3; cover = 0; return true; }
                return false;
            }
            if (d == 0) return false;
            if (zone == 2) { if (button + d < 0 || button + d > 1) return false; button += d; return true; }
            if (zone == 3) { if (cover + d < 0 || cover + d >= covers.Count) return false; cover += d; return true; }
            if (discs.Count < 2) return false;
            Go((index + d + discs.Count) % discs.Count);
            return true;
        }

        public override void OnWheel(int d) { if (discs.Count < 2) return; Bar.SetActive(false); zone = 1; S.Audio.Play(Sfx.Move); Go((index - d + discs.Count) % discs.Count); }

        public override void OnNav(Nav n)
        {
            Game g = zone == 3 && cover < covers.Count ? covers[cover].Game : Now;
            if (n == Nav.Play) { if (g != null) S.Launch(g); }
            else if (n == Nav.Options) { if (g != null) S.GameMenu(g); }
            else base.OnNav(n);
        }

        public override bool OnText(string s)
        {
            if (s == "\b" || s.Trim().Length == 0) return false;
            S.OpenLibrary(true, s);
            return true;
        }

        public override void Shown() { zone = 1; Tell(false); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return discs.Count; } }
        public Game Chosen { get { return Now; } }
        public int Shelf { get { return covers.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, zone == 3 ? Lang.T("Details") : Lang.T("Open")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    /// <summary>One game's page: its picture over the whole width, running out into the sky, and everything about it at the foot.</summary>
    public class SkyGame : Grid
    {
        readonly Shell S;
        public Game Game { get; private set; }
        readonly TextBlock title, about;
        readonly Pill back, play, close, heart, trophy, more;
        readonly List<Pill> buttons;
        readonly StatsRow stats;
        readonly Slip won;
        readonly TextBlock wonWord, wonCount;
        readonly Grid wonLine = new Grid();
        int index, ticket;

        public SkyGame(Shell s, Game g)
        {
            S = s;
            Game = g;
            back = new Pill(Glyph.Back, Lang.T("Back"), () => S.GoBack()) { Height = 60, Strong = true, Padding = new Thickness(24, 0, 28, 0) };
            Children.Add(Ui.At(back, HorizontalAlignment.Left, VerticalAlignment.Top, 40, 34, 0, 0));
            title = Ui.Text("", 104, Ui.White, Ui.Semi);
            title.FontWeight = FontWeights.Bold;
            Children.Add(Ui.At(title, HorizontalAlignment.Left, VerticalAlignment.Bottom, 102, 0, 0, 210));

            play = new Pill(Glyph.Play, Lang.T("Play"), () => S.Launch(Game)) { Strong = true, First = true, MinWidth = 244 };
            close = new Pill(Glyph.Close, null, () => S.AskCloseGame()) { Strong = true };
            heart = new Pill(Glyph.Heart, null, () => S.ToggleFavorite(Game)) { Strong = true };
            trophy = new Pill(null, null, () => S.OpenAchievements(Game)) { Strong = true, Art = Cup.Draw(29, Ui.White), Visibility = Visibility.Collapsed };
            more = new Pill(Glyph.More, null, () => S.GameMenu(Game)) { Strong = true };
            buttons = new List<Pill> { play, close, heart, trophy, more };
            foreach (Pill p in buttons)
            {
                Pill me = p;
                p.Height = 76;
                p.MinWidth = p == play ? 244 : 76;
                p.CornerRadius = new CornerRadius(38);
                p.Margin = new Thickness(0, 0, 18, 0);
                p.Hover = () => Focus(Visible().IndexOf(me));
            }
            Children.Add(Ui.At(Ui.Row(buttons.ToArray()), HorizontalAlignment.Left, VerticalAlignment.Bottom, 102, 0, 0, 118));

            about = Ui.Text("", 22, Ui.White, Ui.Normal);
            about.TextWrapping = TextWrapping.Wrap;
            about.LineHeight = 31;
            about.MaxHeight = 94;
            about.Width = 540;
            about.HorizontalAlignment = HorizontalAlignment.Left;
            stats = new StatsRow(s) { NoCount = true, Found = yes => { trophy.Visibility = yes ? Visibility.Visible : Visibility.Collapsed; Focus(index); } };
            Viewbox fit = new Viewbox { Child = stats, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 26, 0, 0) };
            StackPanel middle = new StackPanel();
            middle.Children.Add(about);
            middle.Children.Add(fit);
            Children.Add(Ui.At(middle, HorizontalAlignment.Left, VerticalAlignment.Bottom, 850, 0, 0, 118));

            won = new Slip(400, 176, 28, () => S.OpenAchievements(Game), null) { On = true, Visibility = Visibility.Collapsed };
            wonWord = Ui.Text("", 19, Ui.Soft, Ui.Normal);
            wonCount = Ui.Text("", 42, Ui.White, Ui.Semi);
            wonCount.FontWeight = FontWeights.Bold;
            Ui.Unmirrored(wonCount);
            won.In.Children.Add(Ui.At(wonWord, HorizontalAlignment.Left, VerticalAlignment.Top, 28, 22, 0, 0));
            won.In.Children.Add(Ui.At(wonCount, HorizontalAlignment.Left, VerticalAlignment.Top, 28, 48, 0, 0));
            won.In.Children.Add(Ui.At(Cup.Draw(46, Ui.White), HorizontalAlignment.Right, VerticalAlignment.Top, 0, 34, 28, 0));
            won.In.Children.Add(Ui.At(wonLine, HorizontalAlignment.Left, VerticalAlignment.Bottom, 28, 0, 0, 28));
            Children.Add(Ui.At(won, HorizontalAlignment.Left, VerticalAlignment.Bottom, 1444, 0, 0, 118));
            Show();
            Focus(0);
        }

        List<Pill> Visible() { return buttons.Where(b => b.Visibility == Visibility.Visible).ToList(); }

        public void Show()
        {
            Game g = Game;
            int mine = ++ticket, n = g.Title.Length;
            bool running = S.IsRunning(g), two = n > 24;
            title.Text = Lang.Name(g.Title);
            title.FontSize = n <= 11 ? 104 : n <= 15 ? 82 : n <= 19 ? 66 : n <= 24 ? 54 : 48;
            title.MaxWidth = 725;
            title.TextWrapping = two ? TextWrapping.Wrap : TextWrapping.NoWrap;
            title.LineHeight = Math.Round(title.FontSize * 1.16);
            title.MaxHeight = two ? 3 * title.LineHeight + 2 : double.PositiveInfinity;
            about.Text = Lang.Name(g.Description ?? "");
            Ui.Quote(about);
            about.Visibility = string.IsNullOrEmpty(g.Description) ? Visibility.Collapsed : Visibility.Visible;
            play.Caption = running ? Lang.T("Resume") : g.IsApp ? Lang.T("Open") : Lang.T("Play");
            close.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart;
            stats.Show(g);
            Won(Achievements.Known(g));
            Achievements.Get(g, a => { if (mine == ticket) Won(a); });
        }

        void Won(AchievementSet a)
        {
            won.Visibility = a == null || a.All.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (a == null || a.All.Count == 0) return;
            wonWord.Text = Game.Platform == "PlayStation 3" ? Lang.T("Trophies") : Lang.T("Achievements");
            wonCount.Text = a.Done + " / " + a.All.Count;
            wonLine.Children.Clear();
            wonLine.Children.Add(new Meter(338, 10, (double)a.Done / a.All.Count));
        }

        void Focus(int i)
        {
            List<Pill> v = Visible();
            index = Math.Max(0, Math.Min(i, v.Count - 1));
            foreach (Pill p in buttons) p.HasFocus = v[index] == p;
        }

        public void OnNav(Nav n)
        {
            List<Pill> v = Visible();
            if (n == Nav.Accept) { v[index].Click(); return; }
            int to = index + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (to < 0 || to >= v.Count || to == index) return;
            S.Audio.Play(Sfx.Move);
            Focus(to);
        }
    }

    /// <summary>
    /// The settings in the Sky theme: the parts are slips across the top, and what one holds stands in two columns under them.
    /// Left and right go from one column to the other, so a level is first taken with Accept and then moved.
    /// </summary>
    public partial class SettingsScreen
    {
        bool airy, held; // held: left and right move the level
        readonly List<Action> fresh = new List<Action>();
        readonly List<Slip> cards = new List<Slip>(), parts = new List<Slip>();
        readonly List<Action> partDress = new List<Action>();
        Canvas sheet;
        TranslateTransform sheetSlide;
        DayClock skyClock;
        PlayerTag skyTag; // in Tiles and Still water
        int firstLine;
        static readonly string[] Signs = { "Profile", "\uE77B", "Look", "\uE790", "Background", "\uE91B", "Sound", "\uE767", "Controls", "\uE7FC", "Library", "\uE8F1", "Emulators", "\uE950", "System", "\uE770", "Credits", "\uE946" };

        void LaySky()
        {
            Background = Ui.Clear;
            TextBlock head = Ui.Text(Lang.T("Settings"), 62, Ui.White, Ui.Semi);
            head.FontWeight = FontWeights.Bold;
            Children.Add(Ui.At(head, HorizontalAlignment.Left, VerticalAlignment.Top, 102, 44, 0, 0));
            skyClock = new DayClock(S, 23, Ui.Semi, 15);
            Children.Add(Ui.At(new Border { Child = skyClock, Background = Ui.PanelStrong, CornerRadius = new CornerRadius(22), Padding = new Thickness(20, 6, 20, 9) }, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 22, 26, 0));
            parts.Clear();
            partDress.Clear();
            double wide = Math.Floor((1716 - 14.0 * (pages.Count - 1)) / pages.Count);
            for (int i = 0; i < pages.Count; i++)
            {
                int n = i;
                Slip p = new Slip(wide, 150, 24, () => { row = -1; held = false; S.Audio.Play(Sfx.Tab); Open(n); S.UpdateHints(); }, null) { Ink = true };
                TextBlock sign = Ui.Icon(Signs[Array.IndexOf(Signs, pages[i].Key) + 1], 32, Ui.White), name = Ui.Text(Lang.T(pages[i].Key), 20, Ui.White, Ui.Semi);
                p.In.Children.Add(Ui.At(sign, HorizontalAlignment.Left, VerticalAlignment.Top, 20, 26, 0, 0));
                p.In.Children.Add(Ui.At(name, HorizontalAlignment.Left, VerticalAlignment.Bottom, 20, 0, 6, 24));
                partDress.Add(() =>
                {
                    bool on = n == page;
                    sign.Foreground = name.Foreground = on ? Ui.Dark : Ui.White;
                    p.On = on;
                    p.Height = on && row < 0 ? 166 : 150;
                    p.Margin = new Thickness(102 + n * (wide + 14), on && row < 0 ? 152 : 160, 0, 0);
                });
                p.HorizontalAlignment = HorizontalAlignment.Left;
                p.VerticalAlignment = VerticalAlignment.Top;
                parts.Add(p);
                Children.Add(p);
            }
            sheetSlide = new TranslateTransform();
            sheet = new Canvas { RenderTransform = sheetSlide };
            Children.Add(new Grid { ClipToBounds = true, Height = 640, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 346, 0, 0), Children = { sheet } });
        }

        void OpenSky()
        {
            sheet.Children.Clear();
            cards.Clear();
            fresh.Clear();
            firstLine = 0;
            sheetSlide.BeginAnimation(TranslateTransform.YProperty, null);
            sheetSlide.Y = 0;
            bool table = pages[page].Key == "Controls";
            if (table)
            {
                Slip t = new Slip(1080, 620, 24, null, null);
                t.In.Children.Add(Ui.At(new ControlsTable(S.LastInput) { LayoutTransform = new ScaleTransform(0.84, 0.84) }, HorizontalAlignment.Center, VerticalAlignment.Center, 0, 0, 0, 0));
                Canvas.SetLeft(t, 102);
                Canvas.SetTop(t, 12);
                sheet.Children.Add(t);
            }
            for (int i = 0; i < pages[page].Value.Count; i++)
            {
                int k = i;
                Setting s = pages[page].Value[i];
                double wide = table ? 616 : 848;
                Slip c = new Slip(wide, 130, 24, () => { Take(k); held = false; Change(0); }, () => { Take(k); }) { Edged = true };
                FrameworkElement value = Holder(s, k);
                value.HorizontalAlignment = HorizontalAlignment.Right;
                value.VerticalAlignment = VerticalAlignment.Center;
                value.Margin = new Thickness(0, 0, 34, 0);
                c.In.Children.Add(value);
                value.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(34, 0, 0, 2), Width = Math.Max(220, wide - 34 - Math.Max(s.Turns && s.Dots == null ? 250 : 0, value.DesiredSize.Width) - 26) };
                text.Children.Add(Ui.Text(s.Name, 26, Ui.White, Ui.Semi));
                if (s.About != null)
                {
                    TextBlock a = Ui.Text(s.About, 18, Ui.Soft, Ui.Normal);
                    a.TextWrapping = TextWrapping.Wrap;
                    a.LineHeight = 22;
                    a.MaxHeight = 67;
                    a.Margin = new Thickness(0, 5, 0, 0);
                    text.Children.Add(a);
                }
                c.In.Children.Add(text);
                Canvas.SetLeft(c, table ? 1202 : 102 + i % 2 * 868);
                Canvas.SetTop(c, 12 + (table ? i : i / 2) * 150);
                cards.Add(c);
                sheet.Children.Add(c);
            }
            row = Math.Min(row, cards.Count - 1);
            Refresh();
            Paint();
        }

        void Take(int k) { if (row == k) return; row = k; held = false; Paint(); S.UpdateHints(); }

        /// <summary>What stands on the right of a setting: a switch, a level, dots of colour, or words.</summary>
        FrameworkElement Holder(Setting s, int k)
        {
            if (s.Is != null)
            {
                Border knob = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Ui.Paper, Margin = new Thickness(5, 0, 5, 0) };
                Border b = new Border { Width = 78, Height = 44, CornerRadius = new CornerRadius(22), Child = knob };
                fresh.Add(() => { bool on = s.Is(); b.Background = on ? (Brush)Ui.White : Ui.Line; knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; });
                return b;
            }
            if (s.Dots != null)
            {
                StackPanel p = Ui.Row();
                List<Ellipse> rims = new List<Ellipse>();
                int lit = -1; // under the pointer
                Action paint = () => { for (int i = 0; i < rims.Count; i++) rims[i].Stroke = i == s.Dot() ? Ui.White : i == lit ? (Brush)Ui.Soft : Ui.Clear; };
                for (int i = 0; i < s.Dots.Length; i++)
                {
                    int n = i;
                    Color c = s.Dots[i];
                    Ellipse rim = new Ellipse { Width = 40, Height = 40, StrokeThickness = 3, Fill = Ui.Clear };
                    Grid dot = new Grid { Margin = new Thickness(1, 0, 1, 0), Cursor = Cursors.Hand, Children = { rim, new Ellipse { Width = 28, Height = 28, Fill = Ui.Solid(255, c.R, c.G, c.B) } } };
                    dot.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Take(k); s.ToDot(n); Changed(Sfx.Select); };
                    Ui.OnHover(dot, on => { lit = on ? n : lit == n ? -1 : lit; paint(); });
                    rims.Add(rim);
                    p.Children.Add(dot);
                }
                fresh.Add(paint);
                return p;
            }
            if (s.Set != null)
            {
                TextBlock number = Ui.Text("", 23, Ui.White, Ui.Semi);
                number.Width = 54;
                number.TextAlignment = TextAlignment.Right;
                LevelBar line = Pull(s, k, 250);
                fresh.Add(() => { line.Dress(Ui.Line, Ui.White, dusk ? Ui.Dark : (Brush)Ui.Paper); line.Show(s.Now()); number.Text = Lang.Number(s.Now().ToString()); });
                return Ui.Row(line, number);
            }
            TextBlock t = Ui.Text(s.Value(), 24, Ui.White, Ui.Semi);
            t.MaxWidth = 300;
            fresh.Add(() => t.Text = Lang.Name(s.Value()));
            return t;
        }

        void PaintSky()
        {
            foreach (Action a in partDress) a();
            for (int i = 0; i < cards.Count; i++) cards[i].On = i == row;
            foreach (Action a in fresh) a();
        }

        void ScrollSky(int line)
        {
            int lines = (cards.Count + 1) / 2, to = pages[page].Key == "Controls" ? 0 : Math.Max(0, Math.Min(line, lines - 4));
            if (to == firstLine) return;
            firstLine = to;
            Ui.To(sheetSlide, TranslateTransform.YProperty, -to * 150, 240);
        }

        void WheelSky(int d)
        {
            if (row >= 0 && pages[page].Value[row].Set != null) { Change(d); return; }
            ScrollSky(firstLine - d);
        }

        void NavSky(Nav n)
        {
            if (n == Nav.PrevTab || n == Nav.NextTab)
            {
                int to = page + (n == Nav.PrevTab ? -1 : 1);
                if (to < 0 || to >= pages.Count) return;
                held = false;
                S.Audio.Play(Sfx.Tab);
                row = Math.Min(row, 0);
                Open(to);
                S.UpdateHints();
                return;
            }
            if (row < 0)
            {
                int to = page + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
                if (n == Nav.Back) S.GoBack();
                else if (n == Nav.Down || n == Nav.Accept) { row = 0; S.Audio.Play(Sfx.Move); Paint(); S.UpdateHints(); }
                else if (to != page && to >= 0 && to < pages.Count) { S.Audio.Play(Sfx.Move); Open(to); }
                return;
            }
            Setting s = pages[page].Value[row];
            if (held)
            {
                if (n == Nav.Left) Change(-1);
                else if (n == Nav.Right) Change(1);
                else if (n != Nav.None) { held = false; S.Audio.Play(n == Nav.Back ? Sfx.Back : Sfx.Select); Paint(); S.UpdateHints(); }
                return;
            }
            bool table = pages[page].Key == "Controls";
            if (n == Nav.Back && S.LastInput == PadKind.Mouse) S.GoBack();
            else if (n == Nav.Back) { row = -1; S.Audio.Play(Sfx.Back); Paint(); S.UpdateHints(); }
            else if (n == Nav.Accept)
            {
                if (s.Set != null) { held = true; S.Audio.Play(Sfx.Select); Paint(); S.UpdateHints(); }
                else Change(0);
            }
            else
            {
                int across = table ? 1 : 2, to = row;
                if (n == Nav.Up) to = row - across;
                else if (n == Nav.Down) to = row / across < (cards.Count - 1) / across ? Math.Min(cards.Count - 1, row + across) : row;
                else if (n == Nav.Left && row % across > 0) to = row - 1;
                else if (n == Nav.Right && row % across < across - 1 && row + 1 < cards.Count) to = row + 1;
                if (to == row) return;
                row = Math.Max(-1, to);
                S.Audio.Play(Sfx.Move);
                if (row >= 0) ScrollSky(Math.Max(row / 2 - 3, Math.Min(firstLine, row / 2)));
                Paint();
                S.UpdateHints();
            }
        }

        public override bool Paints { get { return airy || dusk || tiled || calm; } }
        public override void Tick() { if ((airy || dusk || tiled || calm) && skyClock != null) { skyClock.Tick(); if ((tiled || calm) && skyTag != null) skyTag.Tick(null, null); } }

        /// <summary>For the self-test: the part that is open, by its number.</summary>
        public int Part { get { return page; } }
        public int Parts { get { return pages.Count; } }

        Hint[] HintsSky()
        {
            if (held) return new[] { new Hint(Nav.Right, Lang.T("Change")), new Hint(Nav.Accept, Lang.T("Done")) };
            return new[] { new Hint(Nav.Accept, row < 0 ? Lang.T("Select") : Lang.T("Change")), new Hint(Nav.NextTab, Lang.T("Next part")), new Hint(Nav.Back, Lang.T("Back")) };
        }
    }
}