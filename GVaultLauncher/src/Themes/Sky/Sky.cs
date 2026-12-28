using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>Soft noise, for clouds and for edges that run out like wet paint.</summary>
    static class Noise
    {
        static double Corner(int x, int y, int seed, double dx, double dy)
        {
            int h = unchecked(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = unchecked((h ^ (h >> 13)) * 1103515245);
            double a = ((h ^ (h >> 16)) & 0xffff) / 65536.0 * Math.PI * 2;
            return Math.Cos(a) * dx + Math.Sin(a) * dy;
        }

        static double Soft(double t) { return t * t * t * (t * (t * 6 - 15) + 10); }
        static int Wrap(int v, int by) { return by <= 0 ? v : ((v % by) + by) % by; }

        /// <summary>About -0.7 to 0.7.</summary>
        static double At(double x, double y, int seed, int every)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y), l = Wrap(x0, every), r = Wrap(x0 + 1, every);
            double fx = x - x0, fy = y - y0, u = Soft(fx), v = Soft(fy);
            double a = Corner(l, y0, seed, fx, fy), b = Corner(r, y0, seed, fx - 1, fy), c = Corner(l, y0 + 1, seed, fx, fy - 1), d = Corner(r, y0 + 1, seed, fx - 1, fy - 1);
            a += (b - a) * u;
            c += (d - c) * u;
            return a + (c - a) * v;
        }

        /// <param name="every">After so many steps to the right it begins again; 0: never.</param>
        public static double Many(double x, double y, int seed, int every)
        {
            double sum = 0, k = 1;
            for (int o = 0; o < 5; o++) { sum += At(x, y, seed + o, every) * k; x *= 2; y *= 2; every *= 2; k *= 0.5; }
            return sum;
        }
    }

    /// <summary>Where a painting is on the page, and the shape its paint runs out to. Ellipses: middle, width and height, as halves.</summary>
    public class Canvass
    {
        public string Name;
        public double X, Y, W, H, Ragged = 1;
        /// <summary>No words of a top bar lie on it.</summary>
        public bool Bare;
        /// <summary>A game's video may play in place of the painting.</summary>
        public bool Film;
        public int Seed;
        public double[][] Blots;

        public static readonly Canvass Home = new Canvass { Name = "home", Film = true, X = -60, Y = -40, W = 1080, H = 790, Seed = 3, Blots = new[] { new[] { 480.0, 350, 470, 300 }, new[] { 250.0, 250, 330, 250 } } };

        // Every page has a painting of its own shape.
        public static readonly Canvass Library = new Canvass { Name = "library", X = -80, Y = -120, W = 2080, H = 620, Seed = 5, Blots = new[] { new[] { 1040.0, 220, 1080, 290 } } },
            Store = new Canvass { Name = "store", X = 640, Y = -40, W = 1360, H = 860, Seed = 14, Blots = new[] { new[] { 720.0, 390, 600, 320 }, new[] { 1050.0, 330, 330, 300 } } },
            Game = new Canvass { Name = "game", Film = true, X = -100, Y = -100, W = 2120, H = 1000, Seed = 9, Ragged = 1.25, Bare = true, Blots = new[] { new[] { 1060.0, -39220, 160000, 40000 } } }, // the whole width; it runs out only at the bottom
            Settings = new Canvass { Name = "settings", X = 640, Y = -110, W = 1400, H = 420, Seed = 21, Ragged = 0.87, Bare = true, Blots = new[] { new[] { 760.0, 170, 640, 170 } } };
        static readonly Canvass[] Large = { Home, Library, Store, Game, Settings };
        /// <summary>The shapes, before anyone asks. Not for the thread of the window.</summary>
        internal static void Ahead() { foreach (Canvass c in Large) c.Make(); }

        // How much of the picture there is, and how much of the pale wash around it: made once, at half the size.
        byte[] paint, wash;
        int mw, mh;

        void Make()
        {
            lock (this)
            {
                if (paint != null) return;
                int w = (int)W / 2, h = (int)H / 2;
                byte[] p = new byte[w * h], q = new byte[w * h];
                Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = 3 }, y =>
                {
                    double under = Math.Max(0, Math.Min(1, (y * 2 + Y - 62) / 130)); // the words of the top bar lie on open sky
                    under = Bare ? 1 : 0.1 + 0.9 * under * under * (3 - 2 * under);
                    double low = Edge(H - y * 2);
                    for (int x = 0; x < w; x++)
                    {
                        // It never ends in a straight line where the page goes on.
                        double end = under * low * (X > 0 ? Edge(x * 2) : 1) * (X + W < 1920 ? Edge(W - x * 2) : 1);
                        double px = x * 2, py = y * 2, nx = Noise.Many(px * 0.009, py * 0.013, Seed, 0), ny = Noise.Many(px * 0.009, py * 0.013, Seed + 40, 0);
                        p[y * w + x] = (byte)(255 * end * Inside(px + nx * 82 * Ragged, py + ny * 82 * Ragged, 1, 15));
                        q[y * w + x] = (byte)(128 * end * Inside(px + nx * 140 * Ragged, py + ny * 140 * Ragged, 1.09, 38));
                    }
                });
                mw = w;
                mh = h;
                wash = q;
                paint = p;
            }
        }

        volatile ImageBrush veil;
        volatile bool veilFlip;
        /// <summary>The shape of the paint, for a video.</summary>
        /// <summary>It takes a third of a second to make, so that happens beside the window, and "got" gets it when it is there.</summary>
        public void Veil(bool flip, Action<Brush> got)
        {
            ImageBrush b = veil;
            if (b != null && veilFlip == flip) { got(b); return; }
            System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                ImageBrush made;
                try { made = Veil(flip); }
                catch (Exception e) { Log.Error("The shape of the video", e); return; }
                ui.BeginInvoke(new Action(() => got(made)));
            });
        }

        ImageBrush Veil(bool flip)
        {
            Make();
            lock (this)
            {
            if (veil != null && veilFlip == flip) return veil;
            byte[] a = new byte[mw * mh * 4];
            for (int y = 0; y < mh; y++) for (int x = 0; x < mw; x++) a[(y * mw + x) * 4 + 3] = paint[y * mw + (flip ? mw - 1 - x : x)];
            BitmapSource b = BitmapSource.Create(mw, mh, 96, 96, PixelFormats.Pbgra32, null, a, mw * 4);
            b.Freeze();
            ImageBrush made = new ImageBrush(b) { Stretch = Stretch.Fill };
            made.Freeze();
            veil = null;
            veilFlip = flip;
            return veil = made;
            }
        }

        static double Edge(double far) { double t = Math.Max(0, Math.Min(1, far / 70)); return t * t * (3 - 2 * t); }

        double Inside(double x, double y, double grow, double soft)
        {
            double best = 0;
            foreach (double[] b in Blots)
            {
                double rx = Math.Min(b[2] * grow, b[2] + 60), ry = Math.Min(b[3] * grow, b[3] + 60), u = (x - b[0]) / rx, v = (y - b[1]) / ry;
                double t = ((1 - Math.Sqrt(u * u + v * v)) * Math.Min(rx, ry) + soft) / (2 * soft);
                t = Math.Max(0, Math.Min(1, t));
                best = Math.Max(best, t * t * (3 - 2 * t));
            }
            return best;
        }

        static byte To(double v) { return v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)v; }

        /// <summary>The picture, painted. It takes a moment, so never on the thread of the window.</summary>
        /// <param name="flip">The shape is mirrored, for a page from right to left. The picture is not.</param>
        public BitmapSource Paint(string path, double sharp, bool flip)
        {
            Make();
            sharp = Math.Min(sharp, Math.Max(1, Math.Sqrt(3600000 / (W * H)))); // the largest ones would fill the memory of the graphics card
            int w = (int)(W * sharp), h = (int)(H * sharp);
            BitmapSource b;
            using (FileStream m = new FileStream(Upscaler.Better(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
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
                // What there is to see goes to the middle of the paint, which is not the middle of the canvas.
                double middle = (flip ? W - Blots[0][0] : Blots[0][0]) * sharp;
                int left = Math.Max(0, Math.Min(fw - w, (int)(Looks.Liveliest(path) * fw - middle)));
                b = new FormatConvertedBitmap(new CroppedBitmap(i, new Int32Rect(left, (int)((fh - h) * 0.4), w, h)), PixelFormats.Bgr32, null, 0);
            }
            byte[] a = new byte[w * h * 4];
            b.CopyPixels(a, w * 4, 0);
            // Dark pictures are painted lighter, or they would be a hole in the sky.
            double light = 0;
            int looked = 0;
            for (int o = 0; o + 2 < a.Length; o += 4 * 97) { light += a[o] * 0.11 + a[o + 1] * 0.59 + a[o + 2] * 0.3; looked++; }
            light = Math.Max(8, light / looked) / 255;
            double lift = light > 0.4 ? 1 : Math.Max(0.66, Math.Log(0.4) / Math.Log(light));
            byte[] lifted = new byte[256];
            for (int v = 0; v < 256; v++) lifted[v] = To(255 * Math.Pow(v / 255.0, lift) * (lift < 1 ? 1.04 : 1.13));
            Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = 3 }, y =>
            {
                double my = Math.Min(mh - 1.001, y / sharp / 2);
                int y0 = (int)my;
                double fy = my - y0;
                for (int x = 0; x < w; x++)
                {
                    double mx = Math.Min(mw - 1.001, x / sharp / 2);
                    if (flip) mx = mw - 1.001 - mx;
                    int x0 = (int)mx, at = y0 * mw + x0, o = (y * w + x) * 4;
                    double fx = mx - x0;
                    double p = Mix(paint, at, fx, fy) / 255, q = Mix(wash, at, fx, fy) / 255 * (1 - p), all = p + q;
                    if (all < 0.004) { a[o] = a[o + 1] = a[o + 2] = a[o + 3] = 0; continue; }
                    double grey = a[o] * 0.11 + a[o + 1] * 0.59 + a[o + 2] * 0.3;
                    for (int c = 0; c < 3; c++)
                    {
                        double v = a[o + c], lit = lifted[To(grey + (v - grey) * 1.12)];
                        a[o + c] = To(Math.Max(0, lit) * p + Math.Min(255, v * 0.9 + 108) * q);
                    }
                    a[o + 3] = To(all * 255);
                }
            });
            BitmapSource s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, a, w * 4);
            s.Freeze();
            return s;
        }

        double Mix(byte[] m, int at, double fx, double fy)
        {
            double a = m[at] + (m[at + 1] - m[at]) * fx, b = m[at + mw] + (m[at + mw + 1] - m[at + mw]) * fx;
            return a + (b - a) * fy;
        }
    }

    /// <summary>
    /// Behind every page of the Sky theme: a sky with slow clouds, over it the picture of the selected game out of focus (SoftPage), and the
    /// same picture sharp, in the shape of a cloud. A new one drifts in like a cloud while the last one drifts off.
    /// Paintings are made once, beside the window, and then only moved and faded, so the graphics card has little to do.
    /// </summary>
    public class SkyPaint : Grid
    {
        const int Kept = 7, Room = 11 * 1000 * 1000; // paintings, and dots in all of them
        readonly Rectangle air = new Rectangle(), tint = new Rectangle { Opacity = 0.5 }; // the tint: the sky itself over every game's colours, or dark games would lay a grey haze over the page
        readonly SoftPage page = new SoftPage();
        readonly TranslateTransform[] drift = { new TranslateTransform(), new TranslateTransform() };
        /// <summary>Where the next painting comes from: 1 with the lines, -1 against them.</summary>
        public int Way = 1;
        readonly Dictionary<string, BitmapSource> far = new Dictionary<string, BitmapSource>();
        public SoftPage Page { get { return page; } }
        readonly Canvas clouds = new Canvas(), place = new Canvas();
        readonly Rectangle[] cloud = { new Rectangle(), new Rectangle() }; // twice as wide as the page, the same clouds twice
        readonly TranslateTransform[] wind = { new TranslateTransform(), new TranslateTransform() };
        readonly Image[] pictures = { new Image { Opacity = 0 }, new Image { Opacity = 0 } };
        readonly Reel reel;
        internal Reel Reel { get { return reel; } }
        /// <summary>Another page, with a place for the video or without.</summary>
        internal Action Turned;
        readonly ScaleTransform breath = new ScaleTransform(1, 1);
        readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
        readonly Dictionary<string, BitmapSource> made = new Dictionary<string, BitmapSource>();
        readonly List<string> order = new List<string>(); // least lately used first
        readonly HashSet<string> making = new HashSet<string>();
        static readonly object one = new object();
        List<string> ahead = new List<string>();
        readonly List<string> farOrder = new List<string>();
        Canvass on = Canvass.Home; // null: only the page out of focus, no painting
        string wanted;
        int front;
        bool running, blowing, gathering;

        /// <summary>The picture that is there now, for the self-test; null while it changes.</summary>
        public string Seen { get; private set; }

        public SkyPaint()
        {
            Visibility = Visibility.Collapsed;
            IsHitTestVisible = false;
            ClipToBounds = true;
            Ui.Unmirrored(this);
            for (int i = 0; i < 2; i++)
            {
                cloud[i].RenderTransform = wind[i];
                cloud[i].Opacity = i < 1 ? 0.26 : 0.13; // the sky is to be blue, not white: the user
                RenderOptions.SetBitmapScalingMode(cloud[i], BitmapScalingMode.Linear);
                clouds.Children.Add(cloud[i]);
            }
            for (int i = 0; i < 2; i++)
            {
                Image p = pictures[i];
                p.Stretch = Stretch.Fill;
                p.RenderTransform = new TransformGroup { Children = { breath, drift[i] } };
                p.RenderTransformOrigin = new Point(0.45, 0.4);
                RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.Linear);
                place.Children.Add(p);
            }
            reel = new Reel(place, null); // the painting stays under it: its pale edge goes round the video as well
            foreach (UIElement e in new UIElement[] { air, page, tint, clouds, place }) Children.Add(e);
            SizeChanged += delegate { Fit(); };
            wait.Tick += delegate { wait.Stop(); Begin(wanted); };
        }

        void Fit()
        {
            double w = Math.Max(1920, ActualWidth), h = Math.Max(1080, ActualHeight);
            foreach (Rectangle c in cloud) { c.Width = 2 * w; c.Height = h; }
            foreach (Image p in pictures) if (p.Tag != null) Put(p, (Canvass)p.Tag);
            Again();
            Frame();
        }

        /// <summary>The video goes where the painting is.</summary>
        void Frame()
        {
            Canvass c = on;
            bool flip = Lang.Rtl;
            if (c == null) { reel.Lay("none", false, new Rect(), null); return; }
            double w = Math.Max(1920, ActualWidth);
            reel.Lay(c.Name + "|" + w + (flip ? "|rtl" : ""), c.Film, new Rect(flip ? w - c.X - c.W : c.X, c.Y, c.W, c.H), got => c.Veil(flip, got));
        }

        double grow = 1.035;
        /// <summary>How far the painting moves, for the 3D picture of the settings, and how soft it is.</summary>
        public void SetPicture(double far, int blur)
        {
            if (far != grow) { grow = far; Again(); }
            place.Effect = blur <= 0 ? null : new System.Windows.Media.Effects.BlurEffect { Radius = 2 * blur, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };
        }

        void Put(Image p, Canvass c)
        {
            p.Tag = c;
            p.Width = c.W;
            p.Height = c.H;
            Canvas.SetLeft(p, Lang.Rtl ? Math.Max(1920, ActualWidth) - c.X - c.W : c.X);
            Canvas.SetTop(p, c.Y);
        }

        public void SetTheme(Theme t)
        {
            LinearGradientBrush g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            Color pale = Color.FromRgb((byte)((t.Air.R + 255) / 2), (byte)((t.Air.G + 255) / 2), (byte)((t.Air.B + 255) / 2));
            g.GradientStops.Add(new GradientStop(t.Air, 0));
            g.GradientStops.Add(new GradientStop(Color.FromRgb((byte)((t.Air.R * 4 + pale.R) / 5), (byte)((t.Air.G * 4 + pale.G) / 5), (byte)((t.Air.B * 4 + pale.B) / 5)), 0.5));
            g.GradientStops.Add(new GradientStop(Color.FromRgb((byte)((t.Air.R + pale.R) / 2), (byte)((t.Air.G + pale.G) / 2), (byte)((t.Air.B + pale.B) / 2)), 1)); // paler towards the ground, as the real one
            g.Freeze();
            air.Fill = g;
            tint.Fill = g;
        }

        /// <summary>The clouds, once. The right edge goes on where the left one begins.</summary>
        void Clouds()
        {
            if (gathering) return;
            gathering = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                const int W = 960, H = 540;
                ImageBrush[] both = new ImageBrush[2];
                for (int n = 0; n < 2; n++)
                {
                    byte[] a = new byte[W * H * 4];
                    int seed = 11 + n * 60, cells = 3 + n;
                    Parallel.For(0, H, new ParallelOptions { MaxDegreeOfParallelism = 3 }, y =>
                    {
                        for (int x = 0; x < W; x++)
                        {
                            double v = Math.Max(0, Math.Min(1, 1.3 * Noise.Many((double)x / W * cells, y / 540.0 * 3.9, seed, cells) + 0.33));
                            byte b = (byte)(v * 255);
                            int o = (y * W + x) * 4;
                            a[o] = a[o + 1] = a[o + 2] = a[o + 3] = b;
                        }
                    });
                    BitmapSource b1 = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, a, W * 4);
                    b1.Freeze();
                    both[n] = new ImageBrush(b1) { Stretch = Stretch.Fill, TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 0.5, 1) }; // one brush, so there is no line where they meet
                    both[n].Freeze();
                }
                Dispatcher.BeginInvoke(new Action(() => { for (int i = 0; i < 2; i++) cloud[i].Fill = both[i]; clouds.Opacity = 0; Ui.To(clouds, OpacityProperty, 1, 700); }));
                Canvass.Ahead();
            });
        }

        /// <summary>This theme is on, or not.</summary>
        public void Use(bool yes, bool motion)
        {
            Visibility = yes ? Visibility.Visible : Visibility.Collapsed;
            running = yes && motion;
            if (yes) { Clouds(); Fit(); }
            else { Show(null, on); made.Clear(); far.Clear(); order.Clear(); farOrder.Clear(); page.Clear(); }
            Blow(running);
        }

        /// <summary>Nothing moves while nobody sees it.</summary>
        public void Rest(bool rest) { Blow(running && !rest); }

        readonly List<AnimationClock> clocks = new List<AnimationClock>();

        /// <summary>Resting, it stays where it is, and goes on from there.</summary>
        void Blow(bool yes)
        {
            if (yes == blowing) return;
            blowing = yes;
            if (!yes) { foreach (AnimationClock c in clocks) c.Controller.Pause(); return; }
            if (clocks.Count == 0)
            {
                for (int i = 0; i < 2; i++) clocks.Add(Ui.RollClock(wind[i], TranslateTransform.XProperty, 0, -Math.Max(1920, ActualWidth), i == 0 ? 210 : 130, 30));
                clocks.Add(Ui.LoopClock(breath, ScaleTransform.ScaleXProperty, 1, grow, 13));
                clocks.Add(Ui.LoopClock(breath, ScaleTransform.ScaleYProperty, 1, grow, 13));
            }
            else foreach (AnimationClock c in clocks) c.Controller.Resume();
        }

        /// <summary>Another size, or another distance: its ways are made anew.</summary>
        void Again()
        {
            foreach (AnimationClock c in clocks) c.Controller.Remove();
            clocks.Clear();
            if (blowing) { blowing = false; Blow(true); }
        }

        static string Key(string path, Canvass c) { return path + "|" + (c == null ? "" : c.Name) + (Lang.Rtl ? "|rtl" : ""); }
        bool Has(string path, Canvass c) { return far.ContainsKey(path) && (c == null || made.ContainsKey(Key(path, c))); }

        /// <summary>Paints this picture in this shape. The last one melts away at once, so it is never seen beside another game's name.</summary>
        public void Show(string path, Canvass shape)
        {
            if (path == wanted && shape == on) return;
            bool turned = shape != on;
            wanted = path;
            on = shape;
            if (turned) { Frame(); if (Turned != null) Turned(); }
            Seen = null;
            wait.Stop();
            Off();
            if (path == null) { page.Leave(); return; }
            if (Has(path, on)) Appear(path);
            else if (turned) Begin(path); // another page: nobody is hurrying past
            else wait.Start();
        }

        /// <summary>The painting goes, the page behind it stays until the next one is there.</summary>
        public void Melt()
        {
            wait.Stop();
            wanted = null;
            Seen = null;
            Off();
        }

        double Side { get { return Lang.Rtl ? -Way : Way; } }

        /// <summary>The painting drifts off like a cloud and is gone before the next name is read.</summary>
        void Off()
        {
            Ui.To(pictures[front], OpacityProperty, 0, 190);
            if (running) Ui.To(drift[front], TranslateTransform.XProperty, -54 * Side, 260);
        }

        /// <summary>There is a sharper copy of this picture now: it is painted once more, in the same place.</summary>
        public void Sharper(string path)
        {
            if (path == null || Visibility != Visibility.Visible) return;
            if (making.Any(k => k.StartsWith(path + "|"))) { Ui.After(400, () => Sharper(path)); return; } // that one is still the old picture
            foreach (string k in made.Keys.Where(k => k.StartsWith(path + "|")).ToList()) { made.Remove(k); order.Remove(k); }
            if (Seen == path) Begin(path);
        }

        /// <summary>Another size was chosen for all pictures.</summary>
        public void Anew()
        {
            made.Clear();
            order.Clear();
            Sharper(Seen);
        }

        /// <summary>These may be asked for next.</summary>
        public void Next(IEnumerable<string> paths) { ahead = paths.Where(p => p != null).Distinct().Take(3).ToList(); if (Seen != null) Ahead(); }
        void Ahead() { string next = ahead.FirstOrDefault(p => !Has(p, on) && !making.Contains(Key(p, on))); if (next != null) Begin(next); }

        void Begin(string path)
        {
            if (path == null || Visibility != Visibility.Visible) return;
            Canvass shape = on;
            string key = Key(path, shape);
            if (!making.Add(key)) return;
            bool flip = Lang.Rtl;
            double sharp = Math.Max(1, Math.Min(2, Upscaler.LinesOf(path) / 1080.0));
            BitmapSource known;
            far.TryGetValue(path, out known); // the same page as before: it need not flow over itself
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource b = null, soft = known;
                bool done = false;
                lock (one)
                    try
                    {
                        if (soft == null) soft = SoftPage.Blur(path);
                        if (shape != null) b = shape.Paint(path, sharp, flip);
                        done = true;
                    }
                    catch (Exception e) { Log.Error("Painting " + path, e); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    making.Remove(key);
                    if (done)
                    {
                        if (!far.ContainsKey(path)) { far[path] = soft; farOrder.Add(path); }
                        if (farOrder.Count > 16) { far.Remove(farOrder[0]); farOrder.RemoveAt(0); }
                        if (b != null)
                        {
                            made[key] = b;
                            order.Remove(key);
                            order.Add(key);
                            while (order.Count > Kept || (order.Count > 2 && made.Values.Sum(x => x.PixelWidth * x.PixelHeight) > Room)) { Tidy.Gone(made[order[0]]); made.Remove(order[0]); order.RemoveAt(0); }
                        }
                    }
                    if (path == wanted && shape == on && Seen == null) { if (done) Appear(path); }
                    else if (path == Seen && shape == on && b != null) Refine(b);
                    else Ahead();
                }));
            });
        }

        /// <summary>The same painting, but sharper: it comes softly over the other, in the same place.</summary>
        void Refine(BitmapSource b)
        {
            Image old = pictures[front], now = pictures[1 - front];
            if (old.Opacity < 0.9) { old.Source = b; return; }
            front = 1 - front;
            int mine = front;
            now.BeginAnimation(OpacityProperty, null);
            now.Opacity = 0;
            Put(now, on);
            drift[front].BeginAnimation(TranslateTransform.XProperty, null);
            drift[front].X = 0;
            now.Source = b;
            Panel.SetZIndex(now, 1);
            Panel.SetZIndex(old, 0);
            Ui.To(now, OpacityProperty, 1, 300, 0, () => { if (front != mine) return; old.BeginAnimation(OpacityProperty, null); old.Opacity = 0; });
        }

        void Appear(string path)
        {
            page.Show(far[path], running ? 750 : 250);
            Seen = path;
            if (on != null)
            {
                string key = Key(path, on);
                order.Remove(key);
                order.Add(key);
                front = 1 - front;
                Image now = pictures[front];
                now.BeginAnimation(OpacityProperty, null);
                now.Opacity = 0;
                Put(now, on);
                now.Source = made[key];
                Panel.SetZIndex(now, 1);
                Panel.SetZIndex(pictures[1 - front], 0);
                Ui.To(now, OpacityProperty, 1, running ? 460 : 250);
                drift[front].BeginAnimation(TranslateTransform.XProperty, null);
                drift[front].X = running ? 84 * Side : 0;
                if (running) Ui.To(drift[front], TranslateTransform.XProperty, 0, 900);
            }
            Ahead();
        }

        /// <summary>For the self-test: the shape that is asked for.</summary>
        public Canvass Shape { get { return on; } }
        /// <summary>For the self-test: how much there is to see of a picture that is not the wanted one, 0 to 1.</summary>
        public double Old { get { return pictures[1 - front].Opacity; } }
    }

    /// <summary>One cover on the wall.</summary>
    public class Tile
    {
        public object Of;
        public string Key, Title, Icon, Cover;
        internal BitmapSource Small, Big;
        internal ImageBrush SmallFill, BigFill, Wash;
        internal bool Whole, Asked, AskedBig;
        internal Rect Now, From, To;
        internal double Seen, SeenFrom, SeenTo;
        internal int Slot = Hidden;
        internal const int Hidden = 99;
        public Rect Place { get { return Now; } }
        public bool HasPicture { get { return Small != null; } }

        public static Tile For(Game g) { return new Tile { Of = g, Key = g.Id, Title = g.Title, Cover = g.CoverPath }; }
    }

    /// <summary>
    /// The games of the Sky theme: a wall of covers with the open game in the middle, four times as large. The others lie around it in a
    /// ring: the next one on the right, on down and along the bottom, and the last one on the left. Everything is drawn on one surface.
    /// </summary>
    public class SkyWall : FrameworkElement
    {
        const double W = 190, H = 265, G = 16, Round = 14;
        const int Ms = 340;
        public static readonly Size Whole = new Size(4 * W + 3 * G, 3 * H + 2 * G);
        List<Tile> tiles = new List<Tile>();
        int index, over = -1;
        bool lit = true, moving;
        TimeSpan started;
        bool fresh;
        public Action<int> Click, Menu, Play;
        public List<Tile> Tiles { get { return tiles; } }
        public bool Moving { get { return moving; } }

        static readonly Brush Shade = Ui.Solid(9, 24, 70, 92), Deep = Ui.Solid(13, 24, 70, 92), Card = Ui.Solid(232, 255, 255, 255), Frame = Ui.Solid(255, 255, 255, 255), Calm = Ui.Solid(150, 255, 255, 255), Dim = Ui.Solid(110, 10, 20, 26);

        public SkyWall()
        {
            Width = Whole.Width;
            Height = Whole.Height;
            Cursor = Cursors.Hand;
            Ui.Unmirrored(this);
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear); // two sizes of each cover do what a careful filter would, and cost nothing
            MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { int n = Under(e.GetPosition(this)); if (n < 0) return; e.Handled = true; if (Click != null) Click(n); };
            MouseUp += delegate(object o, MouseButtonEventArgs e)
            {
                Action<int> what = e.ChangedButton == MouseButton.Right ? Menu : e.ChangedButton == MouseButton.Middle ? Play : null;
                int n = Under(e.GetPosition(this));
                if (what == null || n < 0) return;
                e.Handled = true;
                what(n);
            };
            // The pointer only marks a cover. If it opened it, the cover would run away from under it.
            MouseMove += delegate(object o, MouseEventArgs e) { int n = Shell.MouseMoved ? Under(e.GetPosition(this)) : -1; if (n == over) return; over = n; InvalidateVisual(); };
            MouseLeave += delegate { if (over < 0) return; over = -1; InvalidateVisual(); };
            Unloaded += delegate { Stop(); };
        }

        int Under(Point p)
        {
            if (index < tiles.Count && tiles[index].Now.Contains(p)) return index;
            return tiles.FindIndex(t => t.SeenTo > 0.5 && t.Now.Contains(p));
        }

        public void Fill(List<Tile> list)
        {
            // What is already there stays as it is, with its pictures.
            Dictionary<string, Tile> had = new Dictionary<string, Tile>();
            foreach (Tile t in tiles) had[t.Key] = t;
            for (int i = 0; i < list.Count; i++)
            {
                Tile old;
                if (!had.TryGetValue(list[i].Key, out old) || old.Cover != list[i].Cover) continue;
                old.Title = list[i].Title;
                old.Of = list[i].Of;
                list[i] = old;
            }
            tiles = list;
            over = -1;
            InvalidateVisual();
        }

        /// <summary>-2 and -1: before the open one. 1 to 6: after it. Hidden: further away.</summary>
        int SlotOf(int i)
        {
            int n = tiles.Count, k = ((i - index) % n + n) % n;
            if (k == 0) return 0;
            if (k == n - 1 && n > 2) return -1;
            if (k == n - 2 && n > 4) return -2;
            return k <= 6 ? k : Tile.Hidden;
        }

        static Rect RectOf(int slot)
        {
            int c, r;
            switch (slot)
            {
                case 0: return Turn(new Rect(W + G, 0, 2 * W + G, 2 * H + G));
                case -1: c = 0; r = 0; break;
                case -2: c = 0; r = 1; break;
                case 1: c = 3; r = 0; break;
                case 2: c = 3; r = 1; break;
                case 3: c = 3; r = 2; break;
                case 4: c = 2; r = 2; break;
                case 5: c = 1; r = 2; break;
                default: c = 0; r = 2; break;
            }
            return Turn(new Rect(c * (W + G), r * (H + G), W, H));
        }

        static Rect Turn(Rect r) { return Lang.Rtl ? new Rect(Whole.Width - r.X - r.Width, r.Y, r.Width, r.Height) : r; }

        public void Go(int to, bool animate)
        {
            index = Math.Max(0, Math.Min(tiles.Count - 1, to));
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile t = tiles[i];
                int slot = SlotOf(i), was = t.Slot;
                t.Slot = slot;
                t.SeenTo = slot == Tile.Hidden ? 0 : 1;
                if (slot != Tile.Hidden) t.To = RectOf(slot);
                else if (was == Tile.Hidden) t.To = t.Now;
                if (was == Tile.Hidden && t.Seen < 0.02 && slot != Tile.Hidden) t.Now = Smaller(t.To); // it comes up in its place
                t.From = t.Now;
                t.SeenFrom = t.Seen;
                if (!animate) { t.Now = t.To; t.Seen = t.SeenTo; }
                Want(t, slot);
            }
            if (!animate) { Stop(); InvalidateVisual(); return; }
            fresh = true;
            if (!moving) { moving = true; CompositionTarget.Rendering += Step; }
        }

        static Rect Smaller(Rect r) { r.Inflate(-r.Width * 0.06, -r.Height * 0.06); return r; }

        void Stop() { if (!moving) return; moving = false; CompositionTarget.Rendering -= Step; }

        void Step(object o, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (fresh) { fresh = false; started = now; }
            double k = Math.Min(1, (now - started).TotalMilliseconds / Ms), s = 1 - Math.Pow(1 - k, 3);
            foreach (Tile t in tiles)
            {
                t.Now = new Rect(Mix(t.From.X, t.To.X, s), Mix(t.From.Y, t.To.Y, s), Mix(t.From.Width, t.To.Width, s), Mix(t.From.Height, t.To.Height, s));
                t.Seen = Mix(t.SeenFrom, t.SeenTo, s);
            }
            InvalidateVisual();
            if (k >= 1) Stop();
        }

        static double Mix(double a, double b, double k) { return a + (b - a) * k; }

        void Want(Tile t, int slot)
        {
            double sharp = Math.Max(1, BigPicture.ScreenHeight / 1080.0);
            if (t.Cover == null) return;
            if (!t.Asked)
            {
                t.Asked = true;
                Images.Load(t.Cover, (int)(W * 1.15 * sharp), b => { if (b == null) return; t.Small = b; Shape(t, b); t.SmallFill = Fill(b); if (t.Seen > 0) InvalidateVisual(); });
            }
            if (Math.Abs(slot) > 1 || t.AskedBig) return;
            t.AskedBig = true;
            Images.Load(t.Cover, (int)((2 * W + G) * 1.1 * sharp), b => { if (b == null) return; t.Big = b; t.BigFill = Fill(b); if (t.Seen > 0) InvalidateVisual(); });
        }

        static ImageBrush Fill(BitmapSource b)
        {
            ImageBrush f = new ImageBrush(b) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }; // the name is mostly at the top
            f.Freeze();
            return f;
        }

        /// <summary>A picture of quite another shape is shown whole, on a wash of its own colours.</summary>
        static void Shape(Tile t, BitmapSource b)
        {
            double shape = (double)b.PixelHeight / b.PixelWidth, want = H / W;
            t.Whole = Math.Min(shape / want, want / shape) < 0.82;
            if (!t.Whole || t.Cover.EndsWith("_icon.png")) return;
            double k = 48.0 / b.PixelWidth;
            t.Wash = new ImageBrush(Backdrop.Soften(new TransformedBitmap(b, new ScaleTransform(k, k)))) { Stretch = Stretch.Fill };
            t.Wash.Freeze();
        }

        public void Lit(bool on) { if (on == lit) return; lit = on; InvalidateVisual(); }

        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (tiles.Count == 0) return;
            for (int i = 0; i < tiles.Count; i++) if (i != index && tiles[i].Seen > 0.004) Draw(d, tiles[i], i);
            Draw(d, tiles[index], index);
        }

        void Draw(DrawingContext d, Tile t, int n)
        {
            Rect r = t.Now;
            if (r.Width < 2) return;
            bool open = n == index;
            double k = Math.Max(0, Math.Min(1, (r.Width - W) / (W + G))); // how far it is open
            bool faint = t.Seen < 0.996;
            if (faint) d.PushOpacity(t.Seen);
            for (int i = 1; i <= 6; i++)
            {
                Rect s = r;
                s.Offset(0, 6 + 8 * k);
                s.Inflate(i * (2.6 + 2.4 * k) - 4, i * (2.6 + 2.4 * k) - 4);
                d.DrawRoundedRectangle(open ? Deep : Shade, null, s, Round + i * 3, Round + i * 3);
            }
            if (k > 0.01 || n == over)
            {
                Rect f = r;
                double wide = Math.Max(n == over && !open ? 4 : 0, 7 * k);
                f.Inflate(wide, wide);
                d.DrawRoundedRectangle(lit || !open ? Frame : Calm, null, f, Round + wide, Round + wide);
            }
            bool icon = t.Cover != null && t.Cover.EndsWith("_icon.png");
            if (t.Small == null || icon) Plain(d, t, r, icon);
            else if (t.Whole)
            {
                d.DrawRoundedRectangle(t.Wash, null, r, Round, Round);
                d.DrawRoundedRectangle(Dim, null, r, Round, Round);
                BitmapSource b = t.Big != null && r.Width > W * 1.2 ? t.Big : t.Small;
                double g = Math.Min(r.Width / b.PixelWidth, r.Height / b.PixelHeight), w = b.PixelWidth * g, h = b.PixelHeight * g;
                d.DrawImage(b, new Rect(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h));
            }
            else d.DrawRoundedRectangle(t.BigFill != null && r.Width > W * 1.2 ? t.BigFill : t.SmallFill, null, r, Round, Round);
            if (faint) d.Pop();
        }

        /// <summary>No cover: an icon or a sign with the name under it, on white.</summary>
        void Plain(DrawingContext d, Tile t, Rect r, bool icon)
        {
            d.DrawRoundedRectangle(Card, null, r, Round, Round);
            double k = r.Width / W;
            d.PushTransform(new MatrixTransform(k, 0, 0, k, r.X, r.Y));
            if (icon && t.Small != null)
            {
                BitmapSource b = t.Big != null && k > 1.2 ? t.Big : t.Small;
                double g = Math.Min(104.0 / b.PixelWidth, 104.0 / b.PixelHeight), w = b.PixelWidth * g, h = b.PixelHeight * g;
                d.DrawImage(b, new Rect((W - w) / 2, 98 - h / 2, w, h));
            }
            else if (t.Icon != null)
            {
                FormattedText sign = Words(t.Icon, Ui.Icons, 52, W, 1);
                d.DrawText(sign, new Point(0, 72));
            }
            FormattedText name = Words(Lang.Name(t.Title), Ui.Semi, 20, W - 28, 3);
            name.SetFontWeight(FontWeights.SemiBold);
            bool alone = !icon && t.Icon == null;
            d.DrawText(name, new Point(14, alone ? (H - name.Height) / 2 : 172));
            d.Pop();
        }

        static FormattedText Words(string s, FontFamily f, double size, double wide, int lines)
        {
            return new FormattedText(s ?? "", CultureInfo.InvariantCulture, Lang.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, new Typeface(f, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Ui.White, 1.0) { MaxTextWidth = wide, MaxLineCount = lines, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis };
        }
    }
}
