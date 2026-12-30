using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

// The pages of the Horizon theme. Each has a layout of its own; the evening light and the arc behind them (Evening) are what they share.
namespace GVault
{
    /// <summary>Colours and small parts of the evening.</summary>
    static class Eve
    {
        public static readonly Brush Words = Ui.Solid(255, 224, 226, 231), Bright = Ui.Solid(255, 236, 238, 242), Quiet = Ui.Solid(255, 203, 206, 213), Thin = Ui.Solid(31, 255, 255, 255);
        /// <summary>Words under the pointer: in the chosen colour. The light of the white one is a little darker than white, so there it is white itself.</summary>
        public static SolidColorBrush Hot { get { Color c = Ui.Edge.Color; return Math.Min(c.R, Math.Min(c.G, c.B)) > 200 ? Ui.White : Ui.Edge; } }

        /// <summary>1920 x 1080 in the middle of the window. In Arabic it is mirrored as a whole.</summary>
        public static Canvas Stage() { return new Canvas { Width = 1920, Height = 1080, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }

        public static T Set<T>(Canvas c, T e, double x, double y) where T : FrameworkElement
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            c.Children.Add(e);
            return e;
        }

        /// <summary>From the right edge of the stage.</summary>
        public static T Right<T>(Canvas c, T e, double r, double y) where T : FrameworkElement
        {
            Canvas.SetRight(e, r);
            Canvas.SetTop(e, y);
            c.Children.Add(e);
            return e;
        }

        public static TextBlock Bold(string s, double size)
        {
            TextBlock t = Ui.Text(s, size, Ui.White, Ui.Semi);
            t.FontWeight = FontWeights.Bold;
            return t;
        }

        /// <summary>Longer text: so wide, and so many lines.</summary>
        public static TextBlock Para(double size, double line, double wide, int lines)
        {
            TextBlock t = Ui.Text("", size, Words, Ui.Normal);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            t.LineHeight = line;
            t.Width = wide;
            t.MaxHeight = line * lines + 3;
            return t;
        }

        /// <summary>A name in large letters: the size that fits, on one line or two.</summary>
        public static void Titled(TextBlock t, string s, double wide, params double[] sizes)
        {
            s = s ?? "";
            t.Text = Lang.Name(s);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            t.MaxWidth = wide;
            foreach (double z in sizes)
            {
                t.FontSize = z;
                t.LineHeight = Math.Round(z * 1.13);
                t.MaxHeight = double.PositiveInfinity;
                t.Measure(new Size(wide, double.PositiveInfinity));
                if (t.DesiredSize.Height <= 2 * t.LineHeight + 4) break;
            }
            t.MaxHeight = 2 * t.LineHeight + 4;
        }

        static ImageBrush under;
        /// <summary>The shadow of a cover. Drawn once: a real one under every cover would cost too much.</summary>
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
                        a[(y * W + x) * 4 + 3] = (byte)(135 * v * v * (3 - 2 * v));
                    }
                BitmapSource b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, a, W * 4);
                b.Freeze();
                under = new ImageBrush(b) { Stretch = Stretch.Fill };
                under.Freeze();
            }
            return new Border { Background = under, Margin = new Thickness(-16, -6, -16, -26), IsHitTestVisible = false };
        }

        public static Card Cover(double wide, double high, double radius)
        {
            Card c = new Card(radius) { Width = wide, Height = high, KeepTop = true };
            c.Children.Insert(0, Under());
            return c;
        }

        /// <summary>Comes softly, after another choice.</summary>
        public static void Fade(UIElement e) { e.BeginAnimation(UIElement.OpacityProperty, null); e.Opacity = 0; Ui.To(e, UIElement.OpacityProperty, 1, 340, 60, null); }

        /// <summary>A picture of a game or an offer that fills a box with round corners.</summary>
        public static void Fill(Border box, string path, int wide, string plain, Func<bool> wanted)
        {
            box.Background = Card.Plain(plain);
            box.Child = null;
            if (path == null) return;
            Images.Load(path, (int)(wide * Math.Max(1, BigPicture.ScreenHeight / 1080.0)), b =>
            {
                if (b == null || !wanted()) return;
                if (path.EndsWith("_icon.png"))
                {
                    Image i = new Image { Source = b, Width = box.Width * 0.4, Height = box.Width * 0.4, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                    box.Child = i;
                    return;
                }
                ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
                k.Freeze();
                box.Background = k;
            });
        }

        /// <summary>Logo or name of a game, in a box. Nothing shows until it is known which.</summary>
        public class Sign : Grid
        {
            readonly Image logo = new Image { Stretch = Stretch.Uniform };
            readonly TextBlock title = Bold("", 60);
            readonly double[] sizes;
            readonly double room;
            int ticket;
            public Action Known;
            /// <summary>Stands on the ground of its box, whatever its height.</summary>
            public bool Low { set { logo.VerticalAlignment = title.VerticalAlignment = value ? VerticalAlignment.Bottom : VerticalAlignment.Center; } }

            public Sign(double wide, double high, HorizontalAlignment side, double room, params double[] sizes)
            {
                this.sizes = sizes;
                this.room = room;
                Height = high;
                Width = Math.Max(wide, room);
                logo.MaxWidth = wide;
                logo.MaxHeight = high;
                Ui.Unmirrored(logo);
                logo.HorizontalAlignment = title.HorizontalAlignment = side;
                logo.VerticalAlignment = title.VerticalAlignment = VerticalAlignment.Center;
                if (side == HorizontalAlignment.Center) title.TextAlignment = TextAlignment.Center;
                RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
                Children.Add(logo);
                Children.Add(title);
            }

            /// <summary>How wide what is there is.</summary>
            public double Taken { get { FrameworkElement e = logo.Source != null ? (FrameworkElement)logo : title; e.Measure(new Size(logo.Source != null ? logo.MaxWidth : room, double.PositiveInfinity)); return e.DesiredSize.Width; } }

            public void Show(Game g, string other)
            {
                int mine = ++ticket;
                logo.Source = null;
                title.Text = "";
                if (g == null) { Eve.Titled(title, other, room, sizes); if (Known != null) Known(); return; }
                Logos.Load(g, b =>
                {
                    if (mine != ticket) return;
                    logo.Source = b;
                    if (b == null) Eve.Titled(title, g.Title, room, sizes);
                    if (Known != null) Known();
                });
            }
        }
    }

    // ------------------------------------------------------------ Games

    /// <summary>The home page: what the game is stands low on the left, its picture is in the middle, and the covers roll up and down along the right.</summary>
    public class HorizonGames : Grid
    {
        class Item
        {
            public Game Game;
            public string Icon, Title, Text;
            public Action Run;
            public Grid All;
            public ScaleTransform Size;
            public TranslateTransform Place;
            public int At = int.MinValue;
        }

        readonly Shell S;
        readonly HomeScreen home;
        readonly TopBar bar;
        readonly Canvas stage = Eve.Stage(), column = new Canvas(), words = new Canvas();
        readonly Border frame;
        readonly List<Item> items = new List<Item>();
        Card lit; // under the pointer
        readonly Eve.Sign sign = new Eve.Sign(540, 200, HorizontalAlignment.Left, 640, 80, 64, 52) { Low = true };
        const double Left = 72, MidX = 1700, MidY = 556, Small = 116; // the words; the middle of the chosen cover; how wide the others are
        readonly TextBlock about = Eve.Para(22, 32, 600, 3), song = Ui.Text("", 16, Ui.Soft, Ui.Normal);
        readonly StackPanel buttons, songLine;
        readonly Pill play, details, heart, more, go;
        readonly Pill[] pills;
        readonly StatsRow stats;
        int index, button, ticket;
        bool low; // the buttons have the focus
        double W, H;

        public HorizonGames(Shell s, HomeScreen h)
        {
            S = s;
            home = h;
            bar = new TopBar(s, "Games");
            Children.Add(stage);
            stage.Children.Add(column);
            stage.Children.Add(words);
            frame = new Border { BorderBrush = Ui.Ring, BorderThickness = new Thickness(5), CornerRadius = new CornerRadius(17), IsHitTestVisible = false, CacheMode = new BitmapCache(), Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.White, BlurRadius = 20, ShadowDepth = 0, Opacity = 0.4 } };
            System.Windows.Data.BindingOperations.SetBinding(frame.Effect, System.Windows.Media.Effects.DropShadowEffect.ColorProperty, new System.Windows.Data.Binding("Color") { Source = Ui.Ring });
            Panel.SetZIndex(frame, 20);

            Eve.Set(words, sign, Left, 282);
            Eve.Set(words, about, Left, 612);
            play = new Pill(Glyph.Play, Lang.T("Play"), () => S.Launch(items[index].Game));
            details = new Pill(null, Lang.T("Details"), Open);
            heart = new Pill(Glyph.Heart, null, () => { S.Audio.Play(Sfx.Select); S.ToggleFavorite(items[index].Game); });
            more = new Pill(Glyph.More, null, () => S.GameMenu(items[index].Game));
            go = new Pill(null, Lang.T("Open"), Open);
            pills = new[] { play, details, heart, more, go };
            foreach (Pill p in pills)
            {
                Pill me = p;
                p.Evening(p == play || p == go ? 64 : 56, p == play || p == go ? 23 : 21, p == play || p == go ? 40 : 31);
                p.Margin = new Thickness(0, 0, 15, 0);
                p.VerticalAlignment = VerticalAlignment.Center;
                p.Hover = () => { bar.SetActive(false); low = true; button = Seen().IndexOf(me); Paint(); };
            }
            buttons = Ui.Row(pills);
            Eve.Set(stage, buttons, Left, 746);
            stats = new StatsRow(s);
            Eve.Set(words, new Viewbox { Child = stats, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 700 }, Left, 522);

            song.MaxWidth = 340;
            song.Margin = new Thickness(11, -2, 0, 0);
            songLine = Ui.Row(Ui.Icon(Glyph.Music, 14, Ui.Soft), song);
            songLine.Opacity = 0;
            Children.Add(Ui.At(songLine, HorizontalAlignment.Left, VerticalAlignment.Bottom, Left, 0, 0, 27));
            Children.Add(bar);
        }

        List<Pill> Seen() { return pills.Where(p => p.Visibility == Visibility.Visible).ToList(); }

        /// <summary>The picture for pages that have no game of their own.</summary>
        public string Instead { get { Item i = items.FirstOrDefault(x => x.Game != null && Shell.PictureOf(x.Game) != null); return i == null ? null : Shell.PictureOf(i.Game); } }
        public int Count { get { return items.Count; } }
        public int Index { get { return index; } }
        public bool Low { get { return low; } }

        public void Tick() { bar.Tick(); }
        public void Shown()
        {
            bar.Refresh();
            bar.SetActive(false);
            Paint();
            Tell(false);
            Tick();
            S.UpdateHints();
        }

        public void ShowSong(string name)
        {
            if (!string.IsNullOrEmpty(name)) song.Text = Lang.Name(name);
            Ui.To(songLine, OpacityProperty, string.IsNullOrEmpty(name) ? 0 : 1, 400);
        }

        public void Refresh()
        {
            Item was = index < items.Count ? items[index] : null;
            string size = S.Settings.TileSize;
            W = size == "Small" ? 212 : size == "Large" ? 280 : 246;
            H = W * 1.5; // as covers are, so nothing is cut off and nothing is empty
            column.Children.Clear();
            column.Children.Add(frame);
            frame.Width = W + 10;
            frame.Height = H + 10;
            Canvas.SetLeft(frame, MidX - W / 2 - 5);
            Canvas.SetTop(frame, MidY - H / 2 - 5);
            items.Clear();
            bar.Refresh();
            foreach (Game g in S.Row()) items.Add(new Item { Game = g });
            if (items.Count <= 8)
            {
                items.Add(new Item { Icon = Glyph.Library, Title = Lang.T("Library"), Text = Lang.T("Every game on this PC, sorted and searchable."), Run = () => S.Go("Library") });
                items.Add(new Item { Icon = Glyph.Add, Title = Lang.T("Add a game"), Text = Lang.T("Pick any program or shortcut, or drop files onto this window."), Run = () => S.AddProgram(false) });
            }
            int at = was == null ? -1 : items.FindIndex(x => x.Game == was.Game && x.Title == was.Title);
            index = at >= 0 ? at : Math.Max(0, Math.Min(index, items.Count - 1));
            Place(0, false);
            Tell(false);
            Paint();
        }

        public void Reveal(Game g)
        {
            int i = items.FindIndex(x => x.Game == g);
            if (i < 0) return;
            bar.SetActive(false);
            low = false;
            Go(i, false);
        }

        /// <summary>How many places from the chosen one, the short way round.</summary>
        int Off(int i) { int n = items.Count, k = ((i - index) % n + n) % n; return k > n / 2 ? k - n : k; }

        void Slot(int k, out double x, out double y, out double size, out double seen)
        {
            size = k == 0 ? 1 : Small / W;
            x = MidX - (k == 0 ? W : Small) / 2;
            double small = Small * 1.5, gap = 20;
            y = k == 0 ? MidY - H / 2 : k < 0 ? MidY - H / 2 - gap - small + (k + 1) * (small + 12) : MidY + H / 2 + gap + (k - 1) * (small + 12);
            int a = Math.Abs(k);
            seen = a == 0 ? 1 : a == 1 ? 0.85 : a == 2 ? 0.35 : 0;
        }

        void Go(int to, bool animate)
        {
            if (to < 0 || to >= items.Count) return;
            int step = Off(to);
            if (to == index && animate) { Paint(); return; }
            Light(null); // they roll on, away from the pointer
            index = to;
            S.Evening.Way = step < 0 ? -1 : 1;
            Place(step, animate);
            Tell(animate);
            Paint();
        }

        void Place(int step, bool animate)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Item t = items[i];
                int k = Off(i), was = t.At;
                t.At = k;
                if (Math.Abs(k) > 3) { if (t.All != null) t.All.Visibility = Visibility.Collapsed; continue; }
                if (t.All == null) Make(t, i);
                t.All.Visibility = Visibility.Visible;
                t.All.IsHitTestVisible = Math.Abs(k) < 3;
                Panel.SetZIndex(t.All, 10 - Math.Abs(k));
                double x, y, size, seen;
                Slot(k, out x, out y, out size, out seen);
                if (animate && (was == int.MinValue || Math.Abs(was) > 3 || k != was - step)) // from outside, or round the back
                {
                    double fx, fy, fs, fo;
                    Slot(Math.Max(-3, Math.Min(3, k + step)), out fx, out fy, out fs, out fo);
                    Put(t, fx, fy, fs, 0);
                }
                if (!animate) { Put(t, x, y, size, seen); continue; }
                Ui.To(t.Place, TranslateTransform.XProperty, x, 360);
                Ui.To(t.Place, TranslateTransform.YProperty, y, 360);
                Ui.To(t.Size, ScaleTransform.ScaleXProperty, size, 360);
                Ui.To(t.Size, ScaleTransform.ScaleYProperty, size, 360);
                Ui.To(t.All, OpacityProperty, seen, 300);
            }
        }

        static void Put(Item t, double x, double y, double size, double seen)
        {
            t.Place.BeginAnimation(TranslateTransform.XProperty, null);
            t.Place.BeginAnimation(TranslateTransform.YProperty, null);
            t.Size.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            t.Size.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            t.All.BeginAnimation(OpacityProperty, null);
            t.Place.X = x;
            t.Place.Y = y;
            t.Size.ScaleX = t.Size.ScaleY = size;
            t.All.Opacity = seen;
        }

        void Light(Card c)
        {
            if (lit == c) return;
            if (lit != null) lit.Focused(false, 1);
            lit = c;
            if (c != null) c.Focused(true, 1.05);
        }

        void Make(Item t, int n)
        {
            Card c = Eve.Cover(W, H, 13);
            if (t.Game != null) c.ShowGame(t.Game, 480, null); else c.ShowAction(t.Icon, t.Title);
            t.Size = new ScaleTransform(1, 1);
            t.Place = new TranslateTransform();
            t.All = new Grid { Width = W, Height = H, Children = { c }, RenderTransform = new TransformGroup { Children = { t.Size, t.Place } } };
            Ui.OnClick(c, () => { bool same = n == index && !bar.Active; bar.SetActive(false); low = false; if (same) Open(); else { S.Audio.Play(Sfx.Move); Go(n, true); } });
            Ui.OnHover(c, on => { if (on && n != index) Light(c); else if (lit == c) Light(null); });
            c.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) { bar.SetActive(false); low = false; Go(n, true); } };
            column.Children.Add(t.All);
        }

        void Open()
        {
            Item t = items[index];
            S.Audio.Play(Sfx.Open);
            if (t.Game != null) S.Push(new GameScreen(S, t.Game)); else t.Run();
        }

        /// <summary>Everything about the chosen one, and its picture.</summary>
        void Tell(bool animate)
        {
            if (items.Count == 0) return;
            Item t = items[index];
            Game g = t.Game;
            int mine = ++ticket;
            sign.Show(g, t.Title);
            about.Text = Lang.Name(g == null ? t.Text : g.Description ?? "");
            Ui.Quote(about);
            foreach (Pill p in pills) p.Visibility = (p == go) == (g == null) ? Visibility.Visible : Visibility.Collapsed;
            if (g != null)
            {
                play.Caption = S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Play");
                heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart;
                stats.Show(g);
            }
            stats.Visibility = g == null ? Visibility.Hidden : Visibility.Visible;
            if (animate) Eve.Fade(words);
            if (!S.IsFront(home)) return;
            S.Focus(g);
            S.Evening.Show(g == null ? Instead : Shell.PictureOf(g), Vista.Games);
            S.Evening.Next(new[] { index + 1, index - 1, index + 2 }.Select(i => items[(i + items.Count) % items.Count].Game).Where(x => x != null).Select(Shell.PictureOf));
        }

        void Paint()
        {
            List<Pill> v = Seen();
            button = Math.Max(0, Math.Min(button, v.Count - 1));
            foreach (Pill p in pills) { p.First = (p == play || p == go) && !(low && v[button] != p); p.HasFocus = low && !bar.Active && v[button] == p; }
            Ui.To(frame, OpacityProperty, low || bar.Active ? 0.45 : 1, 160);
        }

        public void OnWheel(int d) { bar.SetActive(false); low = false; S.Audio.Play(Sfx.Move); Go((index - d + items.Count) % items.Count, true); }

        public void OnNav(Nav n)
        {
            Game g = items[index].Game;
            bool moved = false;
            if (n == Nav.NextTab) { S.Audio.Play(Sfx.Tab); S.Go("Apps"); return; }
            if (n == Nav.PrevTab) { S.Audio.Play(Sfx.Tab); S.Go("Hub"); return; }
            if (n == Nav.Play) { if (g != null) S.Launch(g); return; }
            if (n == Nav.Options) { if (g != null) S.GameMenu(g); return; }
            if (n == Nav.Back) { if (low || bar.Active) { low = false; bar.SetActive(false); S.Audio.Play(Sfx.Back); Paint(); } else if (index != 0) { S.Audio.Play(Sfx.Back); Go(0, true); } return; }
            if (bar.Active) { if (n == Nav.Down) { bar.SetActive(false); moved = true; } else bar.OnNav(n); }
            else if (n == Nav.Accept) { if (low) Seen()[button].Click(); else Open(); }
            else if (low)
            {
                if (n == Nav.Right) { if (button < Seen().Count - 1) button++; else low = false; moved = true; }
                else if (n == Nav.Left && button > 0) { button--; moved = true; }
                else if (n == Nav.Down) { low = false; moved = true; }
                else if (n == Nav.Up) { low = false; bar.SetActive(true); moved = true; }
            }
            else if (n == Nav.Left) { low = true; button = 0; moved = true; }
            else if (n == Nav.Up && index == 0) { bar.SetActive(true); moved = true; }
            else
            {
                int to = n == Nav.Up ? index - 1 : n == Nav.Down ? (index + 1) % items.Count : n == Nav.First ? 0 : n == Nav.Last ? items.Count - 1 : index;
                if (to != index) { S.Audio.Play(Sfx.Move); Go(to, true); }
                return;
            }
            if (moved) { S.Audio.Play(Sfx.Move); Paint(); }
        }

        public Hint[] Hints
        {
            get
            {
                Game g = items.Count > index ? items[index].Game : null;
                if (g == null) return new[] { new Hint(Nav.Accept, Lang.T("Open")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) };
                return new[] { new Hint(Nav.Play, S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Play")), new Hint(Nav.Accept, Lang.T("Details")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) };
            }
        }
    }

    // ------------------------------------------------------------ What the other pages share

    public abstract class EveningPage : SkyPage
    {
        protected readonly Canvas Stage = Eve.Stage();
        int ticket;

        protected EveningPage(Shell s, string here) : base(s, here) { Children.Add(Stage); }

        protected T Set<T>(T e, double x, double y) where T : FrameworkElement { return Eve.Set(Stage, e, x, y); }

        /// <summary>A picture that may still have to come from the web.</summary>
        protected void See(string url, Vista v, Ray line)
        {
            int mine = ++ticket;
            string f = Net.Kept(url);
            if (f != null || url == null) { S.Evening.Show(f, v, line); return; }
            S.Evening.Line(line);
            S.Evening.Melt();
            Ui.After(140, () =>
            {
                if (mine != ticket || !S.IsFront(this)) return;
                Net.Later("Picture", () => Net.Picture(url), x => { if (x != null && mine == ticket && S.IsFront(this)) S.Evening.Show(x, v, line); });
            });
        }

        protected void Soon(IEnumerable<string> urls)
        {
            List<string> l = urls.Where(x => x != null).Take(3).ToList();
            if (l.All(x => Net.Kept(x) != null)) { S.Evening.Next(l.Select(Net.Kept)); return; }
            Net.Later("Pictures ahead", () => { foreach (string x in l) Net.Picture(x); return ""; }, x => { if (S.IsFront(this)) S.Evening.Next(l.Select(Net.Kept)); });
        }

        /// <summary>Words to choose from, a line in the colour of the light under the open one.</summary>
        protected class Tabs : StackPanel
        {
            readonly List<Border> all = new List<Border>();
            int open = -1, over = -1;
            public Tabs(IEnumerable<string> names, Action<int> pick)
            {
                Orientation = Orientation.Horizontal;
                foreach (string s in names)
                {
                    int n = all.Count;
                    Border b = new Border { Child = Ui.Text(Lang.T(s), 22, Ui.Soft, Ui.Normal), BorderThickness = new Thickness(0, 0, 0, 3), Padding = new Thickness(0, 4, 0, 8), Margin = new Thickness(0, 0, 38, 0), Background = Ui.Clear, Cursor = Cursors.Hand };
                    Ui.OnClick(b, () => pick(n));
                    Ui.OnHover(b, on => { over = on ? n : over == n ? -1 : over; Paint(); });
                    all.Add(b);
                    Children.Add(b);
                }
            }
            public void Open(int n) { open = n; Paint(); }
            void Paint()
            {
                for (int i = 0; i < all.Count; i++)
                {
                    TextBlock t = (TextBlock)all[i].Child;
                    t.Foreground = i == open || i == over ? Ui.White : Ui.Soft;
                    t.FontWeight = i == open ? FontWeights.Bold : FontWeights.Normal;
                    all[i].BorderBrush = i == open ? (Brush)Ui.Edge : i == over ? Ui.Soft : Ui.Clear;
                }
            }
        }
    }

    // ------------------------------------------------------------ Hub

    /// <summary>The front page: the chosen story large with its picture, the next ones under it, and what you played most.</summary>
    public class HorizonHub : EveningPage
    {
        class Line { public Border All; public TextBlock Title, From; }
        readonly Tabs tabs;
        readonly TextBlock headline = Eve.Bold("", 54), from = Ui.Text("", 20, Ui.Soft, Ui.Normal), sum = Eve.Bold("", 92), games = Ui.Text("", 20, Ui.Soft, Ui.Normal);
        readonly Pill read;
        readonly StackPanel top = new StackPanel { Width = 640 };
        readonly Canvas list = new Canvas(), shelf = new Canvas();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly List<Line> lines = new List<Line>();
        readonly List<Card> covers = new List<Card>();
        List<Game> most = new List<Game>();
        List<NewsItem> library = Feeds.Known("library"), latest = Feeds.Known("latest");
        bool askedLibrary, askedLatest, mine; // mine: the selection is among the games
        int part, at, own;

        public HorizonHub(Shell s) : base(s, "Hub")
        {
            tabs = new Tabs(new[] { "Library news", "Latest news" }, n => { if (n != part) Turn(1); });
            Set(tabs, 1196, 124);
            headline.HorizontalAlignment = from.HorizontalAlignment = HorizontalAlignment.Left;
            from.Margin = new Thickness(2, 13, 0, 21);
            read = new Pill(null, Lang.T("Read"), Accept) { HorizontalAlignment = HorizontalAlignment.Left };
            read.Evening();
            read.Hover = () => { Bar.SetActive(false); mine = false; Paint(); };
            top.Children.Add(headline);
            top.Children.Add(from);
            top.Children.Add(read);
            Set(top, 1194, 206);
            list.RenderTransform = slide;
            Set(list, 1196, 496);
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                Line l = new Line { Title = Ui.Text("", 25, Eve.Bright, Ui.Semi), From = Ui.Text("", 17, Ui.Soft, Ui.Normal) };
                l.From.Margin = new Thickness(0, 6, 0, 0);
                StackPanel p = new StackPanel { Margin = new Thickness(0, 15, 0, 0) };
                p.Children.Add(l.Title);
                p.Children.Add(l.From);
                l.All = new Border { Child = p, Width = 622, Height = 98, BorderBrush = Eve.Thin, BorderThickness = new Thickness(0, 1, 0, 0), Background = Ui.Clear, Cursor = Cursors.Hand };
                Ui.OnHover(l.All, on => { l.Title.Foreground = on ? Eve.Hot : Eve.Bright; l.From.Foreground = on ? Ui.White : Ui.Soft; l.All.BorderBrush = on ? Ui.Soft : Eve.Thin; });
                Ui.OnClick(l.All, () => { Bar.SetActive(false); mine = false; S.Audio.Play(Sfx.Move); Go(at + 1 + k); Paint(); });
                lines.Add(l);
                Eve.Set(list, l.All, 0, k * 98);
            }
            Set(Ui.Text(Lang.T("Playtime").ToUpperInvariant(), 15, Ui.Soft, Ui.Normal), 102, 794);
            sum.LineHeight = 100;
            Set(sum, 98, 808);
            Set(games, 102, 922);
            Set(shelf, 0, 0);
            Children.Add(Bar);
            Me();
            Open();
            List<Game> all = S.VisibleGames().ToList();
            Net.Later("Library news", () => Feeds.Library(all), r => { askedLibrary = true; bool other = Other(library, r); if (r != null && r.Count > 0) library = r; if (part == 0) { if (other) Open(); else Picture(); } });
            Net.Later("Latest news", () => Feeds.Latest(), r => { askedLatest = true; bool other = Other(latest, r); if (r != null && r.Count > 0) latest = r; if (part == 1) { if (other) Open(); else Picture(); } });
        }

        List<NewsItem> Now { get { return (part == 0 ? library : latest) ?? new List<NewsItem>(); } }

        /// <summary>Whether there is something else to show than before. Someone reading further along is left alone.</summary>
        bool Other(List<NewsItem> had, List<NewsItem> now) { return had == null || (now != null && now.Count > 0 && at == 0 && now[0].Link != had[0].Link); }

        void Me()
        {
            List<Game> all = S.VisibleGames().Where(g => !g.IsApp).ToList();
            most = all.Where(g => g.TotalSeconds > 0).OrderByDescending(g => g.TotalSeconds).Take(4).ToList();
            own = Math.Max(0, Math.Min(own, most.Count - 1));
            if (most.Count == 0) mine = false;
            sum.Text = Lang.LongTime(all.Sum(g => g.TotalSeconds));
            games.Text = Lang.Games(all.Count);
            sum.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double x0 = Math.Max(346, 98 + sum.DesiredSize.Width + 40);
            shelf.Children.Clear();
            covers.Clear();
            for (int i = 0; i < most.Count; i++)
            {
                int n = i;
                Card c = Eve.Cover(102, 140, 10);
                c.ShowGame(most[i], 240, null);
                c.MouseEnter += delegate { if (!Shell.MouseMoved) return; Bar.SetActive(false); mine = true; own = n; Paint(); S.UpdateHints(); };
                Ui.OnClick(c, () => { mine = true; own = n; Accept(); });
                covers.Add(c);
                Eve.Set(shelf, c, x0 + i * 122, 800);
                long sec = most[i].TotalSeconds;
                Eve.Set(shelf, new Grid { Width = 122, Children = { Centred(Ui.Text(Lang.LongTime(sec), 18, Ui.White, Ui.Semi)) } }, x0 - 10 + i * 122, 957);
            }
        }

        static TextBlock Centred(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; return t; }

        void Open() { at = 0; tabs.Open(part); Tell(0); }

        void Go(int to)
        {
            int n = Now.Count;
            if (n == 0) return;
            int step = Math.Sign(to - at);
            at = (to % n + n) % n;
            S.Evening.Way = step < 0 ? -1 : 1;
            Tell(step);
        }

        void Tell(int step)
        {
            List<NewsItem> l = Now;
            NewsItem x = at < l.Count ? l[at] : null;
            bool asked = part == 0 ? askedLibrary : askedLatest;
            Eve.Titled(headline, x != null ? x.Title : Lang.T(!asked ? "Loading..." : Net.Why(part == 0 ? "No news for your games" : "News could not be loaded")), 640, 54, 46, 38);
            Ui.Quote(headline);
            from.Text = x == null ? "" : Lang.Name(x.From) + "  \u00B7  " + x.Age;
            read.Visibility = x == null ? Visibility.Hidden : Visibility.Visible;
            for (int i = 0; i < lines.Count; i++)
            {
                int k = at + 1 + i;
                bool there = i < l.Count - 1;
                lines[i].All.Visibility = there ? Visibility.Visible : Visibility.Hidden;
                if (!there) continue;
                NewsItem y = l[k % l.Count];
                lines[i].Title.Text = Lang.Name(y.Title);
                lines[i].From.Text = Lang.Name(y.From) + "  \u00B7  " + y.Age;
            }
            Eve.Fade(top);
            if (step != 0) { slide.BeginAnimation(TranslateTransform.YProperty, null); slide.Y = 60 * step; Ui.To(slide, TranslateTransform.YProperty, 0, 380); }
            Eve.Fade(list);
            Picture();
        }

        int asking;

        /// <summary>The sharpest picture there is of the story.</summary>
        void Picture()
        {
            if (!S.IsFront(this)) return;
            int turn = ++asking;
            List<NewsItem> l = Now, there = part == 0 ? latest : library;
            if (at >= l.Count) { S.Evening.Show(S.Home.Instead, Vista.Hub); return; }
            NewsItem x = l[at];
            if (part == 0 && !askedLibrary && x.More == null) { S.Evening.Line(null); S.Evening.Melt(); return; } // kept by an older version, with a small picture only; the news of now are on their way
            string f = Sharp.Known(x);
            if (f != null) S.Evening.Show(f, Vista.Hub);
            else
            {
                S.Evening.Line(null);
                S.Evening.Melt();
                Ui.After(110, () =>
                {
                    if (turn == asking && S.IsFront(this)) Net.Later("Picture of the news", () => Sharp.Find(x), y => { if (turn == asking && S.IsFront(this)) S.Evening.Show(y ?? S.Home.Instead, Vista.Hub); });
                });
            }
            List<NewsItem> next = new[] { at + 1, at - 1 + l.Count }.Select(i => l[i % l.Count]).Concat((there ?? new List<NewsItem>()).Take(1)).Distinct().ToList();
            if (next.All(i => Sharp.Known(i) != null)) S.Evening.Next(next.Select(Sharp.Known));
            else Net.Later("Pictures ahead", () => { foreach (NewsItem i in next) Sharp.Find(i); return ""; }, r => { if (turn == asking && S.IsFront(this)) S.Evening.Next(next.Select(Sharp.Known)); });
        }

        protected override void Turn(int d) { part = 1 - part; mine = false; S.Audio.Play(Sfx.Tab); Open(); Paint(); S.UpdateHints(); }

        protected override bool Step(Nav n)
        {
            if (mine)
            {
                if (n == Nav.Left && own > 0) { own--; return true; }
                if (n == Nav.Right) { if (own < most.Count - 1) own++; else mine = false; return true; }
                if (n == Nav.Up) { mine = false; return true; }
                return false;
            }
            if (n == Nav.Left && most.Count > 0) { mine = true; own = most.Count - 1; return true; }
            if (n == Nav.Up && at > 0) { Go(at - 1); return true; }
            if (n == Nav.Down && at < Now.Count - 1) { Go(at + 1); return true; }
            return false;
        }

        protected override void Paint()
        {
            read.First = true;
            read.HasFocus = !mine && !Bar.Active;
            for (int i = 0; i < covers.Count; i++) covers[i].Focused(mine && i == own && !Bar.Active, 1.08);
        }

        protected override void Accept()
        {
            if (mine) { if (own < most.Count) { S.Audio.Play(Sfx.Open); S.Push(new GameScreen(S, most[own])); } return; }
            if (at < Now.Count) { S.Audio.Play(Sfx.Open); S.OpenWeb(Now[at].Link); }
        }

        public override void Shown() { S.Focus(null, true); Picture(); base.Shown(); }
        public override void Refresh() { base.Refresh(); Me(); Paint(); }

        /// <summary>For the self-test.</summary>
        public int Stories { get { return Now.Count; } }
        public int At { get { return at; } }
        public bool AtGames { get { return mine; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, mine ? Lang.T("Details") : Lang.T("Read")), new Hint(Nav.NextTab, Lang.T(part == 0 ? "Latest news" : "Library news")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Library

    /// <summary>The library is a skyline: every place games come from is a building of covers on the horizon.</summary>
    public class HorizonLibrary : EveningPage
    {
        const double First = 200;
        double CoverW = 147, CoverH = 206, PitchX = 158, PitchY = 216, Street = 64; // by the size chosen in the settings
        int floors = 3;
        string cut;
        class Tower { public string Name; public double X; public int From, Columns; public FrameworkElement Sign; public TextBlock Word; public TranslateTransform Place = new TranslateTransform(); public int Count; }
        class Stack1 { public double X; public Tower In; public List<Game> Games; } // games[0] stands on the ground
        class Cover1 { public Card Card; public Grid All; public TranslateTransform Place = new TranslateTransform(); }

        readonly Canvas city = new Canvas();
        readonly Eve.Sign sign = new Eve.Sign(220, 88, HorizontalAlignment.Left, 900, 46, 36);
        readonly TextBlock facts = Ui.Text("", 20, Eve.Words, Ui.Normal), empty = Ui.Text("", 28, Ui.White, Ui.Normal);
        readonly Canvas about = new Canvas();
        readonly Pill sort;
        readonly SunDot sun = new SunDot(7);
        readonly TranslateTransform sunPlace = new TranslateTransform();
        readonly List<Tower> towers = new List<Tower>();
        readonly List<Stack1> stacks = new List<Stack1>();
        readonly Dictionary<Game, Cover1> live = new Dictionary<Game, Cover1>();
        readonly Stack<Cover1> spare = new Stack<Cover1>();
        int col, row;
        double scroll, wide;
        bool head; // the focus is on how they are sorted

        public HorizonLibrary(Shell s) : base(s, "Library")
        {
            Set(city, 0, 0);
            sun.RenderTransform = sunPlace;
            Set(sun, 0, 0);
            Set(about, 0, 0);
            Eve.Set(about, sign, 97, 98);
            Eve.Set(about, facts, 306, 129);
            sign.Known = () => { Canvas.SetLeft(facts, 97 + sign.Taken + 28); };
            sort = new Pill(Glyph.Sort, "", NextSort);
            sort.Evening();
            sort.Hover = () => { Bar.SetActive(false); head = true; Paint(); };
            Eve.Right(Stage, sort, 102, 112);
            Set(empty, 200, 500);
            Children.Add(Bar);
            Refresh();
        }

        public Game Chosen { get { return col < stacks.Count && row < stacks[col].Games.Count ? stacks[col].Games[row] : null; } }

        static string From(Game g) { return g.Platform == "PC" ? g.Source ?? "PC" : g.Platform; }

        public override void Refresh()
        {
            base.Refresh();
            Game keep = Chosen;
            if (cut != S.Settings.TileSize)
            {
                cut = S.Settings.TileSize;
                Func<double, double, double, double> z = (a, b, d) => HomeScreen.Sized(S.Settings, a, b, d);
                floors = (int)z(4, 3, 2);
                CoverW = z(110, 147, 221);
                CoverH = z(154, 206, 310);
                PitchX = z(119, 158, 236);
                PitchY = z(162, 216, 324);
                Street = z(92, 64, 64);
                foreach (Cover1 c in live.Values.Concat(spare)) city.Children.Remove(c.All);
                live.Clear();
                spare.Clear();
                scroll = 0;
            }
            foreach (Tower t in towers) city.Children.Remove(t.Sign);
            towers.Clear();
            stacks.Clear();
            sort.Caption = Lang.T(LibraryScreen.Sorts.Contains(S.Settings.Sort) ? S.Settings.Sort : LibraryScreen.Sorts[0]);
            List<List<Game>> groups = S.VisibleGames().Where(g => !g.IsApp).GroupBy(From).OrderByDescending(g => g.Any(y => y.Platform == "PC")).ThenByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => LibraryScreen.Sorted(g, S.Settings.Sort).ToList()).ToList();
            List<Game> hidden = LibraryScreen.Sorted(S.HiddenGames(), S.Settings.Sort).ToList();
            if (hidden.Count > 0) groups.Add(hidden);
            double x = First;
            foreach (List<Game> l in groups)
            {
                Tower t = new Tower { Name = l == hidden ? Lang.T("Hidden") : Lang.Maybe(From(l[0])), X = x, From = stacks.Count, Columns = (l.Count + floors - 1) / floors, Count = l.Count };
                for (int c = 0; c < t.Columns; c++) stacks.Add(new Stack1 { X = x + c * PitchX, In = t, Games = l.Skip(c * floors).Take(floors).Reverse().ToList() }); // the first is at the top, and nothing hangs in the air
                t.Word = Ui.Text(t.Name, 23, Eve.Quiet, Ui.Normal);
                TextBlock n = Ui.Text(Lang.Games(l.Count), 17, Ui.Soft, Ui.Normal);
                n.Margin = new Thickness(0, 4, 0, 0);
                t.Word.HorizontalAlignment = n.HorizontalAlignment = HorizontalAlignment.Center;
                StackPanel p = new StackPanel { Width = 320, Background = Ui.Clear, Cursor = Cursors.Hand, RenderTransform = t.Place };
                p.Children.Add(t.Word);
                p.Children.Add(n);
                Ui.OnClick(p, () => { S.Audio.Play(Sfx.Tab); Pick(t.From, stacks[t.From].Games.Count - 1, true); });
                Ui.OnHover(p, on => { t.Word.Foreground = on ? Eve.Hot : t.Word.FontWeight == FontWeights.Bold ? Ui.White : Eve.Quiet; n.Foreground = on ? Ui.White : Ui.Soft; });
                t.Sign = p;
                towers.Add(t);
                Eve.Set(city, p, -160, 0);
                x += t.Columns * PitchX - (PitchX - CoverW) + Street;
            }
            wide = x - Street - First;
            empty.Text = stacks.Count > 0 ? "" : Lang.T("No games here yet. Add one, or add a games folder in Settings.");
            sun.Visibility = stacks.Count > 0 ? Visibility.Visible : Visibility.Hidden;
            int at = keep == null ? -1 : stacks.FindIndex(k => k.Games.Contains(keep));
            if (at >= 0) { col = at; row = stacks[at].Games.IndexOf(keep); }
            else { col = Math.Max(0, Math.Min(col, stacks.Count - 1)); row = stacks.Count == 0 ? 0 : keep == null ? stacks[col].Games.Count - 1 : Math.Min(row, stacks[col].Games.Count - 1); }
            foreach (Cover1 c in live.Values) Away(c);
            live.Clear();
            Place(false);
            Tell(false);
            Paint();
        }

        void Away(Cover1 c) { c.All.Visibility = Visibility.Collapsed; c.Card.Focused(false, 1); spare.Push(c); }

        /// <summary>The chosen building column is always whole on the page; the city moves under the sky for it.</summary>
        void Place(bool animate)
        {
            double was = scroll, room = 1720 - First;
            if (stacks.Count > 0)
            {
                double x = stacks[col].X - First, peek = PitchX * 0.7, one = CoverW + (col < stacks.Count - 1 ? peek : 0), before = col > 0 ? peek : 0;
                if (x - before < scroll) scroll = x - before;
                if (x + one > scroll + room) scroll = x + one - room;
            }
            scroll = Math.Max(0, Math.Min(scroll, Math.Max(0, wide - room)));
            if (!animate) was = scroll;
            List<Game> gone = live.Keys.ToList();
            foreach (Stack1 s in stacks)
            {
                double x = s.X - scroll, old = s.X - was;
                if ((x < -CoverW - 43 || x > 1960) && (old < -CoverW - 43 || old > 1960)) continue;
                for (int r = 0; r < s.Games.Count; r++)
                {
                    Game g = s.Games[r];
                    gone.Remove(g);
                    Cover1 c;
                    if (!live.TryGetValue(g, out c))
                    {
                        c = spare.Count > 0 ? spare.Pop() : NewCover();
                        live[g] = c;
                        c.All.Visibility = Visibility.Visible;
                        c.Card.ShowGame(g, CoverW > 200 ? 500 : 330, null);
                        Move(c.Place, old, Top(old, r), false);
                    }
                    Move(c.Place, x, Top(x, r), animate);
                }
            }
            foreach (Game g in gone) { Away(live[g]); live.Remove(g); }
            foreach (Tower t in towers)
            {
                double l = Math.Max(First - 60, t.X - scroll), broad = t.Columns * PitchX - (PitchX - CoverW), r = Math.Min(1780, t.X - scroll + broad), mid = r - l > 60 ? (l + r) / 2 : t.X - scroll + broad / 2;
                Move(t.Place, mid, Ray.HorizonY(mid) + 20, animate);
            }
            if (stacks.Count > 0) { double x = stacks[col].X - scroll + CoverW / 2; Move(sunPlace, x, Ray.HorizonY(x), animate); }
        }

        double Top(double x, int r) { return Ray.HorizonY(x + CoverW / 2) - (r + 1) * PitchY; }

        static void Move(TranslateTransform t, double x, double y, bool animate)
        {
            if (animate) { Ui.To(t, TranslateTransform.XProperty, x, 340); Ui.To(t, TranslateTransform.YProperty, y, 340); return; }
            t.BeginAnimation(TranslateTransform.XProperty, null);
            t.BeginAnimation(TranslateTransform.YProperty, null);
            t.X = x;
            t.Y = y;
        }

        Cover1 NewCover()
        {
            Cover1 c = new Cover1 { Card = Eve.Cover(CoverW, CoverH, CoverW > 200 ? 15 : 12) };
            c.All = new Grid { Children = { c.Card }, RenderTransform = c.Place };
            // Only a column that is whole on the page: another would run away from under the pointer.
            c.Card.MouseEnter += delegate { if (Shell.MouseMoved && c.Place.X >= First - 1 && c.Place.X <= 1720 - CoverW + 1) Choose(c, false, true); };
            Ui.OnClick(c.Card, () => { if (c.Card.Game == Chosen && !head && !Bar.Active) Accept(); else Choose(c, true, false); });
            c.Card.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) Choose(c, false, false); };
            city.Children.Add(c.All);
            return c;
        }

        void Choose(Cover1 c, bool sound, bool still)
        {
            int at = stacks.FindIndex(k => k.Games.Contains(c.Card.Game));
            if (at < 0) return;
            double keep = scroll;
            if (sound) S.Audio.Play(Sfx.Move);
            Pick(at, stacks[at].Games.IndexOf(c.Card.Game), !still);
        }

        void Pick(int c, int r, bool scrolls)
        {
            Bar.SetActive(false);
            head = false;
            bool other = c != col || r != row;
            col = c;
            row = r;
            if (other)
            {
                if (scrolls) Place(true); else { double x = stacks[col].X - scroll + CoverW / 2; Move(sunPlace, x, Ray.HorizonY(x), true); }
                Tell(true);
            }
            Paint();
        }

        void Tell(bool animate)
        {
            Game g = Chosen;
            sign.Show(g, "");
            facts.Text = g == null ? "" : (g.TotalSeconds > 0 ? Lang.PlayTime(g.TotalSeconds) + "  \u00B7  " : "") + g.LastPlayedText + "  \u00B7  " + Lang.Maybe(From(g));
            if (animate) Eve.Fade(about);
            if (S.IsFront(this)) Picture();
        }

        void Picture()
        {
            Game g = Chosen;
            S.Focus(g, true);
            S.Evening.Show(g == null ? S.Home.Instead : Shell.PictureOf(g) ?? S.Home.Instead, Vista.Library);
            S.Evening.Next(new[] { Near(1), Near(-1) }.Where(x => x != null).Select(Shell.PictureOf));
        }

        Game Near(int d) { int c = col + d; return c < 0 || c >= stacks.Count ? null : stacks[c].Games[Math.Min(row, stacks[c].Games.Count - 1)]; }

        void NextSort()
        {
            S.Settings.Sort = LibraryScreen.Sorts[(Array.IndexOf(LibraryScreen.Sorts, S.Settings.Sort) + 1) % LibraryScreen.Sorts.Length];
            S.Store.SaveSettings();
            S.Audio.Play(Sfx.Tab);
            col = 0;
            row = 99;
            stacks.Clear();
            Refresh();
        }

        protected override void Paint()
        {
            bool on = !head && !Bar.Active;
            Game now = Chosen;
            foreach (KeyValuePair<Game, Cover1> c in live)
            {
                c.Value.Card.Focused(on && c.Key == now, CoverW > 200 ? 1.09 : 1.177);
                Panel.SetZIndex(c.Value.All, c.Key == now ? 5 : 0);
            }
            sort.HasFocus = head && !Bar.Active;
            foreach (Tower t in towers)
            {
                bool here = col < stacks.Count && stacks[col].In == t;
                t.Word.Foreground = here ? Ui.White : Eve.Quiet;
                t.Word.FontWeight = here ? FontWeights.Bold : FontWeights.Normal;
            }
        }

        protected override void Accept()
        {
            if (head) { sort.Click(); return; }
            if (Chosen == null) return;
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, Chosen));
        }

        /// <summary>To the next building.</summary>
        protected override void Turn(int d)
        {
            if (stacks.Count == 0) return;
            int t = towers.IndexOf(stacks[col].In) + d;
            if (t < 0 || t >= towers.Count) return;
            S.Audio.Play(Sfx.Tab);
            Pick(towers[t].From, stacks[towers[t].From].Games.Count - 1, true);
        }

        protected override bool Step(Nav n)
        {
            if (stacks.Count == 0) return false;
            if (head) { if (n != Nav.Down) return false; head = false; return true; }
            int c = col, r = row;
            if (n == Nav.Left) c--;
            else if (n == Nav.Right) c++;
            else if (n == Nav.First) c = 0;
            else if (n == Nav.Last) c = stacks.Count - 1;
            else if (n == Nav.Down) r--;
            else if (n == Nav.Up) { if (row == stacks[col].Games.Count - 1) { head = true; return true; } r++; }
            if (c < 0 || c >= stacks.Count || r < 0) return false;
            if (n != Nav.Up && n != Nav.Down) r = Math.Min(r, stacks[c].Games.Count - 1);
            if (c == col && r == row) return false;
            Pick(c, r, true);
            return true;
        }

        public override void OnWheel(int d) { Bar.SetActive(false); if (Step(d > 0 ? Nav.Left : Nav.Right)) S.Audio.Play(Sfx.Move); }

        public override void OnNav(Nav n)
        {
            Game g = Chosen;
            if (n == Nav.Filter) Turn(towers.Count > 0 && stacks[col].In == towers[towers.Count - 1] ? 1 - towers.Count : 1);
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

        public override void Shown() { head = false; Picture(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return stacks.Sum(s => s.Games.Count); } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Play, Lang.T("Play")), new Hint(Nav.Accept, Lang.T("Details")), new Hint(Nav.NextTab, Lang.T("Next platform")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")) }; } }
    }

    // ------------------------------------------------------------ Store

    /// <summary>The store: one offer large, its discount as a ring of light, and the others along the bottom.</summary>
    public class HorizonStore : EveningPage
    {
        class Offer { public Grid All; public Border Art, Edge; public ScaleTransform Size = new ScaleTransform(1, 1); public TextBlock Name1; }
        readonly Tabs tabs;
        readonly Canvas about = new Canvas(), row = new Canvas();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly Grid name = new Grid { Width = 640, Height = 172 };
        readonly TextBlock title = Eve.Bold("", 62), words = Eve.Para(20, 29, 560, 3), less = Eve.Bold("", 44), price = Eve.Bold("", 58), old = Ui.Text("", 25, Ui.Soft, Ui.Normal), message = Ui.Text("", 28, Ui.White, Ui.Normal);
        readonly StackPanel money, pay;
        readonly Grid ring;
        readonly Pill open;
        readonly List<Offer> offers = new List<Offer>();
        List<StoreItem> items = new List<StoreItem>();
        int part, at, first, asked;

        public HorizonStore(Shell s) : base(s, "Store")
        {
            tabs = new Tabs(StoreScreen.Names, n => { if (n != part) Part(n); });
            Set(tabs, 102, 124);
            Set(about, 0, 0);
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.VerticalAlignment = VerticalAlignment.Bottom;
            name.Children.Add(title);
            Eve.Set(about, name, 100, 208);
            Eve.Set(about, words, 102, 398);
            less.HorizontalAlignment = HorizontalAlignment.Center;
            ring = new Grid { Width = 192, Height = 192, Children = { new Ellipse { Margin = new Thickness(6), Stroke = Eve.Thin, StrokeThickness = 3 }, less } };
            Eve.Set(about, ring, 104, 512);
            old.TextDecorations = TextDecorations.Strikethrough;
            old.Margin = new Thickness(20, 8, 0, 0);
            open = new Pill(null, Lang.T("Open in Steam"), Accept) { Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            open.Evening();
            open.First = true;
            money = Ui.Row(price, old);
            pay = new StackPanel();
            pay.Children.Add(money);
            pay.Children.Add(open);
            Eve.Set(about, pay, 340, 526);
            row.RenderTransform = slide;
            Set(row, 0, 0);
            Set(message, 102, 300);
            Children.Add(Bar);
            Part(0);
        }

        void Part(int n)
        {
            part = n;
            int mine = ++asked;
            tabs.Open(n);
            items = new List<StoreItem>();
            at = first = 0;
            Build();
            message.Text = Lang.T("Loading...");
            Net.Later("Store", () => Feeds.Store(StoreScreen.Keys[n]), r =>
            {
                if (mine != asked) return;
                items = r ?? new List<StoreItem>();
                message.Text = items.Count > 0 ? "" : Lang.T(Net.Why("The store could not be loaded. Check your connection and try again."));
                Build();
            });
        }

        void Build()
        {
            row.Children.Clear();
            offers.Clear();
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            slide.X = 0;
            for (int i = 0; i < items.Count; i++)
            {
                int n = i;
                StoreItem x = items[i];
                Offer o = new Offer();
                o.Art = Ui.Unmirrored(new Border { Width = 271, Height = 156, CornerRadius = new CornerRadius(12), Background = Card.Plain(x.Name) });
                o.Edge = new Border { BorderBrush = Ui.Ring, BorderThickness = new Thickness(4), CornerRadius = new CornerRadius(16), Margin = new Thickness(-4), Opacity = 0 };
                Border under = Eve.Under();
                Grid face = new Grid { Width = 271, Height = 156, Children = { under, o.Art, o.Edge }, RenderTransform = o.Size, RenderTransformOrigin = new Point(0.5, 0.7) };
                o.All = new Grid { Width = 271, Height = 156, Background = Ui.Clear, Cursor = Cursors.Hand, Children = { face } };
                o.All.MouseEnter += delegate { if (Shell.MouseMoved && n >= first && n < first + 6) Pick(n, false); };
                Ui.OnClick(o.All, () => { if (n == at) Accept(); else Pick(n, true); });
                Eve.Set(row, o.All, 102 + i * 291, 780);
                o.Name1 = Ui.Text(x.Name, 18, Eve.Bright, Ui.Semi);
                o.Name1.HorizontalAlignment = HorizontalAlignment.Left;
                TextBlock cost = Ui.Text("", 18, Ui.White, Ui.Semi);
                if (x.Discount > 0) cost.Inlines.Add(new Run(Lang.Number("-" + x.Discount + "%") + "  ") { Foreground = Ui.Edge });
                cost.Inlines.Add(new Run(Lang.Number(Lang.Maybe(x.Price))));
                cost.HorizontalAlignment = HorizontalAlignment.Right;
                cost.Measure(new Size(400, 40));
                o.Name1.MaxWidth = Math.Max(60, 267 - cost.DesiredSize.Width - 12);
                Eve.Set(row, new Grid { Width = 267, Children = { o.Name1, cost } }, 104 + i * 291, 956);
                offers.Add(o);
                string url = x.Image;
                if (url != null) Net.Later("Offer picture", () => Net.Picture(url), f => { if (f != null) Images.Load(f, (int)(300 * Math.Max(1, BigPicture.ScreenHeight / 1080.0)), b =>
                {
                    if (b == null) return;
                    ImageBrush k = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                    k.Freeze();
                    o.Art.Background = k;
                }); });
            }
            Sight(false);
            Tell(false);
            Paint();
        }

        /// <summary>Six are on the page.</summary>
        void Sight(bool animate)
        {
            first = Math.Max(0, Math.Min(Math.Max(Math.Min(first, at), at - 5), Math.Max(0, items.Count - 6)));
            if (animate) Ui.To(slide, TranslateTransform.XProperty, -first * 291, 320); else slide.X = -first * 291;
        }

        void Pick(int n, bool sound)
        {
            Bar.SetActive(false);
            if (n != at) { S.Evening.Way = n < at ? -1 : 1; at = n; if (sound) S.Audio.Play(Sfx.Move); Sight(true); Tell(true); }
            Paint();
        }

        void Tell(bool animate)
        {
            StoreItem x = at < items.Count ? items[at] : null;
            about.Visibility = x == null ? Visibility.Hidden : Visibility.Visible;
            if (x != null)
            {
                Eve.Titled(title, x.Name, 640, 66, 54, 42);
                words.Text = Lang.Name(x.About ?? "");
                Ui.Quote(words);
                bool cheaper = x.Discount > 0;
                ring.Visibility = cheaper ? Visibility.Visible : Visibility.Collapsed;
                less.Text = Lang.Number("-" + x.Discount + "%");
                price.Text = Lang.Number(Lang.Maybe(x.Price));
                old.Text = cheaper ? Lang.Number(x.OldPrice) : "";
                Canvas.SetLeft(pay, cheaper ? 340 : 102);
            }
            if (animate) Eve.Fade(about);
            Picture();
        }

        static string Best(StoreItem i) { return i.Hero ?? i.HeroSmall ?? i.Image; }

        void Picture()
        {
            if (!S.IsFront(this)) return;
            StoreItem x = at < items.Count ? items[at] : null;
            See(x == null ? null : Best(x), Vista.Store, x == null || x.Discount <= 0 ? Ray.Flat(744) : Ray.Ring(200, 608, 90, x.Discount / 100.0));
            Soon(new[] { at + 1, at + 2 }.Where(i => i < items.Count).Select(i => Best(items[i])));
        }

        protected override void Turn(int d)
        {
            int n = part + d;
            if (n < 0 || n >= StoreScreen.Names.Length) return;
            S.Audio.Play(Sfx.Tab);
            Bar.SetActive(false);
            Part(n);
        }

        protected override bool Step(Nav n)
        {
            int to = at + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (n == Nav.First) to = 0; else if (n == Nav.Last) to = items.Count - 1;
            if (to == at || to < 0 || to >= items.Count) return false;
            Pick(to, false);
            return true;
        }

        public override void OnWheel(int d) { Bar.SetActive(false); if (Step(d > 0 ? Nav.Left : Nav.Right)) S.Audio.Play(Sfx.Move); }

        protected override void Paint()
        {
            for (int i = 0; i < offers.Count; i++)
            {
                bool on = i == at, near = i >= first && i < first + 6;
                Offer o = offers[i];
                Ui.To(o.Edge, OpacityProperty, on && !Bar.Active ? 1 : 0, 160);
                Ui.To(o.Size, ScaleTransform.ScaleXProperty, on ? 1.05 : 1, 200);
                Ui.To(o.Size, ScaleTransform.ScaleYProperty, on ? 1.05 : 1, 200);
                Ui.To(o.All, OpacityProperty, on ? 1 : near ? 0.85 : 0.3, 200);
                Panel.SetZIndex(o.All, on ? 5 : 0);
            }
            open.HasFocus = false;
        }

        protected override void Accept()
        {
            if (at >= items.Count) return;
            S.Audio.Play(Sfx.Open);
            S.OpenStorePage(items[at].Id);
        }

        public override void Shown() { S.Focus(null); Picture(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Offers { get { return items.Count; } }
        public int At { get { return at; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, Lang.T("Open in Steam")), new Hint(Nav.NextTab, Lang.T("Switch section")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Apps

    /// <summary>The apps are shelves. The open one glows like the evening behind a hill, and shows the games the app plays.</summary>
    public class HorizonApps : EveningPage
    {
        const double Shut = 112, Wide = 346, Top0 = 112, End = 1018;
        double k = 1; // how much the shelves are enlarged, by the size chosen in the settings
        /// <summary>Places on a shelf from the near side, and from the far one, before it is enlarged.</summary>
        double L(double x) { return x + 102 / k - 102; }
        double R(double x) { return x + 1818 / k - 1818; }
        class Shelf
        {
            public Game App;
            public Canvas All = new Canvas { Width = 1920, Height = Wide }, Small = new Canvas(), Large = new Canvas();
            public TranslateTransform Place = new TranslateTransform();
            public Pill Open, Options;
            public List<Card> Covers = new List<Card>();
            public Border Hit, Line;
            public TextBlock Name1;
            public bool Made;
        }
        readonly List<Shelf> shelves = new List<Shelf>();
        int at, zone, first; // zone: 0 the shelf, 1 Open, 2 Options, 3 and on the games

        public HorizonApps(Shell s) : base(s, "Apps")
        {
            Children.Add(Bar);
            Refresh();
        }

        Shelf Now { get { return at < shelves.Count ? shelves[at] : null; } }

        public override void Refresh()
        {
            base.Refresh();
            Game keep = Now == null ? null : Now.App;
            k = HomeScreen.Sized(S.Settings, 0.84, 1, 1.15);
            foreach (Shelf x in shelves) Stage.Children.Remove(x.All);
            shelves.Clear();
            foreach (Game g in S.VisibleGames().Where(g => g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title)) Add(g);
            Add(null);
            int i = keep == null ? -1 : shelves.FindIndex(x => x.App == keep);
            at = i >= 0 ? i : Math.Max(0, Math.Min(at, shelves.Count - 1));
            Place(false);
            Tell();
            Paint();
        }

        static Border Tile1(Game g, double size)
        {
            Border b = Ui.Unmirrored(new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.24), Background = Ui.Solid(255, 36, 39, 46) });
            TextBlock letter = Eve.Bold(g.Title.Length > 0 ? g.Title.Substring(0, 1).ToUpperInvariant() : "", size * 0.45);
            letter.HorizontalAlignment = HorizontalAlignment.Center;
            b.Child = letter;
            string path = g.CoverPath;
            Images.Load(path, 256, p =>
            {
                if (p == null) return;
                if (path.EndsWith("_icon.png"))
                {
                    Image i = new Image { Source = p, Width = size * 0.62, Height = size * 0.62, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                    b.Child = i;
                    return;
                }
                ImageBrush k = new ImageBrush(p) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
                k.Freeze();
                b.Background = k; // a real cover fills the tile
                b.Child = null;
            });
            return b;
        }

        /// <summary>The games on this PC that an emulator plays.</summary>
        List<Game> Of(Game app, out EmulatorDef def)
        {
            EmulatorDef d = def = Emulators.Of(app);
            if (d == null) return new List<Game>();
            return S.VisibleGames().Where(g => !g.IsApp && d.Platforms.Contains(g.Platform)).Where(g => { Emulator e = Emulators.Choose(g); return e == null || e.Def.Id == d.Id; }).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
        }

        string Info(Game g, EmulatorDef def, int games)
        {
            return def != null ? Lang.Name(string.Join(", ", def.Platforms.Take(3))) + (games > 0 ? "  \u00B7  " + Lang.Games(games) : "") : Lang.T("Last opened") + "  \u00B7  " + g.LastPlayedText;
        }

        void Add(Game g)
        {
            int n = shelves.Count;
            Shelf x = new Shelf { App = g };
            x.All.RenderTransform = new TransformGroup { Children = { new ScaleTransform(k, k), x.Place } };
            x.Hit = new Border { Width = 1716 / k, Height = Shut, Background = Ui.Clear, Cursor = Cursors.Hand };
            // The pointer only marks one: if it opened it, the shelves would run away from under it.
            x.Hit.MouseEnter += delegate { if (Shell.MouseMoved && n != at) x.Name1.Foreground = Eve.Hot; };
            x.Hit.MouseLeave += delegate { x.Name1.Foreground = x.App == null ? Eve.Quiet : Eve.Bright; };
            Ui.OnClick(x.Hit, () => { Bar.SetActive(false); zone = 0; if (n == at) Accept(); else { S.Audio.Play(Sfx.Move); Go(n); } });
            x.Hit.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) { Bar.SetActive(false); zone = 0; Go(n); } };
            Eve.Set(x.All, x.Hit, L(102), 0);
            Eve.Set(x.All, x.Small, 0, 0);
            Eve.Set(x.All, x.Large, 0, 0);
            x.Small.IsHitTestVisible = false;
            x.Line = Eve.Set(x.All, new Border { Width = 1716 / k, Height = 1, Background = Eve.Thin, IsHitTestVisible = false }, L(102), Shut - 1);
            if (g == null)
            {
                Eve.Set(x.Small, new Grid { Width = 72, Height = 72, Children = { new Rectangle { RadiusX = 18, RadiusY = 18, Stroke = Ui.Solid(85, 255, 255, 255), StrokeThickness = 2.5, StrokeDashArray = new DoubleCollection { 3, 2.4 } }, Ui.Icon(Glyph.Add, 26, Ui.White) } }, L(118), 20);
                x.Name1 = Eve.Set(x.Small, Ui.Text(Lang.T("Add an app"), 29, Eve.Quiet, Ui.Normal), L(230), 38);
            }
            else
            {
                EmulatorDef def;
                List<Game> l = Of(g, out def);
                Eve.Set(x.Small, Tile1(g, 72), L(118), 20);
                x.Name1 = Ui.Text(g.Title, 29, Eve.Bright, Ui.Semi);
                x.Name1.MaxWidth = 390;
                Eve.Set(x.Small, x.Name1, L(230), 36);
                TextBlock info = Ui.Text(Info(g, def, l.Count), 19, Ui.Soft, Ui.Normal);
                int few = Math.Min(6, l.Count);
                info.MaxWidth = Math.Min(700, R(1818 - 56 - (few - 1) * 68) - L(640) - 30);
                Eve.Set(x.Small, info, L(640), 43);
                for (int i = 0; i < few; i++)
                {
                    Card c = Eve.Cover(56, 78, 7);
                    c.ShowGame(l[i], 150, null);
                    Eve.Set(x.Small, c, R(1818 - 56 - (few - 1 - i) * 68), 17);
                }
            }
            shelves.Add(x);
            Stage.Children.Add(x.All);
        }

        static readonly Brush glow = Glow();
        static Brush Glow()
        {
            RadialGradientBrush b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(960, 318), GradientOrigin = new Point(960, 318), RadiusX = 900, RadiusY = 297 };
            b.GradientStops.Add(new GradientStop(Color.FromArgb(92, 128, 136, 152), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(48, 92, 100, 116), 0.45));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(14, 60, 66, 78), 0.8));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 60, 66, 78), 1));
            b.Freeze();
            return b;
        }

        /// <summary>What the open shelf holds, made when it is first opened.</summary>
        void Fill(Shelf x)
        {
            if (x.Made) return;
            x.Made = true;
            Game g = x.App;
            Path light = new Path { Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M60,324 Q960,{0} 1860,324 V0 H60 Z", 324 - 30 / k)), RenderTransform = new ScaleTransform(1 / k, 1), Fill = glow, IsHitTestVisible = false, CacheMode = new BitmapCache() };
            Eve.Set(x.Large, light, 0, 0);
            if (g == null)
            {
                Eve.Set(x.Large, Eve.Bold(Lang.T("Add an app"), 60), L(336), 66);
                TextBlock how = Eve.Set(x.Large, Ui.Text(Lang.T("Pick any program or shortcut, or drop files onto this window."), 20, Eve.Words, Ui.Normal), L(338), 146);
                Eve.Set(x.Large, new Grid { Width = 170, Height = 170, Children = { new Rectangle { RadiusX = 41, RadiusY = 41, Stroke = Ui.Ring, StrokeThickness = 5, StrokeDashArray = new DoubleCollection { 3, 2.4 } }, Ui.Icon(Glyph.Add, 58, Ui.White) } }, L(110), 76);
                x.Open = new Pill(Glyph.Add, Lang.T("Add an app"), () => S.AddProgram(true));
            }
            else
            {
                EmulatorDef def;
                List<Game> l = Of(g, out def);
                Border tile = Tile1(g, 170);
                Eve.Set(x.Large, new Grid { Children = { Eve.Under(), tile, new Border { BorderBrush = Ui.Ring, BorderThickness = new Thickness(5), CornerRadius = new CornerRadius(45), Margin = new Thickness(-5) } } }, L(110), 76);
                double free = Math.Min(640, R(1008 + (4 - Math.Min(4, l.Count)) * 206) - L(336) - 30); // up to the first cover
                TextBlock name = Eve.Bold("", 66);
                Eve.Titled(name, g.Title, l.Count > 0 ? free : 1300, 66, 48, 38);
                name.TextWrapping = TextWrapping.NoWrap;
                Eve.Set(x.Large, name, L(336), 58 + (66 - name.FontSize) * 0.6);
                TextBlock info = Ui.Text(Info(g, def, l.Count), 20, Eve.Words, Ui.Normal);
                info.MaxWidth = l.Count > 0 ? free : 1200;
                Eve.Set(x.Large, info, L(338), 142);
                x.Open = new Pill(Glyph.Play, Lang.T(S.IsRunning(g) ? "Resume" : "Open"), () => S.Launch(g));
                x.Options = new Pill(null, Lang.T("Options"), () => S.GameMenu(g)) { Margin = new Thickness(15, 0, 0, 0) };
                x.Options.Evening();
                x.Options.Hover = () => Mark(2);
                for (int i = 0; i < Math.Min(4, l.Count); i++)
                {
                    int n = i;
                    double left = R(1008 + (4 - Math.Min(4, l.Count) + i) * 206), off = (left + 93) * k - 960;
                    Card c = Eve.Cover(180, 248, 12);
                    c.ShowGame(l[i], 400, null);
                    c.MouseEnter += delegate { if (Shell.MouseMoved) Mark(3 + n); };
                    Ui.OnClick(c, () => { Mark(3 + n); Accept(); });
                    x.Covers.Add(c);
                    Eve.Set(x.Large, c, left, 42 + off * off / 42000 / k);
                }
            }
            x.Open.Evening();
            x.Open.Hover = () => Mark(1);
            Eve.Set(x.Large, x.Options == null ? Ui.Row(x.Open) : Ui.Row(x.Open, x.Options), L(334), 192);
        }

        void Mark(int z) { Bar.SetActive(false); zone = z; Paint(); S.UpdateHints(); }

        void Go(int to)
        {
            if (to == at) return;
            at = to;
            zone = 0;
            Place(true);
            Tell();
            Paint();
        }

        void Place(bool animate)
        {
            // As many before it as fit, and always a little of what comes next.
            int fit = Math.Max(1, (int)((End - Top0 - Wide * k) / (Shut * k)));
            first = Math.Max(0, Math.Min(Math.Max(Math.Min(first, at), at - fit + (at < shelves.Count - 1 ? 1 : 0)), Math.Max(0, shelves.Count - 1 - fit)));
            double y = Top0 - first * Shut * k;
            for (int i = 0; i < shelves.Count; i++)
            {
                Shelf x = shelves[i];
                bool open = i == at;
                if (open) Fill(x);
                double high = open ? Wide : Shut;
                bool seen = i >= first && y + high * k <= End + 4;
                x.Hit.Height = high;
                Canvas.SetTop(x.Line, high - 1);
                x.Line.Opacity = open || i == at - 1 ? 0 : 1;
                x.All.IsHitTestVisible = seen;
                x.Large.IsHitTestVisible = open;
                int ms = animate ? 340 : 1;
                Ui.To(x.Place, TranslateTransform.YProperty, y, ms);
                Ui.To(x.All, OpacityProperty, seen ? 1 : 0, animate ? 240 : 1);
                Ui.To(x.Small, OpacityProperty, open ? 0 : 1, animate ? open ? 120 : 260 : 1);
                Shelf me = x;
                if (open) x.Large.Visibility = Visibility.Visible;
                if (x.Made) Ui.To(x.Large, OpacityProperty, open ? 1 : 0, animate ? open ? 380 : 140 : 1, open && animate ? 60 : 0, () => { if (shelves.IndexOf(me) != at) me.Large.Visibility = Visibility.Hidden; });
                y += high * k;
            }
        }

        double Line1 { get { return Top0 + ((at - first) * Shut + 322) * k; } }

        void Tell()
        {
            if (!S.IsFront(this)) return;
            Game g = Now == null ? null : Now.App;
            S.Focus(g);
            EmulatorDef def;
            Game with = Of(g, out def).FirstOrDefault(x => x.HeroPath != null);
            S.Evening.Show(with != null ? with.HeroPath : g != null && g.HeroPath != null ? g.HeroPath : S.Home.Instead, Vista.Apps, Ray.Shelf(Line1));
        }

        protected override void Paint()
        {
            Shelf x = Now;
            if (x == null || !x.Made) return;
            if (zone >= 3 + x.Covers.Count) zone = 0;
            bool on = !Bar.Active;
            x.Open.First = zone != 2;
            x.Open.HasFocus = on && zone <= 1;
            if (x.Options != null) x.Options.HasFocus = on && zone == 2;
            for (int i = 0; i < x.Covers.Count; i++) x.Covers[i].Focused(on && zone == 3 + i, 1.06);
        }

        protected override void Accept()
        {
            Shelf x = Now;
            if (zone == 2) { x.Options.Click(); return; }
            if (zone > 2) { S.Audio.Play(Sfx.Open); S.Push(new GameScreen(S, x.Covers[zone - 3].Game)); return; }
            S.Audio.Play(Sfx.Open);
            x.Open.Click();
        }

        protected override void Turn(int d) { if (d < 0) { S.Audio.Play(Sfx.Tab); S.Go("Games"); } }

        protected override void Leave()
        {
            if (zone <= 1 || S.LastInput == PadKind.Mouse) { S.GoBack(); return; }
            zone = 0;
            S.Audio.Play(Sfx.Back);
            Paint();
        }

        protected override bool Step(Nav n)
        {
            Shelf x = Now;
            if (n == Nav.Up || n == Nav.Down || n == Nav.First || n == Nav.Last)
            {
                int to = n == Nav.Up ? at - 1 : n == Nav.Down ? at + 1 : n == Nav.First ? 0 : shelves.Count - 1;
                if (to < 0 || to >= shelves.Count || to == at) return false;
                Go(to);
                return true;
            }
            if (x.Options == null) return false;
            int z = Math.Max(1, zone), most = 2 + x.Covers.Count;
            if (n == Nav.Right && z < most) { zone = z + 1; return true; }
            if (n == Nav.Left && z > 1) { zone = z - 1; return true; }
            return false;
        }

        public override void OnNav(Nav n)
        {
            Shelf x = Now;
            Game g = zone > 2 && zone - 3 < x.Covers.Count ? x.Covers[zone - 3].Game : x.App;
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

        public override void Shown() { zone = 0; Tell(); base.Shown(); }

        /// <summary>For the self-test.</summary>
        public int Count { get { return shelves.Count; } }
        public Game Chosen { get { return Now == null ? null : Now.App; } }
        public int Games { get { return Now == null ? 0 : Now.Covers.Count; } }

        public override Hint[] Hints { get { return new[] { new Hint(Nav.Accept, zone > 2 ? Lang.T("Details") : Lang.T("Open")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) }; } }
    }

    // ------------------------------------------------------------ Search

    /// <summary>Search: a field to write in, the letters that can still lead somewhere, and under them the covers of what fits, gliding together as it gets fewer.</summary>
    public class HorizonSearch : EveningPage
    {
        class Tile { public Game Game; public Card Card; public Grid All; public int At; public bool Seen; public TranslateTransform Place = new TranslateTransform(); }
        const int Few = 5, Erase = 26;
        int Many { get { return (int)Sized(13, 9, 6); } } // in a row, by the size chosen in the settings
        double Sized(double a, double b, double c) { return HomeScreen.Sized(S.Settings, a, b, c); }
        string cut;
        const double Left = 102, Top = 318, KeyStep = 48;
        readonly Dictionary<Game, Tile> tiles = new Dictionary<Game, Tile>();
        readonly Canvas wall = new Canvas(), info = new Canvas();
        readonly Border field;
        readonly Border[] keys = new Border[27];
        readonly bool[] lit = new bool[27];
        readonly TextBlock typed = Ui.Text("", 32, Ui.White, Ui.Semi), count = Ui.Text("", 19, Ui.Soft, Ui.Normal), empty = Ui.Text("", 28, Ui.White, Ui.Semi), name = Eve.Bold("", 40), facts = Ui.Text("", 20, Ui.Soft, Ui.Normal);
        readonly Pill play, details;
        List<Game> found = new List<Game>();
        List<string> pool = new List<string>(); // the loose names of all there is to find
        string text = "";
        int at, first, zone, key; // zone 0: the covers, 1: the letters, 2: the field
        bool large, plain, over; // over: the pointer is on the field

        public HorizonSearch(Shell s, string start) : base(s, "Search")
        {
            typed.VerticalAlignment = count.VerticalAlignment = VerticalAlignment.Center;
            typed.Margin = new Thickness(76, -3, 220, 0);
            typed.HorizontalAlignment = HorizontalAlignment.Left;
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.Margin = new Thickness(0, -2, 34, 0);
            TextBlock glass = Ui.Icon(Glyph.Search, 27, Ui.White);
            glass.HorizontalAlignment = HorizontalAlignment.Left;
            glass.VerticalAlignment = VerticalAlignment.Center;
            glass.Margin = new Thickness(32, 0, 0, 0);
            field = new Border { Width = 900, Height = 76, CornerRadius = new CornerRadius(38), BorderThickness = new Thickness(3), Cursor = Cursors.IBeam, Child = new Grid { Children = { glass, typed, count } } };
            Ui.OnClick(field, () => { zone = 2; Bar.SetActive(false); Paint(); Keys(); });
            Ui.OnHover(field, on => { over = on; Paint(); });
            Set(field, 510, 112);

            double x0 = 960 - 27 * KeyStep / 2;
            for (int i = 0; i < 27; i++)
            {
                int n = i;
                TextBlock t = i == Erase ? Ui.Icon(Glyph.Backspace, 21, Ui.White) : Ui.Text(((char)('A' + i)).ToString(), 23, Ui.White, Ui.Semi);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.VerticalAlignment = VerticalAlignment.Center;
                if (i == Erase) Ui.Unmirrored(t);
                keys[i] = new Border { Width = KeyStep, Height = KeyStep, CornerRadius = new CornerRadius(KeyStep / 2), Child = t, Background = Ui.Clear };
                keys[i].MouseEnter += delegate { if (!Shell.MouseMoved || !lit[n]) return; Bar.SetActive(false); zone = 1; key = n; Paint(); S.UpdateHints(); };
                Ui.OnClick(keys[i], () => { if (!lit[n]) return; Bar.SetActive(false); zone = 1; key = n; Press(); });
                Set(keys[i], x0 + (Lang.Rtl ? 26 - i : i) * KeyStep, 212); // the Latin letters go from left to right in Arabic too
            }

            Set(wall, 0, 0);
            Set(new Grid { Width = 1920, Children = { empty } }, 0, 312);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            name.MaxWidth = 1240;
            facts.MaxWidth = 1240;
            Eve.Set(info, name, 102, 890);
            Eve.Set(info, facts, 104, 946);
            Set(info, 0, 0);
            play = new Pill(Glyph.Play, Lang.T("Play"), () => { if (Chosen != null) S.Launch(Chosen); });
            details = new Pill(null, Lang.T("Details"), Open) { Margin = new Thickness(15, 0, 0, 0) };
            play.Evening();
            details.Evening();
            play.First = true;
            Eve.Right(info, Ui.Row(play, details), 102, 902);
            info.Width = 1920;
            Children.Add(Bar);
            text = start ?? "";
            if (S.UsingPad) zone = 1; // a controller finds the letters on the page itself
            Find(false);
        }

        public Game Chosen { get { return at < found.Count ? found[at] : null; } }
        public List<Game> Found { get { return found; } }
        /// <summary>For the self-test: nothing fits, so the latest games are there. Then where the selection is, whether the covers in sight are there, and which letters lead on.</summary>
        public bool Plain { get { return plain; } }
        public int Zone { get { return zone; } }
        public int Shown1 { get { return tiles.Values.Count(t => t.Seen); } }
        public string Letters { get { return new string(Enumerable.Range(0, 26).Where(i => lit[i]).Select(i => (char)('A' + i)).ToArray()); } }

        void Keys() { if (S.IsFront(this) && !(S.Front is TextPrompt)) S.ShowModal(new TextPrompt(S, Lang.T("Search your library"), text, null, t => { if (t == text) return; text = t; Find(true); })); }

        void Press()
        {
            if (!lit[key]) return;
            S.Audio.Play(Sfx.Move);
            text = key == Erase ? text.Substring(0, text.Length - 1) : text + (char)('a' + key);
            Find(true);
        }

        void Find(bool animate)
        {
            string s = text.Trim();
            List<Game> all = S.VisibleGames().ToList();
            pool = all.Select(g => Titles.Key(g.Title)).ToList();
            found = LibraryScreen.Find(all.Where(g => s.Length > 0 || !g.IsApp), s).OrderByDescending(g => s.Length > 0 && g.Title.StartsWith(s, StringComparison.CurrentCultureIgnoreCase)).ThenByDescending(g => g.LastPlayed).ThenBy(g => g.Title).ToList();
            plain = found.Count == 0;
            if (plain) found = all.Where(g => !g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).Take(Many).ToList();
            at = first = 0;

            typed.Inlines.Clear();
            if (text.Length == 0) { typed.Inlines.Add(new Run(Lang.T("Type to search"))); typed.Foreground = Ui.Soft; }
            else
            {
                typed.Foreground = Ui.White;
                if (Lang.Rtl) typed.Inlines.Add(new Run(Lang.Name(text + "|")));
                else { typed.Inlines.Add(new Run(text)); typed.Inlines.Add(new Run("|") { FontWeight = FontWeights.Light, Foreground = Ui.Edge }); }
            }
            count.Text = s.Length == 0 || plain ? Lang.T("Your latest games") : Lang.Games(found.Count);
            empty.Text = plain && s.Length > 0 ? Lang.F("Nothing matches \u201C{0}\u201D.", s) : "";

            // A letter is lit if a game still fits with it.
            string k = Titles.Key(s);
            bool latin = !s.Any(c => c > 0x24F && char.IsLetter(c)) && (s.Length == 0 || k.Length > 0);
            for (int i = 0; i < 26; i++)
            {
                string want = Titles.Key(s + (char)('a' + i));
                lit[i] = latin && want.Length > 0 && pool.Any(p => p.Contains(want));
            }
            lit[Erase] = text.Length > 0;
            if (zone == 1 && !lit[key]) key = Near(key);
            if (zone == 1 && !lit[key]) zone = found.Count > 0 ? 0 : 2;

            Lay(animate);
            Tell();
            Paint();
            S.UpdateHints();
            if (S.IsFront(this)) Picture();
        }

        /// <summary>The lit letter closest to this place.</summary>
        int Near(int n) { return Enumerable.Range(0, 27).Where(i => lit[i]).OrderBy(i => i == Erase ? 99 : Math.Abs(i - n)).DefaultIfEmpty(n).First(); }

        /// <summary>Every cover goes to its place. Those that no longer fit go out.</summary>
        void Lay(bool animate)
        {
            bool big = found.Count <= Few;
            if (big != large || cut != S.Settings.TileSize) { foreach (Tile t in tiles.Values.ToList()) Out(t); large = big; cut = S.Settings.TileSize; }
            int across = large ? Few : Many, rows = large || plain ? 1 : (int)Sized(3, 2, 1), row = at / across;
            double w = large ? Sized(220, 300, 325) : Sized(118, 168, 270), h = w * 1.5, stepX = large ? w + Sized(26, 30, 22) : (1716 - w) / (across - 1), stepY = Sized(187, 286, 440);
            double x0 = large || found.Count < across ? 960 - (found.Count * stepX - stepX + w) / 2 : Left, y0 = Top + (large ? Sized(105, 45, 15) : Sized(0, 0, 60)) + (plain && text.Trim().Length > 0 ? large ? 26 : Sized(90, 90, 60) : 0);
            first = Math.Max(0, Math.Min(row, Math.Max(first, row - rows + 1)));
            Dictionary<Game, int> places = new Dictionary<Game, int>();
            for (int i = Math.Max(0, (first - 1) * across); i < Math.Min(found.Count, (first + rows + 1) * across); i++) places[found[i]] = i;
            foreach (Tile t in tiles.Values.ToList()) if (!places.ContainsKey(t.Game)) Out(t);
            int fresh = 0;
            foreach (KeyValuePair<Game, int> p in places)
            {
                int r = p.Value / across - first;
                bool seen = r >= 0 && r < rows;
                double x = x0 + p.Value % across * stepX, y = y0 + r * stepY;
                Tile t;
                bool isNew = !tiles.TryGetValue(p.Key, out t);
                if (isNew)
                {
                    t = Make(p.Key, w, h);
                    t.Place.X = x;
                    t.Place.Y = animate ? y + 26 : y;
                    t.All.Opacity = 0;
                }
                t.At = p.Value;
                t.All.IsHitTestVisible = t.Seen = seen;
                if (animate)
                {
                    Ui.To(t.Place, TranslateTransform.XProperty, x, 380);
                    Ui.To(t.Place, TranslateTransform.YProperty, y, 380);
                    Ui.To(t.All, OpacityProperty, seen ? 1 : 0, 280, isNew && seen ? 14 * Math.Min(18, fresh++) : 0, null);
                }
                else
                {
                    t.Place.BeginAnimation(TranslateTransform.XProperty, null);
                    t.Place.BeginAnimation(TranslateTransform.YProperty, null);
                    t.All.BeginAnimation(OpacityProperty, null);
                    t.Place.X = x;
                    t.Place.Y = y;
                    t.All.Opacity = seen ? 1 : 0;
                }
            }
        }

        Tile Make(Game g, double w, double h)
        {
            Tile t = new Tile { Game = g, Card = Eve.Cover(w, h, large ? 18 : 12) };
            t.Card.ShowGame(g, w > 200 ? 640 : w < 150 ? 300 : 400, null);
            t.All = new Grid { Width = w, Height = h, Children = { t.Card }, RenderTransform = t.Place };
            t.Card.MouseEnter += delegate { if (Shell.MouseMoved) Pick(t.At); };
            t.Card.MouseUp += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton != MouseButton.Left) Pick(t.At); };
            Ui.OnClick(t.Card, () => { Pick(t.At); Open(); });
            tiles[g] = t;
            wall.Children.Add(t.All);
            return t;
        }

        void Out(Tile t)
        {
            tiles.Remove(t.Game);
            t.All.IsHitTestVisible = false;
            Panel.SetZIndex(t.All, -1);
            Ui.To(t.All, OpacityProperty, 0, 150, 0, () => wall.Children.Remove(t.All));
        }

        /// <summary>What there is to say about the chosen one.</summary>
        void Tell()
        {
            Game g = Chosen;
            info.Visibility = g == null ? Visibility.Hidden : Visibility.Visible;
            if (g == null) return;
            Marked(name, g.Title, plain ? "" : text.Trim());
            facts.Text = (g.TotalSeconds > 0 ? Lang.PlayTime(g.TotalSeconds) + "  \u00B7  " : "") + (g.LastPlayed > 0 ? g.LastPlayedText + "  \u00B7  " : "") + Lang.Maybe(g.Platform == "PC" ? g.Source ?? "PC" : g.Platform);
            play.Caption = Lang.T(g.IsApp ? "Open" : S.IsRunning(g) ? "Resume" : "Play");
            Eve.Fade(info);
        }

        /// <summary>The letters that fit are in the colour of the light.</summary>
        static void Marked(TextBlock t, string title, string s)
        {
            t.Inlines.Clear();
            t.ClearValue(FlowDirectionProperty);
            int i = s.Length == 0 ? -1 : title.IndexOf(s, StringComparison.CurrentCultureIgnoreCase);
            if (i < 0) { t.Inlines.Add(new Run(Lang.Name(title))); return; }
            if (i > 0) t.Inlines.Add(new Run(title.Substring(0, i)));
            t.Inlines.Add(new Run(title.Substring(i, s.Length)) { Foreground = Ui.Edge });
            if (i + s.Length < title.Length) t.Inlines.Add(new Run(title.Substring(i + s.Length)));
            if (Lang.Foreign(title)) t.FlowDirection = FlowDirection.LeftToRight;
        }

        void Pick(int n)
        {
            if (n < 0 || n >= found.Count) return;
            Bar.SetActive(false);
            bool back = zone != 0;
            zone = 0;
            if (n != at) { at = n; Lay(true); Tell(); Picture(); }
            Paint();
            if (back) S.UpdateHints();
        }

        void Picture()
        {
            Game g = Chosen;
            S.Focus(g, true);
            S.Evening.Show(g == null ? S.Home.Instead : Shell.PictureOf(g) ?? S.Home.Instead, Vista.Search);
        }

        protected override void Paint()
        {
            bool here = !Bar.Active;
            field.Background = over || here && zone == 2 ? Ui.PanelStrong : Ui.Panel;
            field.BorderBrush = here && zone == 2 ? Ui.Ring : over ? Ui.Soft : Eve.Thin;
            for (int i = 0; i < 27; i++)
            {
                bool on = here && zone == 1 && i == key;
                keys[i].Background = on ? Ui.Paper : Ui.Clear;
                keys[i].Cursor = lit[i] ? Cursors.Hand : Cursors.Arrow;
                ((TextBlock)keys[i].Child).Foreground = on ? Night : Ui.White;
                keys[i].Child.Opacity = lit[i] ? 1 : 0.22;
            }
            foreach (Tile t in tiles.Values)
            {
                bool on = t.At == at;
                t.Card.Focused(on && here && zone == 0, t.All.Width > 200 ? 1.05 : 1.09);
                Panel.SetZIndex(t.All, on ? 5 : 0);
            }
        }
        static readonly Brush Night = Ui.Solid(255, 18, 20, 25);

        void Open()
        {
            if (Chosen == null) return;
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, Chosen));
        }

        protected override void Accept() { if (zone == 2) Keys(); else if (zone == 1) Press(); else Open(); }

        /// <summary>To the letters, if there are any to choose.</summary>
        bool ToLetters() { key = lit[key] ? key : Near(key); if (!lit[key]) return false; zone = 1; return true; }

        protected override bool Step(Nav n)
        {
            if (zone == 2)
            {
                if (n != Nav.Down) return false;
                if (!ToLetters()) { if (found.Count == 0) return false; zone = 0; }
                return true;
            }
            if (zone == 1)
            {
                if (n == Nav.Up) { zone = 2; return true; }
                if (n == Nav.Down) { if (found.Count == 0) return false; zone = 0; return true; }
                int way = n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0, k = key;
                if (Lang.Rtl) way = -way;
                if (n == Nav.First) { k = -1; way = 1; } else if (n == Nav.Last) { k = 27; way = -1; }
                if (way == 0) return false;
                do k += way; while (k >= 0 && k < 27 && !lit[k]);
                if (k < 0 || k > Erase) return false;
                key = k;
                return true;
            }
            int across = large ? Few : Many, to = at;
            if (n == Nav.Up) { if (at < across) { if (!ToLetters()) zone = 2; return true; } to = at - across; }
            else if (n == Nav.Down) { if (at / across < (found.Count - 1) / across) to = Math.Min(at + across, found.Count - 1); }
            else if (n == Nav.Left) to = at - 1;
            else if (n == Nav.Right) to = at + 1;
            else if (n == Nav.First) to = 0;
            else if (n == Nav.Last) to = found.Count - 1;
            if (to == at || to < 0 || to >= found.Count) return false;
            Pick(to);
            return true;
        }

        public override void OnWheel(int d)
        {
            int across = large ? Few : Many, to = d > 0 ? at - across : Math.Min(at + across, found.Count - 1);
            if (to < 0 || to / across == at / across) return;
            S.Audio.Play(Sfx.Move);
            Pick(to);
        }

        protected override void Leave()
        {
            if (text.Length == 0) { S.GoBack(); return; }
            text = "";
            S.Audio.Play(Sfx.Back);
            Find(true);
        }

        public override void OnNav(Nav n)
        {
            if (n == Nav.Search) Keys();
            else if (n == Nav.Play) { if (Chosen != null) S.Launch(Chosen); }
            else if (n == Nav.Options) { if (Chosen != null) S.GameMenu(Chosen); }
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
            zone = 0;
            Bar.SetActive(false);
            S.Audio.Play(Sfx.Move);
            Find(true);
            return true;
        }

        public override void Shown() { Picture(); base.Shown(); }
        public override void Refresh()
        {
            base.Refresh();
            Game keep = Chosen;
            foreach (Tile t in tiles.Values.ToList()) { wall.Children.Remove(t.All); tiles.Remove(t.Game); } // a cover may be another one now
            Find(false);
            int i = found.IndexOf(keep);
            if (i > 0) { at = i; Lay(false); Tell(); Paint(); if (S.IsFront(this)) Picture(); }
        }

        public override Hint[] Hints
        {
            get
            {
                List<Hint> l = new List<Hint> { new Hint(Nav.Accept, zone == 0 ? Lang.T("Details") : Lang.T("Type")) };
                if (S.UsingPad) l.Insert(0, new Hint(Nav.Play, Lang.T("Play")));
                if (zone == 1) l.Add(new Hint(Nav.Down, Lang.T("Games")));
                l.Add(new Hint(Nav.Options, Lang.T("Options")));
                l.Add(new Hint(Nav.Back, text.Length > 0 ? Lang.T("Clear") : Lang.T("Back")));
                return l.ToArray();
            }
        }
    }

    // ------------------------------------------------------------ One game

    /// <summary>One game's page: its picture over the whole width, and a dark hill with everything about it, the light along its edge.</summary>
    public class HorizonGame : Grid
    {
        readonly Shell S;
        public Game Game { get; private set; }
        readonly Canvas stage = Eve.Stage();
        readonly Eve.Sign sign = new Eve.Sign(600, 214, HorizontalAlignment.Center, 1100, 92, 76, 60);
        readonly DayClock clock;
        readonly TextBlock about = Eve.Para(20, 30, 960, 2), wonWord = Ui.Text("", 15, Ui.Soft, Ui.Normal), wonCount = Ui.Text("", 21, Ui.White, Ui.Semi);
        readonly Pill back, play, close, heart, trophy, more;
        readonly List<Pill> buttons;
        readonly StatsRow stats;
        readonly Path part = new Path { StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Stroke = Ui.Edge };
        readonly StackPanel won;
        int index, ticket;

        public HorizonGame(Shell s, Game g)
        {
            S = s;
            Game = g;
            Children.Add(stage);
            back = new Pill(Glyph.Back, null, () => S.GoBack());
            back.Evening();
            TextBlock word = Ui.Text(Lang.T("Back"), 20, Ui.White, Ui.Semi);
            word.Margin = new Thickness(14, -2, 10, 0);
            StackPanel home = Ui.Row(back, word);
            home.Background = Ui.Clear;
            home.Cursor = Cursors.Hand;
            Ui.OnClick(home, () => S.GoBack());
            back.IsHitTestVisible = false; // the button and its word are one
            Ui.OnHover(home, on => back.Over = on);
            Children.Add(Ui.At(home, HorizontalAlignment.Left, VerticalAlignment.Top, 28, 20, 0, 0));
            clock = new DayClock(S, 20, Ui.Normal, 14);
            Children.Add(Ui.At(clock, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 24, 19, 0));

            sign.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = 0.6, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };
            Eve.Set(stage, sign, 410, 590);

            play = new Pill(Glyph.Play, Lang.T("Play"), () => S.Launch(Game));
            close = new Pill(Glyph.Close, null, () => S.AskCloseGame());
            heart = new Pill(Glyph.Heart, null, () => S.ToggleFavorite(Game));
            trophy = new Pill(null, null, () => S.OpenAchievements(Game)) { Art = Cup.Draw(26, Ui.White), Visibility = Visibility.Collapsed };
            more = new Pill(Glyph.More, null, () => S.GameMenu(Game));
            buttons = new List<Pill> { play, close, heart, trophy, more };
            foreach (Pill p in buttons)
            {
                Pill me = p;
                p.Evening(68, 25, p == play ? 61 : 0);
                p.Margin = new Thickness(8, 0, 8, 0);
                p.Hover = () => Mark(Visible().IndexOf(me));
            }
            StackPanel r = Ui.Row(buttons.ToArray());
            r.HorizontalAlignment = HorizontalAlignment.Center;
            Eve.Set(stage, new Grid { Width = 1920, Children = { r } }, 0, 838);

            about.TextAlignment = TextAlignment.Center;
            Eve.Set(stage, about, 480, 932);
            stats = new StatsRow(s) { NoCount = true, Brief = true, Found = yes => { trophy.Visibility = yes ? Visibility.Visible : Visibility.Collapsed; Mark(index); } };
            Eve.Set(stage, new Viewbox { Child = stats, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 356 }, 102, 890);

            StackPanel words = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            wonCount.Margin = new Thickness(0, 6, 0, 0);
            Ui.Unmirrored(wonCount);
            words.Children.Add(wonWord);
            words.Children.Add(wonCount);
            won = Ui.Row(new Grid { Width = 66, Height = 66, Children = { new Ellipse { Margin = new Thickness(2.5), Stroke = Ui.Line, StrokeThickness = 5 }, part } }, words);
            won.Background = Ui.Clear;
            won.Cursor = Cursors.Hand;
            won.Visibility = Visibility.Collapsed;
            Ui.OnClick(won, () => S.OpenAchievements(Game));
            Ui.OnHover(won, on => wonWord.Foreground = on ? Eve.Hot : Ui.Soft);
            Eve.Right(stage, won, 102, 884);
            Show();
            Mark(0);
        }

        List<Pill> Visible() { return buttons.Where(b => b.Visibility == Visibility.Visible).ToList(); }

        public void Tick() { clock.Tick(); }

        public void Show()
        {
            Game g = Game;
            int mine = ++ticket;
            bool running = S.IsRunning(g);
            sign.Show(g, g.Title);
            about.Text = Lang.Name(g.Description ?? "");
            if (Lang.Foreign(about.Text)) about.FlowDirection = FlowDirection.LeftToRight; else about.ClearValue(FlowDirectionProperty);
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
            wonWord.Text = Lang.T(Game.Platform == "PlayStation 3" ? "Trophies" : "Achievements").ToUpperInvariant();
            wonCount.Text = a.Done + " / " + a.All.Count;
            double t = Math.Min(0.9999, (double)a.Done / a.All.Count) * 2 * Math.PI, r = 28;
            part.Visibility = a.Done > 0 ? Visibility.Visible : Visibility.Hidden;
            PathFigure f = new PathFigure { StartPoint = new Point(33, 5) };
            f.Segments.Add(new ArcSegment(new Point(33 + r * Math.Sin(t), 33 - r * Math.Cos(t)), new Size(r, r), 0, t > Math.PI, SweepDirection.Clockwise, true));
            part.Data = new PathGeometry { Figures = { f } };
        }

        void Mark(int i)
        {
            List<Pill> v = Visible();
            index = Math.Max(0, Math.Min(i, v.Count - 1));
            foreach (Pill p in buttons) { p.HasFocus = v[index] == p; p.First = p == play && v[index] == play; }
        }

        public void OnNav(Nav n)
        {
            List<Pill> v = Visible();
            if (n == Nav.Accept) { v[index].Click(); return; }
            int to = index + (n == Nav.Left ? -1 : n == Nav.Right ? 1 : 0);
            if (to < 0 || to >= v.Count || to == index) return;
            S.Audio.Play(Sfx.Move);
            Mark(to);
        }
    }

    // ------------------------------------------------------------ Settings

    /// <summary>The settings in the Horizon theme: the parts turn past on a great dial of light, and what the chosen one holds is beside it.</summary>
    public partial class SettingsScreen
    {
        class Mark1 { public Grid All; public TextBlock Icon, Name1; public Ellipse Dot; public ScaleTransform Size = new ScaleTransform(0.6, 0.6); public TranslateTransform Place = new TranslateTransform(); public int At = 99; }
        class Bar1 { public Border All; public FrameworkElement Value; }
        bool dusk;
        Canvas duskStage, duskRows;
        readonly List<Mark1> marks = new List<Mark1>();
        readonly List<Bar1> bars1 = new List<Bar1>();

        void LayDusk()
        {
            Background = Ui.Clear;
            duskStage = Eve.Stage();
            Children.Add(duskStage);
            Eve.Set(duskStage, Eve.Bold(Lang.T("Settings"), 56), 102, 40);
            skyClock = new DayClock(S, 20, Ui.Normal, 14);
            Children.Add(Ui.At(skyClock, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 24, 19, 0));
            marks.Clear();
            for (int i = 0; i < pages.Count; i++)
            {
                int n = i;
                Mark1 m = new Mark1 { Icon = Ui.Icon(Signs[Array.IndexOf(Signs, pages[i].Key) + 1], 34, Eve.Quiet), Name1 = Ui.Text(Lang.T(pages[i].Key), 40, Eve.Quiet, Ui.Normal), Dot = new Ellipse { Width = 8, Height = 8, Fill = Ui.Edge } };
                m.Name1.Margin = new Thickness(26, -4, 0, 0);
                StackPanel p = Ui.Row(m.Icon, m.Name1);
                p.Background = Ui.Clear;
                p.HorizontalAlignment = HorizontalAlignment.Right;
                p.RenderTransformOrigin = new Point(1, 0.5);
                p.RenderTransform = m.Size;
                p.Cursor = Cursors.Hand;
                Ui.OnClick(p, () => { row = -1; S.Audio.Play(Sfx.Tab); Open(n); S.UpdateHints(); });
                Ui.OnHover(p, on => m.Name1.Foreground = m.Icon.Foreground = on || m.At == 0 ? (Brush)Ui.White : Eve.Quiet);
                m.All = new Grid { Width = 520, Height = 60, RenderTransform = m.Place };
                m.All.Children.Add(p);
                Canvas.SetLeft(m.All, -554);
                Canvas.SetTop(m.All, -30);
                m.Dot.RenderTransform = m.Place;
                Canvas.SetLeft(m.Dot, -4);
                Canvas.SetTop(m.Dot, -4);
                duskStage.Children.Add(m.Dot);
                duskStage.Children.Add(m.All);
                marks.Add(m);
            }
            Eve.Set(duskStage, new SunDot(9), 500, 580);
            duskRows = Eve.Set(duskStage, new Canvas(), 0, 0);
        }

        /// <summary>The dial turns the short way.</summary>
        void TurnDial()
        {
            int n = marks.Count;
            for (int i = 0; i < n; i++)
            {
                int k = ((i - page) % n + n) % n;
                if (k > n / 2) k -= n;
                Mark1 m = marks[i];
                bool on = k == 0, jump = m.At == 99 || Math.Abs(k - m.At) > n / 2;
                double a = k * 8.6 * Math.PI / 180, x = -300 + 800 * Math.Cos(a), y = 580 + 800 * Math.Sin(a), seen = on ? 1 : Math.Abs(k) > 3 ? 0 : Math.Min(1, 1.15 - Math.Abs(k) * 0.17);
                int ms = jump ? 1 : 420;
                if (jump && m.At != 99) { m.All.BeginAnimation(OpacityProperty, null); m.All.Opacity = 0; }
                m.At = k;
                Ui.To(m.Place, TranslateTransform.XProperty, x, ms);
                Ui.To(m.Place, TranslateTransform.YProperty, y, ms);
                Ui.To(m.Size, ScaleTransform.ScaleXProperty, on ? 1 : 0.62, ms);
                Ui.To(m.Size, ScaleTransform.ScaleYProperty, on ? 1 : 0.62, ms);
                Ui.To(m.All, OpacityProperty, seen, jump ? 420 : 300);
                Ui.To(m.Dot, OpacityProperty, on ? 0 : seen, 300);
                m.All.IsHitTestVisible = seen > 0;
                m.Name1.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
                m.Name1.Foreground = m.Icon.Foreground = on ? Ui.White : Eve.Quiet;
            }
        }

        void OpenDusk()
        {
            TurnDial();
            duskRows.Children.Clear();
            bars1.Clear();
            fresh.Clear();
            double pitch = pages[page].Value.Count > 6 ? 118 : 130; // seven end above the hints
            for (int i = 0; i < pages[page].Value.Count; i++)
            {
                int k = i;
                Setting s = pages[page].Value[i];
                FrameworkElement value = HolderDusk(s, k);
                value.HorizontalAlignment = HorizontalAlignment.Right;
                value.VerticalAlignment = VerticalAlignment.Center;
                value.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Width = 1178 - 76 - Math.Max(s.Turns && s.Dots == null ? 250 : 0, value.DesiredSize.Width) - 30, Margin = new Thickness(0, 0, 0, 3) };
                text.Children.Add(Ui.Text(s.Name, 27, Eve.Bright, Ui.Semi));
                if (s.About != null)
                {
                    TextBlock a = Ui.Text(s.About, 19, Ui.Soft, Ui.Normal);
                    a.TextWrapping = TextWrapping.Wrap;
                    a.MaxHeight = 48;
                    a.Margin = new Thickness(0, 5, 0, 0);
                    text.Children.Add(a);
                }
                Border b = new Border { Width = 1178, Height = pitch - 8, Padding = new Thickness(36, 0, 36, 0), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(26), Background = Ui.Clear, Cursor = Cursors.Hand, Child = new Grid { Children = { text, value } } };
                b.MouseEnter += delegate { if (Shell.MouseMoved) Take(k); };
                Ui.OnClick(b, () => { Take(k); Change(0); });
                Eve.Set(duskRows, b, 640, 176 + i * pitch);
                if (i < pages[page].Value.Count - 1) Eve.Set(duskRows, new Border { Width = 1102, Height = 1, Background = Eve.Thin, Opacity = 0.7 }, 678, 176 + (i + 1) * pitch - 4);
                bars1.Add(new Bar1 { All = b, Value = value });
            }
            if (pages[page].Key == "Controls") Eve.Set(duskRows, new ControlsTable(S.LastInput) { LayoutTransform = new ScaleTransform(0.88, 0.88) }, 662, 432);
            row = Math.Min(row, bars1.Count - 1);
            Eve.Fade(duskRows);
            Refresh();
            Paint();
        }

        FrameworkElement HolderDusk(Setting s, int k)
        {
            if (s.Is != null)
            {
                Border knob = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(5, 0, 5, 0) };
                Border b = new Border { Width = 70, Height = 38, CornerRadius = new CornerRadius(19), Child = knob };
                Brush off = Ui.Solid(46, 255, 255, 255);
                fresh.Add(() => { bool on = s.Is(); b.Background = on ? Ui.Paper : off; knob.Background = on ? (Brush)Ui.Dark : Ui.Paper; knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; });
                return b;
            }
            if (s.Dots == null) return Holder(s, k);
            StackPanel p = Ui.Row();
            List<Ellipse> rims = new List<Ellipse>();
            int lit = -1; // under the pointer
            Action paint = () => { for (int i = 0; i < rims.Count; i++) rims[i].Stroke = i == s.Dot() ? Ui.Paper : i == lit ? Ui.Soft : Ui.Clear; };
            for (int i = 0; i < s.Dots.Length; i++)
            {
                int n = i;
                Color c = Theme.SunOf(Theme.Colours[i].Name);
                Ellipse rim = new Ellipse { Width = 44, Height = 44, StrokeThickness = 3, Fill = Ui.Clear };
                Grid dot = new Grid { Cursor = Cursors.Hand, Children = { rim, new Ellipse { Width = 30, Height = 30, Fill = Ui.Solid(255, c.R, c.G, c.B) } } };
                dot.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Take(k); s.ToDot(n); Changed(Sfx.Select); };
                Ui.OnHover(dot, on => { lit = on ? n : lit == n ? -1 : lit; paint(); });
                rims.Add(rim);
                p.Children.Add(dot);
            }
            fresh.Add(paint);
            return p;
        }

        static readonly Brush duskOn = Ui.Solid(31, 255, 255, 255), duskEdge = Ui.Solid(208, 255, 255, 255);

        void PaintDusk()
        {
            for (int i = 0; i < bars1.Count; i++)
            {
                bars1[i].All.Background = i == row ? duskOn : Ui.Clear;
                bars1[i].All.BorderBrush = i == row ? duskEdge : Ui.Clear;
            }
            foreach (Action a in fresh) a();
        }

        void PartDusk(int d)
        {
            S.Audio.Play(Sfx.Tab);
            row = Math.Min(row, 0);
            Open((page + d + pages.Count) % pages.Count);
            S.UpdateHints();
        }

        void WheelDusk(int d)
        {
            if (row >= 0 && pages[page].Value[row].Set != null) { Change(d); return; }
            row = -1;
            PartDusk(-d);
        }

        void NavDusk(Nav n)
        {
            if (n == Nav.PrevTab || n == Nav.NextTab) { PartDusk(n == Nav.PrevTab ? -1 : 1); return; }
            if (row < 0)
            {
                if (n == Nav.Back) S.GoBack();
                else if (n == Nav.Up || n == Nav.Down) PartDusk(n == Nav.Up ? -1 : 1);
                else if (n == Nav.Right || n == Nav.Accept) { row = 0; S.Audio.Play(Sfx.Move); Paint(); S.UpdateHints(); }
                return;
            }
            Setting s = pages[page].Value[row];
            bool turns = s.Set != null;
            if (n == Nav.Back && S.LastInput == PadKind.Mouse) S.GoBack();
            else if (n == Nav.Back || (n == Nav.Left && !turns)) { row = -1; S.Audio.Play(Sfx.Back); Paint(); S.UpdateHints(); }
            else if (n == Nav.Left) Change(-1);
            else if (n == Nav.Right) { if (turns) Change(1); }
            else if (n == Nav.Accept) Change(0);
            else if (n == Nav.Up || n == Nav.Down || n == Nav.First || n == Nav.Last)
            {
                int to = n == Nav.First ? 0 : n == Nav.Last ? bars1.Count - 1 : Math.Max(0, Math.Min(bars1.Count - 1, row + (n == Nav.Up ? -1 : 1)));
                if (to != row) { row = to; S.Audio.Play(Sfx.Move); Paint(); }
            }
        }

        Hint[] HintsDusk() { return new[] { new Hint(Nav.Accept, row < 0 ? Lang.T("Select") : Lang.T("Change")), new Hint(Nav.NextTab, Lang.T("Next part")), new Hint(Nav.Back, Lang.T("Back")) }; }
    }
}
