using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The Tiles theme: everything is a tile, and behind them lies the picture of the chosen game, far out of focus.
// The sharp picture in the large tile of the games, and the one on a game's own page, are painted by Evening, so a video can play there.
namespace GVault
{
    /// <summary>What the tiles are made of. Those with the chosen colour in them follow it.</summary>
    static class Tints
    {
        public static readonly Brush Dark = Ui.Solid(168, 11, 17, 19), Rim = Down(38, 8), Light = Ui.Solid(22, 255, 255, 255), Track = Ui.Solid(30, 255, 255, 255);
        /// <summary>For words at the bottom of a picture.</summary>
        public static readonly Brush Shade = Fall(0.4, 220), Deep = Fall(0.3, 240);
        public static readonly LinearGradientBrush Tint = new LinearGradientBrush(Color.FromArgb(235, 30, 116, 110), Color.FromArgb(235, 16, 66, 68), new Point(0, 0), new Point(1, 1));
        public static readonly SolidColorBrush Words = new SolidColorBrush(Color.FromRgb(186, 228, 221)), Quiet = new SolidColorBrush(Color.FromRgb(70, 140, 134)), Glow = new SolidColorBrush(Color.FromArgb(52, 126, 226, 212));

        static Brush Down(byte top, byte bottom)
        {
            LinearGradientBrush b = new LinearGradientBrush(Color.FromArgb(top, 255, 255, 255), Color.FromArgb(bottom, 255, 255, 255), 90);
            b.Freeze();
            return b;
        }

        static Brush Fall(double from, byte strong)
        {
            GradientStopCollection g = new GradientStopCollection();
            for (int i = 0; i <= 8; i++) { double t = i / 8.0; g.Add(new GradientStop(Color.FromArgb((byte)(strong * t * t * (3 - 2 * t)), 4, 8, 10), from + (1 - from) * t)); }
            LinearGradientBrush b = new LinearGradientBrush(g, new Point(0, 0), new Point(0, 1));
            b.Freeze();
            return b;
        }

        /// <summary>From one side to the other: dark, for the words of the large tile.</summary>
        public static readonly Brush Side = Across();
        static Brush Across()
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            double[] at = { 0, 0.16, 0.32, 0.42, 0.52, 0.62 };
            byte[] a = { 225, 195, 150, 92, 30, 0 };
            for (int i = 0; i < at.Length; i++) b.GradientStops.Add(new GradientStop(Color.FromArgb(a[i], 6, 16, 18), at[i]));
            b.Freeze();
            return b;
        }

        public static void Dye(Color c)
        {
            double low = 0.55 * Math.Min(c.R, Math.Min(c.G, c.B));
            Func<double, Color> at = k => Color.FromArgb(235, (byte)((c.R - low) * k), (byte)((c.G - low) * k), (byte)((c.B - low) * k));
            Tint.GradientStops[0].Color = at(0.72);
            Tint.GradientStops[1].Color = at(0.41);
            Words.Color = Color.FromRgb((byte)(c.R * 0.45 + 125), (byte)(c.G * 0.45 + 125), (byte)(c.B * 0.45 + 125));
            Quiet.Color = Color.FromRgb((byte)(c.R * 0.6), (byte)(c.G * 0.6), (byte)(c.B * 0.6));
            Glow.Color = Ui.Fade(c, 52);
        }
    }

    /// <summary>The picture of the chosen game over the whole window, far out of focus and dark enough for words. One goes over softly into the next.</summary>
    class Mist : Grid
    {
        const int Part = 10; // one dot of it is so many of the page
        readonly Image[] two = { new Image { Stretch = Stretch.Fill, Opacity = 0 }, new Image { Stretch = Stretch.Fill, Opacity = 0 } };
        readonly Dictionary<string, BitmapSource> made = new Dictionary<string, BitmapSource>();
        int front, ticket;
        public string Path { get; private set; }

        public Mist()
        {
            Visibility = Visibility.Collapsed;
            Background = Ui.Solid(255, 10, 13, 15);
            foreach (Image i in two) { RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.Linear); Children.Add(i); }
        }

        public void Forget() { ticket++; Path = null; made.Clear(); foreach (Image i in two) { i.BeginAnimation(OpacityProperty, null); i.Opacity = 0; i.Source = null; } }

        public void Show(string path, double wide, double high, bool slowly)
        {
            if (path == Path || path == null) return; // without a picture the last one stays: it is only a colour
            Path = path;
            int mine = ++ticket;
            BitmapSource b;
            if (made.TryGetValue(path, out b)) { Go(b, slowly); return; }
            Ui.After(90, () =>
            {
                if (mine != ticket) return; // hurrying past
                Net.Later("The picture behind the tiles", () => Paint(path, (int)(wide / Part), (int)(high / Part)), p =>
                {
                    if (p == null || mine != ticket) return;
                    if (made.Count > 40) made.Clear(); // 80 KB each
                    made[path] = p;
                    Go(p, slowly);
                });
            });
        }

        void Go(BitmapSource b, bool slowly)
        {
            Image old = two[front];
            front = 1 - front;
            int mine = front;
            Image now = two[front];
            now.BeginAnimation(OpacityProperty, null);
            now.Opacity = 0;
            now.Source = b;
            SetZIndex(now, 1);
            SetZIndex(old, 0);
            Ui.To(now, OpacityProperty, 1, slowly ? 800 : 250, 0, () => { if (front != mine) return; old.BeginAnimation(OpacityProperty, null); old.Opacity = 0; old.Source = null; });
        }

        static BitmapSource Paint(string path, int w, int h)
        {
            BitmapSource b;
            using (FileStream m = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                BitmapFrame f = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                double k = Math.Max((double)w / f.PixelWidth, (double)h / f.PixelHeight);
                int fw = Math.Max(w, (int)Math.Ceiling(f.PixelWidth * k)), fh = Math.Max(h, (int)Math.Ceiling(f.PixelHeight * k));
                m.Position = 0;
                BitmapImage i = new BitmapImage();
                i.BeginInit();
                i.CacheOption = BitmapCacheOption.OnLoad;
                i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                i.DecodePixelWidth = fw;
                i.DecodePixelHeight = fh;
                i.StreamSource = m;
                i.EndInit();
                b = new FormatConvertedBitmap(new CroppedBitmap(i, new Int32Rect((fw - w) / 2, (int)((fh - h) * 0.4), w, h)), PixelFormats.Bgr32, null, 0);
            }
            byte[] a = new byte[w * h * 4];
            b.CopyPixels(a, w * 4, 0);
            Vista.Blur(a, w, h, 9); // no shapes any more, only the colours
            double[] veil = { 12, 10, 7 }, dark = { 11, 9, 6 }; // blue, green, red
            for (int y = 0; y < h; y++)
            {
                double v = (y + 0.5) / h, s = (v < 0.22 ? 120 - 100 * v / 0.22 : v < 0.6 ? 20 : 20 + 170 * (v - 0.6) / 0.4) / 255;
                for (int x = 0; x < w; x++)
                    for (int c = 0; c < 3; c++)
                    {
                        int o = (y * w + x) * 4 + c;
                        double z = a[o] * (1 - 112 / 255.0) + veil[c] * 112 / 255.0;
                        a[o] = (byte)(z * (1 - s) + dark[c] * s + 0.5);
                    }
            }
            BitmapSource r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, a, w * 4);
            r.Freeze();
            return r;
        }
    }

    /// <summary>One tile: dark glass, a tint of the chosen colour, or a picture. The chosen one has a frame round it, a little away from it.</summary>
    public class Pane : Grid
    {
        public enum Kind { Dark, Tint, Window } // Window: nothing of its own, the picture behind it is painted by Evening
        readonly Border fill = new Border(), art = new Border { Opacity = 0 }, shade = new Border { Visibility = Visibility.Collapsed }, light = new Border { Background = Tints.Light, Opacity = 0, IsHitTestVisible = false }, ring;
        readonly StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
        readonly TextBlock name = Eve.Bold("", 20), under = Ui.Text("", 16, Ui.Soft, Ui.Normal);
        public readonly Grid In = new Grid();
        readonly double radius;
        readonly Kind kind;
        int ticket;
        bool on, open, over;
        /// <summary>Whose tile it is.</summary>
        public Game Game;
        public Rect Where;
        public Action Run;
        /// <summary>Another thing of its own the page may put here.</summary>
        public int Number;

        public Pane(double wide, double high, double radius = 24, Kind kind = Kind.Dark)
        {
            this.radius = radius;
            this.kind = kind;
            Width = wide;
            Height = high;
            CornerRadius r = new CornerRadius(radius);
            fill.CornerRadius = art.CornerRadius = shade.CornerRadius = light.CornerRadius = r;
            fill.BorderThickness = new Thickness(kind == Kind.Window ? 0 : 1.2);
            fill.BorderBrush = Tints.Rim;
            fill.Background = kind == Kind.Dark ? Tints.Dark : kind == Kind.Tint ? Tints.Tint : Ui.Clear;
            shade.Background = Tints.Shade;
            Ui.Unmirrored(art);
            ring = new Border { CornerRadius = new CornerRadius(radius + 6), BorderThickness = new Thickness(4), BorderBrush = Ui.Ring, Margin = new Thickness(-6), Opacity = 0, IsHitTestVisible = false };
            name.HorizontalAlignment = under.HorizontalAlignment = HorizontalAlignment.Left;
            under.Margin = new Thickness(0, 5, 0, 0);
            words.Margin = new Thickness(22, 0, 16, 17);
            words.Children.Add(name);
            words.Children.Add(under);
            words.Visibility = under.Visibility = Visibility.Collapsed;
            foreach (UIElement e in new UIElement[] { fill, art, shade, words, In, light, ring }) Children.Add(e);
        }

        /// <summary>Its frame reaches out of it, whatever its size.</summary>
        protected override Geometry GetLayoutClip(Size room) { return null; }

        public bool On { get { return on; } set { if (value == on) return; on = value; if (key != null) { fill.Background = on ? Ui.Ring : Tints.Dark; key.Foreground = on ? Ui.Dark : Ui.White; } Ui.To(ring, OpacityProperty, on ? 1 : 0, 150); Panel.SetZIndex(this, on ? 5 : 0); } }

        /// <summary>The open one of several: light, with dark words.</summary>
        public bool Open { get { return open; } set { open = value; fill.Background = open ? Ui.White : own ?? (kind == Kind.Tint ? Tints.Tint : Tints.Dark); Lit(); } }

        internal bool Over { set { over = value; Lit(); } }
        void Lit() { Ui.To(light, OpacityProperty, over && !open ? 1 : 0, 130); }

        /// <summary>Words at its bottom: a name, and under it a line that says more.</summary>
        public Pane Say(string text, string more, double size = 20)
        {
            name.Text = Lang.Name(text ?? "");
            name.FontSize = size;
            under.Text = more ?? "";
            words.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            under.Visibility = string.IsNullOrEmpty(more) ? Visibility.Collapsed : Visibility.Visible;
            return this;
        }

        /// <summary>How the words stand when they are longer.</summary>
        public Pane Lines(int most, double line)
        {
            name.TextWrapping = TextWrapping.Wrap;
            name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            name.LineHeight = line;
            name.MaxHeight = most * line + 3;
            return this;
        }

        /// <summary>Where the words stand, and how much is kept free beside them.</summary>
        public Pane Inset(double side, double low, double free) { words.Margin = new Thickness(side, 0, free, low); return this; }

        /// <summary>Another ground than the usual one.</summary>
        public void Fill(Brush b) { fill.Background = own = b; }
        Brush own;

        /// <summary>A key: in the chosen colour, without a frame, while it is the chosen one.</summary>
        public void Key(TextBlock t) { key = t; ring.Visibility = Visibility.Collapsed; }
        TextBlock key;

        /// <summary>Without its picture, until there is another.</summary>
        public void Bare() { ticket++; art.BeginAnimation(OpacityProperty, null); art.Opacity = 0; art.Background = null; art.Child = null; shade.Visibility = Visibility.Collapsed; }

        /// <summary>The first of these pictures from the web that can be had.</summary>
        public Pane Web(string[] urls, string plain, bool top)
        {
            string[] l = urls.Where(x => x != null).ToArray();
            string have = l.Length == 0 ? null : Net.Kept(l[0]);
            if (have != null) { Paint(have, plain, top); return this; }
            int mine = ++ticket;
            Net.Later("Offer picture", () =>
            {
                foreach (string x in l) try { string f = Net.Picture(x); if (f != null) return f; } catch (System.Net.WebException) { }
                return "";
            }, f => { if (mine == ticket) Paint(string.IsNullOrEmpty(f) ? null : f, plain, top); });
            return this;
        }

        public Pane Deep() { shade.Background = Tints.Deep; return this; }

        /// <summary>A game: its cover on a tall tile, its wide picture on others, with its name.</summary>
        public Pane Show(Game g, string more = null, double size = 20, bool always = false)
        {
            Game = g;
            bool tall = Height > Width * 1.1;
            string path = tall ? g.CoverPath ?? g.HeroPath : Shell.PictureOf(g) ?? g.CoverPath;
            bool drawn = path == null || path.EndsWith("_icon.png");
            Say(!tall || drawn || always ? g.Title : null, more, size);
            Paint(path, g.Title, tall && path == g.CoverPath);
            return this;
        }

        /// <summary>A picture from this PC, cut to the tile where most is going on in it.</summary>
        /// <param name="top">Keeps the top, where the title of a cover is.</param>
        public void Paint(string path, string plain, bool top = false)
        {
            int mine = ++ticket;
            bool now = true, got = false;
            art.Child = null;
            if (path == null) { art.Background = Card.Plain(plain); art.BeginAnimation(OpacityProperty, null); art.Opacity = 1; shade.Visibility = Visibility.Visible; return; }
            if (path.EndsWith("_icon.png"))
            {
                art.BeginAnimation(OpacityProperty, null);
                art.Background = null;
                art.Opacity = 1;
                shade.Visibility = Visibility.Collapsed;
                Images.Load(path, 256, b =>
                {
                    if (b == null || mine != ticket) return;
                    double z = Math.Min(Width, Height) * 0.46;
                    Image i = new Image { Source = b, Width = z, Height = z, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 0, Height * 0.1) };
                    RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                    art.Child = i;
                });
                return;
            }
            Cut(path, Width, Height, top, () => mine == ticket, b =>
            {
                got = true;
                shade.Visibility = Visibility.Visible;
                art.Background = b ?? Card.Plain(plain);
                art.BeginAnimation(OpacityProperty, null);
                if (now) art.Opacity = 1; else { art.Opacity = 0; Ui.To(art, OpacityProperty, 1, 260); }
            });
            now = false;
            if (!got) { art.BeginAnimation(OpacityProperty, null); art.Opacity = 0; } // never the picture of another beside this name
        }

        static readonly Dictionary<string, double[]> known = new Dictionary<string, double[]>();

        /// <summary>The part of a picture that fits a tile, as a brush. Called at once if everything is there already.</summary>
        public static void Cut(string path, double w, double h, bool top, Func<bool> wanted, Action<Brush> done)
        {
            double[] look;
            if (!known.TryGetValue(path, out look))
            {
                Net.Later("Looking at a picture", () => new[] { Looks.Liveliest(path), Looks.Shape(path) }, r =>
                {
                    known[path] = r ?? new[] { 0.5, 16 / 9.0 };
                    if (wanted()) Cut(path, w, h, top, wanted, done);
                });
                return;
            }
            double shape = look[1], want = w / h, k = Math.Max(1, BigPicture.ScreenHeight / 1080.0);
            int wide = (int)Math.Ceiling(Math.Max(w, h * shape) * k / 40) * 40;
            Images.Load(path, wide, b =>
            {
                if (!wanted()) return;
                if (b == null) { done(null); return; }
                double s = (double)b.PixelWidth / b.PixelHeight, px = Math.Min(1, want / s), py = Math.Min(1, s / want);
                Rect part = new Rect(Math.Max(0, Math.Min(1 - px, look[0] - px / 2)), (1 - py) * (top ? 0 : 0.28), px, py);
                ImageBrush i = new ImageBrush(b) { Viewbox = part, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                i.Freeze();
                done(i);
            });
        }

        /// <summary>Words or anything else at a place on it.</summary>
        public T Put<T>(T e, double x, double y) where T : FrameworkElement { In.Children.Add(Ui.At(e, HorizontalAlignment.Left, VerticalAlignment.Top, x, y, 0, 0)); return e; }
        public T Low<T>(T e, double x, double bottom) where T : FrameworkElement { In.Children.Add(Ui.At(e, HorizontalAlignment.Left, VerticalAlignment.Bottom, x, 0, 0, bottom)); return e; }
    }

    /// <summary>The tiles of a page. The keys go to the nearest one in that direction, whatever the sizes are.</summary>
    public class Board : Canvas
    {
        public const double X0 = 64, Y0 = 112, Across = 1792, Down = 884, Gap = 14;
        public readonly List<Pane> Spots = new List<Pane>();
        public Pane Now { get; private set; }
        /// <summary>Another tile is the chosen one: by the keys, or (true) by the pointer.</summary>
        public Action<bool> Moved;

        public Board()
        {
            Width = 1920;
            Height = 1080;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public T Put<T>(T e, double x, double y) where T : FrameworkElement
        {
            SetLeft(e, x);
            SetTop(e, y);
            Pane p = e as Pane;
            if (p != null) p.Where = new Rect(x, y, p.Width, p.Height);
            Children.Add(e);
            return e;
        }

        /// <summary>One that can be chosen.</summary>
        public Pane Spot(Pane p, double x, double y, Action run)
        {
            Put(p, x, y);
            bool again = p.Run != null; // it was here before: it has its handlers
            p.Run = run;
            if (again) { Spots.Add(p); return p; }
            p.Cursor = Cursors.Hand;
            p.Background = Ui.Clear;
            Spots.Add(p);
            p.MouseEnter += delegate { if (Shell.MouseMoved) Point(p); };
            Ui.OnHover(p, on => p.Over = on);
            Ui.OnClick(p, () => { Point(p); p.Run(); });
            return p;
        }

        void Point(Pane p) { if (p == Now && Moved == null) return; Now = p; if (Moved != null) Moved(true); }

        public void Clear() { Children.Clear(); Spots.Clear(); Now = null; }
        public void Remove(Pane p) { Children.Remove(p); Spots.Remove(p); if (Now == p) Now = null; }
        public void Choose(Pane p) { Now = p; }

        public bool Step(Nav n)
        {
            Pane to = Next(n);
            if (to == null || to == Now) return false;
            Now = to;
            if (Moved != null) Moved(false);
            return true;
        }

        public Pane Next(Nav n)
        {
            if (Spots.Count == 0) return null;
            if (Now == null || n == Nav.First) return Spots[0];
            if (n == Nav.Last) return Spots[Spots.Count - 1];
            Rect a = Now.Where;
            Pane best = null;
            double least = double.MaxValue;
            foreach (Pane p in Spots)
            {
                if (p == Now || p.Visibility != Visibility.Visible) continue;
                Rect b = p.Where;
                double gap = n == Nav.Right ? b.Left - a.Right : n == Nav.Left ? a.Left - b.Right : n == Nav.Down ? b.Top - a.Bottom : n == Nav.Up ? a.Top - b.Bottom : -9;
                if (gap < -1) continue;
                bool side = n == Nav.Left || n == Nav.Right;
                double off = side ? Math.Max(b.Top - a.Bottom, a.Top - b.Bottom) : Math.Max(b.Left - a.Right, a.Left - b.Right); // beside it: below zero
                double mid = side ? Math.Abs(b.Top + b.Bottom - a.Top - a.Bottom) / 2 : Math.Abs(b.Left + b.Right - a.Left - a.Right) / 2;
                double cost = gap + 0.3 * mid + (off >= -1 ? 400 + 3 * off : 0);
                if (cost < least) { least = cost; best = p; }
            }
            return best;
        }

        public void Paint(bool here) { foreach (Pane p in Spots) p.On = here && p == Now; }
    }

    /// <summary>Colours and small parts of the tiles.</summary>
    static class Bits
    {
        public static TextBlock Quiet(string s, double size, bool tint = false) { return Ui.Text(s, size, tint ? (Brush)Tints.Words : Ui.Soft, Ui.Normal); }

        /// <summary>A line that fills up, in the chosen colour.</summary>
        public static Grid Line(double wide, double high, double part)
        {
            Grid g = new Grid { Width = wide, Height = high };
            g.Children.Add(new Border { Background = Tints.Track, CornerRadius = new CornerRadius(high / 2) });
            if (part > 0) g.Children.Add(new Border { Background = Ui.Ring, CornerRadius = new CornerRadius(high / 2), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(high, wide * Math.Min(1, part)) });
            return g;
        }

        public static string LastPlayed(Game g)
        {
            if (g.LastPlayed <= 0) return Lang.T("Not played yet");
            int days = (DateTime.Today - Clock.FromUnix(g.LastPlayed).ToLocalTime().Date).Days;
            return days <= 0 ? Lang.T("Last played today") : days == 1 ? Lang.T("Last played yesterday") : Lang.F("Last played {0}", g.LastPlayedText);
        }

        public static string From(Game g) { return Lang.Maybe(g.Platform == "PC" ? g.Source ?? "PC" : g.Platform); }
    }

    // ------------------------------------------------------------ Games

    /// <summary>The home page of a theme that has one of its own on Evening: Tiles and Still water.</summary>
    public abstract class BoardHome : Grid
    {
        /// <summary>A picture for pages that have none of their own.</summary>
        public abstract string Instead { get; }
        public abstract Hint[] Hints { get; }
        public abstract void Tick();
        public abstract void Shown();
        public abstract void ShowSong(string name);
        public abstract void Refresh();
        public abstract void Reveal(Game g);
        public abstract void OnWheel(int d);
        public abstract void OnNav(Nav n);
    }

    /// <summary>And the page of one game.</summary>
    public abstract class BoardGame : Grid
    {
        public Game Game { get; protected set; }
        public abstract void Show();
        public abstract void Shown();
        public abstract void Tick();
        public abstract void OnNav(Nav n);
    }

    /// <summary>The home page: the latest game on the largest tile, the next ones round it, and what there is to say about the one shown.</summary>
    public class TileGames : BoardHome
    {
        readonly Shell S;
        readonly HomeScreen home;
        readonly TopBar bar;
        readonly Board board = new Board();
        readonly TextBlock title = Eve.Bold("", 72), about = Eve.Para(22, 32, 540, 3), song = Bits.Quiet("", 16);
        readonly StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left }, songLine;
        readonly Pill play, details, heart, add;
        Pane main, time, won, all;
        Game shown; // on the large tile now
        List<Game> games = new List<Game>();
        string cut;
        int ticket;
        double cw, rh;
        Vista vista;
        int from, room = 1; // the small tiles show the games after this one, so many at a time
        Game wish;          // the one to stand on after turning
        readonly TextBlock span = Bits.Quiet("", 16);

        public TileGames(Shell s, HomeScreen h)
        {
            S = s;
            home = h;
            bar = new TopBar(s, "Games");
            Children.Add(board);
            about.Foreground = Ui.White;
            title.HorizontalAlignment = about.HorizontalAlignment = HorizontalAlignment.Left;
            play = new Pill(Glyph.Play, Lang.T("Play"), () => S.Launch(shown)) { First = true };
            details = new Pill(null, Lang.T("Details"), () => Open(shown));
            heart = new Pill(Glyph.Heart, null, () => { S.Audio.Play(Sfx.Select); S.ToggleFavorite(shown); });
            add = new Pill(Glyph.Add, Lang.T("Add a game"), () => S.AddProgram(false)) { First = true };
            StackPanel buttons = Ui.Row(play, details, heart, add);
            foreach (Pill p in new[] { play, details, heart, add }) { p.Evening(64, 21, 32); p.Margin = new Thickness(0, 0, 14, 0); }
            buttons.Margin = new Thickness(0, 34, 0, 0);
            words.Children.Add(title);
            words.Children.Add(about);
            words.Children.Add(buttons);
            about.Margin = new Thickness(2, 14, 0, 0);
            board.Moved = pointer =>
            {
                bar.SetActive(false);
                if (pointer && board.Now == main) { Paint(); S.UpdateHints(); return; } // it shows what the pointer came from, and its buttons are for that
                Game g = board.Now == main ? Lead : board.Now.Game;
                if (g != null && g != shown) { shown = g; Tell(true); }
                Paint();
                S.UpdateHints();
            };
            song.MaxWidth = 380;
            song.Margin = new Thickness(11, -2, 0, 0);
            songLine = Ui.Row(Ui.Icon(Glyph.Music, 14, Ui.Soft), song);
            songLine.Opacity = 0;
            Children.Add(Ui.At(songLine, HorizontalAlignment.Left, VerticalAlignment.Bottom, 66, 0, 0, 36));
            Children.Add(Ui.At(span, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0, 0, 66, 36));
            Children.Add(bar);
        }

        Game guest; // somebody else sent the user to this one, and it has no tile
        Game Lead { get { return guest ?? games.FirstOrDefault(); } }

        public override string Instead { get { Game g = S.VisibleGames().Where(x => !x.IsApp).OrderByDescending(x => x.LastPlayed).FirstOrDefault(x => Shell.PictureOf(x) != null); return g == null ? null : Shell.PictureOf(g); } }
        /// <summary>For the self-test.</summary>
        public Board Board { get { return board; } }
        public Game On { get { return shown; } }
        public bool AtMain { get { return board.Now == main; } }

        public override void Tick() { bar.Tick(); }

        public override void Shown()
        {
            bar.Refresh();
            bar.SetActive(false);
            Tell(false);
            Paint();
            Tick();
            S.UpdateHints();
        }

        public override void ShowSong(string name)
        {
            if (!string.IsNullOrEmpty(name)) song.Text = Lang.Name(name);
            Ui.To(songLine, OpacityProperty, string.IsNullOrEmpty(name) ? 0 : 1, 400);
        }

        double X(int c) { return Board.X0 + c * (cw + Board.Gap); }
        double Y(int r) { return Board.Y0 + r * (rh + Board.Gap); }
        double W(int n) { return n * cw + (n - 1) * Board.Gap; }
        double H(int n) { return n * rh + (n - 1) * Board.Gap; }

        public override void Refresh()
        {
            bar.Refresh();
            string size = S.Settings.TileSize == "Small" || S.Settings.TileSize == "Large" ? S.Settings.TileSize : "Medium";
            // Column, row, how many wide and high. The large tile is first, then one after the other as they were played.
            int cols = size == "Small" ? 8 : size == "Large" ? 5 : 6, rows = size == "Small" ? 5 : size == "Large" ? 3 : 4;
            int[][] places = size == "Small"
                ? new[] { new[] { 0, 0, 5, 4 }, new[] { 5, 0, 1, 2 }, new[] { 6, 0, 2, 1 }, new[] { 6, 1, 1, 1 }, new[] { 7, 1, 1, 1 }, new[] { 5, 2, 2, 1 }, new[] { 7, 2, 1, 2 }, new[] { 5, 3, 1, 1 }, new[] { 6, 3, 1, 1 }, new[] { 4, 4, 1, 1 }, new[] { 5, 4, 1, 1 }, new[] { 6, 4, 1, 1 } }
                : size == "Large"
                ? new[] { new[] { 0, 0, 3, 2 }, new[] { 3, 0, 1, 2 }, new[] { 4, 0, 1, 1 }, new[] { 4, 1, 1, 1 }, new[] { 2, 2, 1, 1 }, new[] { 3, 2, 1, 1 } }
                : new[] { new[] { 0, 0, 4, 3 }, new[] { 4, 0, 1, 2 }, new[] { 5, 0, 1, 1 }, new[] { 5, 1, 1, 1 }, new[] { 4, 2, 2, 1 }, new[] { 2, 3, 1, 1 }, new[] { 3, 3, 1, 1 }, new[] { 4, 3, 1, 1 } };
            bool same = cut == size;
            cut = size;
            cw = (Board.Across - (cols - 1) * Board.Gap) / cols;
            rh = (Board.Down - (rows - 1) * Board.Gap) / rows;
            List<Game> mine = S.VisibleGames().Where(g => !g.IsApp).ToList();
            if (guest != null && !mine.Contains(guest)) guest = null;
            games = S.Row();
            room = places.Length - 1;
            from = same ? Math.Max(0, Math.Min(from, (games.Count - 2) / room * room)) : 0;
            span.Text = games.Count - 1 <= room ? "" : from + 2 == games.Count ? Lang.F("{0} of {1}", games.Count, games.Count) : Lang.F("{0} to {1} of {2}", from + 2, Math.Min(games.Count, from + 1 + room), games.Count);
            Game keep = wish != null ? wish : same && board.Now != null && board.Now != main ? board.Now.Game : null;
            bool atAll = same && all != null && board.Now == all, atWon = same && won != null && board.Now == won;

            In(main, words);
            board.Clear();
            main = new Pane(Math.Round(W(places[0][2])), Math.Round(H(places[0][3])), 24, Pane.Kind.Window);
            main.In.Children.Add(new Border { Background = Tints.Side, CornerRadius = new CornerRadius(24), IsHitTestVisible = false });
            words.Margin = new Thickness(46, 0, 0, size == "Large" ? 34 : 40);
            main.In.Children.Add(words);
            board.Spot(main, Board.X0, Board.Y0, () => Open(shown));
            if (vista == null || !vista.Name.EndsWith(size)) vista = new Vista { Name = "Tiles" + size, X = Board.X0, Y = Board.Y0, W = main.Width, H = main.Height, Aim = 0.66, High = 0.28, Round = 24, Film = true };

            for (int i = 1; i < places.Length; i++)
            {
                int[] p = places[i];
                Pane t = new Pane(W(p[2]), H(p[3]));
                int k = from + i;
                if (k < games.Count)
                {
                    Game g = games[k];
                    t.Show(g, null, size == "Small" ? 17 : size == "Large" ? 23 : 20);
                    t.Lines(2, size == "Small" ? 21 : size == "Large" ? 28 : 24);
                    board.Spot(t, X(p[0]), Y(p[1]), () => Open(g));
                }
                else if (k == Math.Max(1, games.Count) && games.Count > 0) { Sign(t, Glyph.Add, Lang.T("Add a game"), null); board.Spot(t, X(p[0]), Y(p[1]), () => S.AddProgram(false)); }
                else board.Put(t, X(p[0]), Y(p[1]));
            }
            int wide = size == "Small" ? 2 : 1;
            time = board.Put(new Pane(W(wide), H(1), 24, Pane.Kind.Tint), X(0), Y(rows - 1));
            won = board.Spot(new Pane(W(wide), H(1)), X(wide), Y(rows - 1), () => { if (shown != null) S.OpenAchievements(shown); });
            all = board.Spot(new Pane(W(1), H(1)), X(cols - 1), Y(rows - 1), () => { S.Audio.Play(Sfx.Open); S.Go("Library"); });
            Sign(all, Glyph.Library, Lang.T("All games"), Lang.F("{0} in your library", mine.Count));

            board.Choose((keep == null ? null : board.Spots.FirstOrDefault(p => p.Game == keep)) ?? (atAll ? all : atWon ? won : main));
            if (shown == null || !mine.Contains(shown) || !same) shown = null;
            Game now = board.Now.Game;
            shown = now ?? (board.Now == main ? Lead : shown ?? Lead);
            Tell(false);
            Paint();
        }

        /// <summary>Takes something out of the tile it was in.</summary>
        static void In(Pane p, UIElement e) { if (p != null) p.In.Children.Remove(e); }

        internal static void Sign(Pane t, string icon, string text, string more)
        {
            TextBlock i = Ui.Icon(icon, t.Height < 180 ? 30 : 38, Ui.White);
            t.Put(i, 24, t.Height < 180 ? 24 : 32);
            t.Say(text, more, t.Height < 180 ? 17 : 22);
        }

        /// <summary>The next games on the small tiles, or the ones before.</summary>
        bool Turn(int d)
        {
            int to = from + d * room;
            if (to < 0 || to >= games.Count - 1) return false;
            Stand(d > 0 ? to + 1 : to + room);
            return true;
        }

        /// <summary>On this game, wherever it is.</summary>
        void Stand(int k)
        {
            bool turned = (k - 1) / room * room != from;
            from = (k - 1) / room * room;
            wish = games[k];
            Refresh();
            wish = null;
            bar.SetActive(false);
            Eve.Fade(words);
            if (turned) foreach (Pane p in board.Spots) if (p.Game != null) { p.Opacity = 0; Ui.To(p, OpacityProperty, 1, 220); }
            Paint();
            S.UpdateHints();
        }

        void ToMain()
        {
            board.Choose(main);
            if (from == 0) { board.Moved(false); return; }
            from = 0;
            shown = null;
            Refresh();
            bar.SetActive(false);
            Paint();
            S.UpdateHints();
        }

        public override void Reveal(Game g)
        {
            int k = games.IndexOf(g);
            if (k > 0 && (k - 1) / room * room != from) { from = (k - 1) / room * room; Refresh(); }
            Pane p = g == games.FirstOrDefault() ? main : board.Spots.FirstOrDefault(x => x.Game == g);
            guest = p == null ? g : null;
            board.Choose(p ?? main);
            bar.SetActive(false);
            shown = g;
            Tell(false);
            Paint();
        }

        void Open(Game g)
        {
            if (g == null) { S.AddProgram(false); return; }
            S.Audio.Play(Sfx.Open);
            S.Push(new GameScreen(S, g));
        }

        /// <summary>Everything about the one shown, and its picture.</summary>
        void Tell(bool animate)
        {
            Game g = shown;
            int mine = ++ticket;
            double room = Math.Min(620, main.Width - 92);
            Eve.Titled(title, g == null ? Lang.T("No games yet") : g.Title, room, 72, 60, 48);
            about.Text = Lang.Name(g == null ? Lang.T("Pick any program or shortcut, or drop files onto this window.") : g.Description ?? "");
            Ui.Quote(about);
            if (Lang.Foreign(about.Text)) about.HorizontalAlignment = HorizontalAlignment.Left;
            about.Visibility = about.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            play.Visibility = details.Visibility = heart.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            add.Visibility = g == null ? Visibility.Visible : Visibility.Collapsed;
            if (g != null) { play.Caption = S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Play"); heart.Icon = g.Favorite ? Glyph.HeartFull : Glyph.Heart; }
            if (animate) Eve.Fade(words);

            double k = time.Height / 210.5;
            time.In.Children.Clear();
            time.Put(Bits.Quiet(Lang.T("Playtime"), 19, true), 24, 22 * k);
            if (g != null) time.Put(Eve.Bold(g.TotalSeconds > 0 ? Lang.LongTime(g.TotalSeconds) : "\u2013", k < 0.9 ? 48 : 60), 23, 62 * k);
            TextBlock last = Bits.Quiet(g == null ? "" : Bits.LastPlayed(g), 17, true);
            last.MaxWidth = time.Width - 34;
            time.Low(last, 24, 24 * k);
            Won(g, g == null ? null : Achievements.Known(g));
            if (g != null) Achievements.Get(g, a => { if (mine == ticket) Won(g, a); });

            if (!S.IsFront(home)) return;
            S.Focus(g);
            S.Evening.Show(g == null ? null : Shell.PictureOf(g), vista);
            int at = board.Spots.IndexOf(board.Now);
            S.Evening.Next(new[] { at + 1, at - 1, at + 2 }.Where(i => i >= 0 && i < board.Spots.Count).Select(i => board.Spots[i] == main ? Lead : board.Spots[i].Game).Where(x => x != null).Select(Shell.PictureOf));
        }

        void Won(Game g, AchievementSet a)
        {
            double k = won.Height / 210.5;
            bool some = a != null && a.All.Count > 0;
            won.In.Children.Clear();
            won.Put(Bits.Quiet(Lang.T(some ? g.Platform == "PlayStation 3" ? "Trophies" : "Achievements" : "Platform"), 19), 24, 22 * k);
            won.Cursor = some ? Cursors.Hand : Cursors.Arrow;
            won.Number = some ? 1 : 0;
            if (some)
            {
                StackPanel row = Ui.Row(Eve.Bold(Lang.Number(a.Done.ToString()), k < 0.9 ? 48 : 60), Bits.Quiet(Lang.F("of {0}", a.All.Count), 23));
                ((TextBlock)row.Children[1]).Margin = new Thickness(16, 16, 0, 0);
                won.Put(row, 23, 62 * k);
                won.Low(Bits.Line(won.Width - 48, 8, (double)a.Done / a.All.Count), 24, 30 * k);
                return;
            }
            TextBlock from = Eve.Bold(g == null ? "" : Bits.From(g), 32);
            from.MaxWidth = won.Width - 40;
            won.Put(from, 24, 74 * k);
            TextBlock dev = Bits.Quiet(g == null ? "" : Lang.Name(g.Developer ?? ""), 17);
            dev.MaxWidth = won.Width - 40;
            won.Low(dev, 24, 24 * k);
        }

        void Paint() { board.Paint(!bar.Active); }

        public override void OnWheel(int d)
        {
            // Through the games, one after the other.
            List<Pane> l = board.Spots.Where(p => (p == main && from == 0) || p.Game != null).ToList();
            int at = l.IndexOf(board.Now) - d;
            if (at < 0 || at >= l.Count) { if (Turn(at < 0 ? -1 : 1)) S.Audio.Play(Sfx.Move); return; }
            S.Audio.Play(Sfx.Move);
            board.Choose(l[at]);
            board.Moved(false);
        }

        public override void OnNav(Nav n)
        {
            Game g = shown;
            if (n == Nav.NextTab) { S.Audio.Play(Sfx.Tab); S.Go("Apps"); return; }
            if (n == Nav.PrevTab) { S.Audio.Play(Sfx.Tab); S.Go("Hub"); return; }
            if (n == Nav.Play) { if (g != null) S.Launch(g); return; }
            if (n == Nav.Options) { if (g != null) S.GameMenu(g); return; }
            if (n == Nav.Back)
            {
                if (board.Now == main && !bar.Active) return;
                S.Audio.Play(Sfx.Back);
                ToMain();
                return;
            }
            if (bar.Active) { if (n == Nav.Down) { S.Audio.Play(Sfx.Move); bar.SetActive(false); Paint(); } else bar.OnNav(n); return; }
            if (n == Nav.Accept) { if (board.Now != won || won.Number > 0) board.Now.Run(); return; }
            if (n == Nav.Last && games.Count > 1) { S.Audio.Play(Sfx.Move); Stand(games.Count - 1); return; }
            if (n == Nav.First) { S.Audio.Play(Sfx.Move); ToMain(); return; }
            // Past the right edge are the next games, and back over the large tile the ones before.
            if (n == Nav.Right && board.Now != main && board.Next(n) == null && Turn(1)) { S.Audio.Play(Sfx.Move); return; }
            if (n == Nav.Left && from > 0 && board.Next(n) == main && Turn(-1)) { S.Audio.Play(Sfx.Move); return; }
            if (board.Step(n)) S.Audio.Play(Sfx.Move);
            else if (n == Nav.Up) { S.Audio.Play(Sfx.Move); bar.SetActive(true); Paint(); }
        }

        public override Hint[] Hints
        {
            get
            {
                Game g = shown;
                Pane now = board.Now;
                if (g == null) return new[] { new Hint(Nav.Accept, Lang.T("Add a game")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) };
                return new[] { new Hint(Nav.Play, S.IsRunning(g) ? Lang.T("Resume") : Lang.T("Play")), new Hint(Nav.Accept, now == main || now != null && now.Game != null ? Lang.T("Details") : Lang.T("Open")), new Hint(Nav.Options, Lang.T("Options")), new Hint(Nav.Search, Lang.T("Search")), new Hint(Nav.Menu, Lang.T("Menu")) };
            }
        }
    }
}