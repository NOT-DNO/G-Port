using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// What is behind every page of the Horizon theme: the game's own picture in the last light of the day, and one arc of light.
namespace GVault
{
    /// <summary>Where on the page a picture lies, and how it fades out. Measured on a page of 1920 x 1080.</summary>
    public class Vista
    {
        public string Name;
        public double X, Y, W, H;
        public double Aim = 0.5, High = 0.4;       // where the liveliest part goes; how much is cut off at the top
        public double Full;                        // comes from nothing at the left edge to whole here
        public double Stay = 1, Gone = 1;          // whole up to here, nothing from there on, to the right
        public double Low = 1, Out = 1;            // the same, downwards
        public double Strong = 1;
        public double Head;                        // fades towards the top, over this much: there may be writing in it, and the menu stands there
        public double Trim;                        // so much of each edge of the picture is left out: pictures of the news often have a frame
        public int Soft;                           // out of focus, this far
        public bool Shade;                         // darker at the left, for words
        public double Roof = 130, Foot;            // dark behind the bar, and behind the keys
        public bool Bare;                          // Tiles: only the picture far out of focus, none in a tile
        public double Round;                       // Tiles: the corners of the tile it lies in
        public bool Film;                          // a game's video may play in place of the picture
        // Still water: the page has its shore at the lower edge of the picture.
        public bool Calm;
        public double Dim;                         // so much darker
        public int Side;                           // dark for words at the left (-1), or for the covers at the right (1)
        public Func<Ray> Line = () => null;

        static Vista Shore(string name, double line, double aim, double dim, int side = 0, bool film = false) { return new Vista { Name = "Water" + name, W = 1920, H = line, Aim = aim, High = 0.38, Dim = dim, Side = side, Film = film, Calm = true }; }

        /// <summary>The fade of the picture's left side, for the video; null if it has none.</summary>
        public Brush Veil(bool flip)
        {
            if (Full <= 0) return null;
            GradientStopCollection g = new GradientStopCollection();
            for (int i = 0; i <= 12; i++) g.Add(new GradientStop(Color.FromArgb((byte)(255 * Smooth(i / 12.0) * Strong), 0, 0, 0), Full * i / 12));
            LinearGradientBrush b = new LinearGradientBrush(g, new Point(flip ? 1 : 0, 0), new Point(flip ? 0 : 1, 0));
            b.Freeze();
            return b;
        }

        public static readonly Vista
            WaterGames = Shore("Games", 880, 0.68, 0, -1, true), WaterHub = Shore("Hub", 850, 0.66, 0.06, -1), WaterLibrary = Shore("Library", 1080, 0.5, 0.55), WaterStore = Shore("Store", 690, 0.5, 0.42), WaterApps = Shore("Apps", 470, 0.5, 0.66),
            WaterSearch = Shore("Search", 690, 0.5, 0.58), WaterPage = Shore("Page", 700, 0.66, 0, -1, true), WaterSettings = Shore("Settings", 430, 0.5, 0.72),
            WaterFar = new Vista { Name = "WaterFar", W = 1920, H = 1080, High = 0.3, Soft = 40, Strong = 0.55, Calm = true },
            Mist = new Vista { Name = "Mist", W = 1920, H = 1080, Bare = true },
            TilePage = new Vista { Name = "TilePage", X = 578, Y = 112, W = 1278, H = 680, Aim = 0.5, High = 0.3, Round = 24, Film = true },
            Games = new Vista { Name = "Games", X = 400, Y = -40, W = 1520, H = 1160, Aim = 0.47, High = 0.4, Full = 0.5, Foot = 1, Film = true },
            Hub = new Vista { Name = "Hub", X = 0, Y = -40, W = 1360, H = 900, Aim = 0.5, High = 0.4, Stay = 0.6, Low = 0.66, Out = 0.98, Trim = 0.02, Head = 0.15 }, // no higher than a picture of the news can fill
            Library = new Vista { Name = "Library", X = 0, Y = -40, W = 1920, H = 970, Aim = 0.55, High = 0.36, Strong = 0.8, Shade = true, Line = () => Ray.Library },
            Store = new Vista { Name = "Store", X = 420, Y = -40, W = 1500, H = 920, Aim = 0.6, High = 0.3, Full = 0.46, Low = 0.52, Out = 0.98 },
            Game = new Vista { Name = "Game", X = 0, Y = 0, W = 1920, H = 900, High = 0.4, Roof = 150, Film = true, Line = () => Ray.Game },
            Search = new Vista { Name = "Search", X = 0, Y = 0, W = 1920, H = 1080, High = 0.3, Soft = 40, Strong = 0.42 },
            Apps = new Vista { Name = "Apps", X = 0, Y = 0, W = 1920, H = 1080, High = 0.3, Soft = 40, Strong = 0.14 },
            Far = new Vista { Name = "Far", X = 0, Y = 0, W = 1920, H = 1080, High = 0.3, Soft = 40, Strong = 0.3 },
            Settings = new Vista { Name = "Settings", X = 0, Y = 0, W = 1040, H = 1080, Aim = 0.55, Soft = 26, Strong = 0.6, Stay = 0, Gone = 0.92, Roof = 0, Line = () => Ray.Dial };

        /// <summary>On a window of another shape, what touches an edge of the page goes on to the edge of the window. The page itself is in the middle.</summary>
        public Rect On(double wide, double high)
        {
            double x0 = (wide - 1920) / 2, y0 = (high - 1080) / 2;
            double l = X <= 0 ? X : X + x0, t = Y <= 0 ? Y : Y + y0, r = X + W >= 1920 ? X + W + 2 * x0 : X + W + x0, b = Y + H >= 1080 ? Y + H + 2 * y0 : Y + H + y0;
            return new Rect(l, t, r - l, b - t);
        }

        static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        static readonly double[] dither = { 0.03, 0.53, 0.16, 0.66, 0.78, 0.28, 0.91, 0.41, 0.22, 0.72, 0.09, 0.59, 0.97, 0.47, 0.84, 0.34 }; // without it soft fades show steps

        static readonly double[] dark = { 19, 15, 14 }; // blue, green, red

        /// <summary>The picture at its place, in its own colours: nothing is laid over it but the dark where words are. It takes a moment, so never on the thread of the window.</summary>
        /// <param name="flip">The place on the page is mirrored, for a page from right to left. The picture is not.</param>
        public BitmapSource Paint(string path, double wide, double high, double sharp, bool flip)
        {
            Rect to = On(wide, high);
            if (Soft > 0) sharp = 0.125; else sharp = Math.Min(sharp, Math.Max(1, Math.Sqrt(3600000 / (to.Width * to.Height))));
            int w = (int)(to.Width * sharp), h = (int)(to.Height * sharp);
            BitmapSource b;
            using (FileStream m = new FileStream(Upscaler.Better(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                BitmapFrame f = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                double k = Math.Max((double)w / f.PixelWidth, (double)h / f.PixelHeight) / (1 - 2 * Trim);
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
                int rim = (int)(fw * Trim), left = Math.Max(rim, Math.Min(fw - w - rim, (int)(Looks.Liveliest(path) * fw - (flip ? 1 - Aim : Aim) * w)));
                b = new FormatConvertedBitmap(new CroppedBitmap(i, new Int32Rect(Math.Max(0, Math.Min(fw - w, left)), (int)((fh - h) * High), w, h)), PixelFormats.Bgr32, null, 0);
            }
            byte[] a = new byte[w * h * 4];
            b.CopyPixels(a, w * 4, 0);
            if (Soft > 0) Blur(a, w, h, Math.Max(1, (int)Math.Round(Soft / 8.0 * 0.9)));

            double[] across = new double[w], shade = new double[w];
            for (int x = 0; x < w; x++)
            {
                double u = (x + 0.5) / w;
                if (flip) u = 1 - u;
                across[x] = (Full > 0 ? Smooth(u / Full) : 1) * (Gone > Stay || Stay < 1 ? 1 - Smooth((u - Stay) / (Gone - Stay)) : 1) * Strong;
                shade[x] = !Shade ? 0 : u < 0.5 ? 0.69 - 0.58 * u : 0.4 - 0.5 * (u - 0.5);
            }
            Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = 3 }, y =>
            {
                double v = (y + 0.5) / h, down = (Low < 1 ? 1 - Smooth((v - Low) / (Out - Low)) : 1) * (Head > 0 ? 0.06 + 0.94 * Smooth((v - Head * 0.7) / Head) : 1);
                if (down <= 0) { Array.Clear(a, y * w * 4, w * 4); return; }
                double keep = v > 0.55 ? 1 - 0.3 * (v - 0.55) / 0.45 : 1; // a little darker towards the ground
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    double all = across[x] * down;
                    if (all < 0.004) { a[o] = a[o + 1] = a[o + 2] = a[o + 3] = 0; continue; }
                    double tiny = dither[(y & 3) * 4 + (x & 3)], sh = shade[x];
                    for (int c = 0; c < 3; c++)
                    {
                        double z = a[o + c] * keep;
                        z += (dark[c] - z) * sh;
                        z = z * all + tiny;
                        a[o + c] = z <= 0 ? (byte)0 : z >= 255 ? (byte)255 : (byte)z;
                    }
                    byte t = (byte)Math.Min(255, 255 * all + tiny);
                    a[o + 3] = t;
                    if (a[o] > t) a[o] = t;
                    if (a[o + 1] > t) a[o + 1] = t;
                    if (a[o + 2] > t) a[o + 2] = t;
                }
            });
            BitmapSource s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, a, w * 4);
            s.Freeze();
            return s;
        }

        static double Mix(double a, double b, double t) { return a + (b - a) * t; }

        internal static void Blur(byte[] a, int w, int h, int r)
        {
            Parallel.For(0, 3, n =>
            {
                float[] v = new float[w * h], u = new float[w * h];
                for (int i = 0; i < v.Length; i++) v[i] = a[i * 4 + n];
                for (int pass = 0; pass < 3; pass++) { SoftPage.Box(v, u, w, h, 1, w, r); SoftPage.Box(u, v, h, w, w, 1, r); }
                for (int i = 0; i < v.Length; i++) a[i * 4 + n] = (byte)Math.Max(0, Math.Min(255, v[i] + 0.5f));
            });
        }

        /// <summary>The dark sky where there is no picture.</summary>
        public static BitmapSource Night()
        {
            const int W = 960, H = 540;
            byte[] a = new byte[W * H * 4];
            double[][] c = { new double[] { 38, 31, 28 }, new double[] { 24, 19, 17 }, new double[] { 15, 12, 11 } };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double dx = (x * 2 - 576) / 1100.0, dy = (y * 2 - 432) / 800.0, r = Math.Min(1, Math.Sqrt(dx * dx + dy * dy)), t = r < 0.6 ? r / 0.6 : (r - 0.6) / 0.4;
                    int k = r < 0.6 ? 0 : 1, o = (y * W + x) * 4;
                    for (int n = 0; n < 3; n++) a[o + n] = (byte)(Mix(c[k][n], c[k + 1][n], t) + dither[(y & 3) * 4 + (x & 3)]);
                    a[o + 3] = 255;
                }
            BitmapSource s = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, a, W * 4);
            s.Freeze();
            return s;
        }
    }

    /// <summary>One shape of the arc of light: its line, and how the light runs along it.</summary>
    public class Ray
    {
        public const int N = 121;
        public Point[] Dots = new Point[N];
        public Point From, To;                                  // the light goes from here to there
        public double[] Where = new double[4], Pale = new double[4], Strong = new double[4]; // four places: how near to white, and how bright
        public double Thick = 2.6;
        public double Ground;                                   // 1: everything under it is dark earth

        public static readonly Ray
            Library = Curve(-500, 2420, HorizonY).Level(0, 1920).Over(),
            Game = Curve(-500, 2420, DomeY).Level(0, 1920).Over(),
            Dial = Round(-300, 580, 800, -64, 64).Shine(new Point(0, -220), new Point(0, 1380), new[] { 0.205, 0.5, 0.5, 0.795 }, new[] { 0.3, 0.6, 0.6, 0.3 }, new double[] { 0, 1, 1, 0 });

        /// <summary>The horizon the games of the library stand on.</summary>
        public static double HorizonY(double x) { return 842 + (x - 960) * (x - 960) / 24000; }
        /// <summary>The hill under a game's own page.</summary>
        public static double DomeY(double x) { return 705 + (x - 960) * (x - 960) / 6896.6; }

        /// <summary>Under the open shelf of the apps.</summary>
        public static Ray Shelf(double y) { return Line(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M102,{0} Q960,{1} 1818,{0}", y, y - 26)).Level(102, 1818); }
        /// <summary>Above the offers of the store, when nothing is cheaper.</summary>
        public static Ray Flat(double y) { return Line(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M102,{0} Q960,{1} 1818,{0}", y, y - 18)).Level(102, 1818); }
        /// <summary>Part of a ring, clockwise from the top.</summary>
        public static Ray Ring(double x, double y, double r, double part)
        {
            Ray a = Round(x, y, r, -90, -90 + 360 * Math.Max(0.01, Math.Min(0.999, part)));
            a.Shine(new Point(x - r, y - r), new Point(x + r, y + r), new[] { 0, 0.4, 0.7, 1 }, new[] { 0.7, 0.5, 0.2, 0 }, new double[] { 1, 1, 1, 1 });
            a.Thick = 6;
            return a;
        }

        static Ray Curve(double from, double to, Func<double, double> y)
        {
            Ray r = new Ray();
            for (int i = 0; i < N; i++) { double x = from + (to - from) * i / (N - 1); r.Dots[i] = new Point(x, y(x)); }
            return r;
        }

        static Ray Round(double x, double y, double r, double from, double to)
        {
            Ray a = new Ray();
            for (int i = 0; i < N; i++) { double t = (from + (to - from) * i / (N - 1)) * Math.PI / 180; a.Dots[i] = new Point(x + r * Math.Cos(t), y + r * Math.Sin(t)); }
            return a;
        }

        /// <summary>A drawn line, as points at equal distances.</summary>
        static Ray Line(string data)
        {
            List<Point> all = new List<Point>();
            foreach (PathFigure f in Geometry.Parse(data).GetFlattenedPathGeometry(0.02, ToleranceType.Absolute).Figures)
            {
                all.Add(f.StartPoint);
                foreach (PathSegment s in f.Segments)
                {
                    PolyLineSegment p = s as PolyLineSegment;
                    LineSegment l = s as LineSegment;
                    if (p != null) all.AddRange(p.Points); else if (l != null) all.Add(l.Point);
                }
            }
            double[] at = new double[all.Count];
            for (int i = 1; i < at.Length; i++) at[i] = at[i - 1] + (all[i] - all[i - 1]).Length;
            Ray r = new Ray();
            int k = 1;
            for (int i = 0; i < N; i++)
            {
                double want = at[at.Length - 1] * i / (N - 1);
                while (k < at.Length - 1 && at[k] < want) k++;
                double part = at[k] - at[k - 1] < 1e-9 ? 0 : (want - at[k - 1]) / (at[k] - at[k - 1]);
                r.Dots[i] = all[k - 1] + (all[k] - all[k - 1]) * Math.Max(0, Math.Min(1, part));
            }
            return r;
        }

        Ray Shine(Point from, Point to, double[] where, double[] pale, double[] strong) { From = from; To = to; Where = where; Pale = pale; Strong = strong; return this; }
        Ray Level(double from, double to) { return Shine(new Point(from, 0), new Point(to, 0), new[] { 0, 0.5, 0.5, 1 }, new[] { 0, 0.8, 0.8, 0 }, new[] { 0.1, 1, 1, 0.1 }); }
        Ray Over() { Ground = 1; return this; }

        /// <summary>The same line without light.</summary>
        public Ray Gone() { Ray r = Between(this, this, 0); r.Strong = new double[4]; r.Ground = 0; return r; }

        public static Ray Between(Ray a, Ray b, double t)
        {
            Ray r = new Ray { Thick = a.Thick + (b.Thick - a.Thick) * t, Ground = a.Ground + (b.Ground - a.Ground) * t, From = a.From + (b.From - a.From) * t, To = a.To + (b.To - a.To) * t };
            for (int i = 0; i < N; i++) r.Dots[i] = a.Dots[i] + (b.Dots[i] - a.Dots[i]) * t;
            for (int i = 0; i < 4; i++) { r.Where[i] = a.Where[i] + (b.Where[i] - a.Where[i]) * t; r.Pale[i] = a.Pale[i] + (b.Pale[i] - a.Pale[i]) * t; r.Strong[i] = a.Strong[i] + (b.Strong[i] - a.Strong[i]) * t; }
            return r;
        }
    }

    /// <summary>The arc of light: from page to page it bends into its next shape. Games, the hub and search have none; the user did not like it over the pictures.</summary>
    public class Arc : FrameworkElement
    {
        static readonly Color Earth = Color.FromRgb(14, 15, 19);
        static readonly double[] wide = { 33, 26, 20, 14.5, 10, 6.5 }, faint = { 0.012, 0.018, 0.027, 0.036, 0.045, 0.05 }; // its glow, thin and close to it
        Ray from, to, now;
        TimeSpan began;
        bool fresh, moving;
        double length;

        public bool Still { get { return !moving; } }
        public Ray Goal { get { return to; } }

        public Arc()
        {
            IsHitTestVisible = false;
            Unloaded += delegate { Stop(); };
        }

        /// <summary>Bends into this shape. Null: it goes out where it is.</summary>
        public void Go(Ray r, int ms)
        {
            if (r == null) { if (now == null) return; r = to.Strong.All(s => s == 0) ? to : to.Gone(); }
            if (r == to) return;
            to = r;
            if (now == null) now = r.Gone();
            if (ms <= 0 || !IsVisible) { now = to; Stop(); InvalidateVisual(); return; }
            from = now;
            length = ms;
            fresh = true;
            if (moving) return;
            moving = true;
            CacheMode = null;
            CompositionTarget.Rendering += Frame;
        }

        void Stop()
        {
            if (moving) CompositionTarget.Rendering -= Frame;
            moving = false;
            if (to != null) now = to;
        }

        void Frame(object o, EventArgs e)
        {
            TimeSpan t = ((RenderingEventArgs)e).RenderingTime;
            if (fresh) { began = t; fresh = false; }
            double p = Math.Min(1, (t - began).TotalMilliseconds / length);
            if (p >= 1) { Stop(); CacheMode = new BitmapCache(); }
            else now = Ray.Between(from, to, p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(2 - 2 * p, 3) / 2);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            if (now == null) return;
            double w = ActualWidth, h = ActualHeight, x0 = (w - 1920) / 2, y0 = (h - 1080) / 2;
            if (Lang.Rtl) d.PushTransform(new ScaleTransform(-1, 1, w / 2, 0));
            d.PushTransform(new TranslateTransform(x0, y0));
            if (now.Ground > 0.004)
            {
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext c = g.Open())
                {
                    c.BeginFigure(now.Dots[0], true, true);
                    c.PolyLineTo(now.Dots, false, false);
                    c.LineTo(new Point(now.Dots[Ray.N - 1].X, h + 60), false, false);
                    c.LineTo(new Point(now.Dots[0].X, h + 60), false, false);
                }
                g.Freeze();
                SolidColorBrush earth = new SolidColorBrush(Ui.Fade(Earth, (byte)(255 * now.Ground)));
                earth.Freeze();
                d.DrawGeometry(earth, null, g);
            }
            if (now.Strong.Any(s => s > 0.004))
            {
                StreamGeometry line = new StreamGeometry();
                using (StreamGeometryContext c = line.Open())
                {
                    c.BeginFigure(now.Dots[0], false, false);
                    c.PolyLineTo(now.Dots, true, true);
                }
                line.Freeze();
                for (int i = 0; i < wide.Length; i++) d.DrawGeometry(null, Stroke(wide[i] + now.Thick, faint[i]), line);
                d.DrawGeometry(null, Stroke(now.Thick, 1), line);
            }
            d.Pop();
            if (Lang.Rtl) d.Pop();
        }

        Pen Stroke(double thick, double strong)
        {
            Color c = Ui.Edge.Color;
            LinearGradientBrush b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = now.From, EndPoint = now.To };
            for (int i = 0; i < 4; i++)
            {
                double p = now.Pale[i];
                b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * Math.Min(1, now.Strong[i] * strong)), (byte)(c.R + (255 - c.R) * p), (byte)(c.G + (255 - c.G) * p), (byte)(c.B + (255 - c.B) * p)), now.Where[i]));
            }
            b.Freeze();
            Pen pen = new Pen(b, thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }
    }

    /// <summary>A small sun on the arc.</summary>
    public class SunDot : FrameworkElement
    {
        readonly double r;
        public SunDot(double radius) { r = radius; IsHitTestVisible = false; CacheMode = new BitmapCache(); }

        protected override void OnRender(DrawingContext d)
        {
            Color c = Ui.Edge.Color;
            RadialGradientBrush b = new RadialGradientBrush();
            double core = 1 / 3.6;
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, 190), core * 0.8));
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, 84), core * 1.6));
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, 26), core * 2.5));
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, 0), 1));
            b.Freeze();
            d.DrawEllipse(b, null, new Point(0, 0), r / core, r / core);
            SolidColorBrush s = new SolidColorBrush(Color.FromRgb((byte)(c.R + (255 - c.R) * 0.82), (byte)(c.G + (255 - c.G) * 0.82), (byte)(c.B + (255 - c.B) * 0.82)));
            s.Freeze();
            d.DrawEllipse(s, null, new Point(0, 0), r, r);
        }
    }

    /// <summary>
    /// Behind every page of the Horizon theme: the dark of the evening, the picture of the selected game in its light, and the arc.
    /// Pictures are made once, beside the window, and then only moved and faded, so the graphics card has little to do.
    /// </summary>
    public class Evening : Grid
    {
        const int Kept = 9, Room = 13 * 1000 * 1000; // pictures, and dots in all of them
        readonly Image night = new Image { Stretch = Stretch.Fill };
        readonly Mist mist = new Mist();
        readonly Border plate = new Border { Background = Tints.Dark, Opacity = 0 }; // the tile while its picture is on its way
        bool tiled, calm;
        // Still water: the picture with its shade, which the water shows again, and the water under it.
        readonly Grid scene = new Grid();
        readonly Rectangle dim = new Rectangle { Fill = Ui.Solid(255, 5, 7, 10), Opacity = 0 }, veil = new Rectangle { Fill = Still() }, side = new Rectangle();
        readonly Canvas sea = new Canvas { Visibility = Visibility.Collapsed };
        readonly Water water;
        readonly Rectangle deep = new Rectangle { Fill = Shoreline.Deep }, shoreline = Shoreline.Line(1920);
        static readonly Brush Base = Ui.Solid(255, 5, 7, 10), Left = Shoreline.Across(222, 0, 178, 0.22, 80, 0.42, 0, 0.62), Right = Shoreline.Across(0, 0.36, 120, 0.58, 225, 0.82), LeftFlip = Shoreline.Across(0, 0.38, 80, 0.58, 178, 0.78, 222, 1), RightFlip = Shoreline.Across(225, 0.18, 120, 0.42, 0, 0.64);
        static Brush Still()
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            double[] at = { 0, 0.14, 0.32, 0.7, 1 };
            byte[] a = { 205, 105, 0, 0, 110 };
            for (int i = 0; i < 5; i++) b.GradientStops.Add(new GradientStop(Color.FromArgb(a[i], 5, 7, 10), at[i]));
            b.Freeze();
            return b;
        }
        internal Water Sea { get { return water; } }
        /// <summary>For the self-test: whose picture is out of focus behind the tiles.</summary>
        public string Far { get { return mist.Path; } }
        readonly Canvas place = new Canvas(), stills = new Canvas();
        readonly Reel reel;
        internal Reel Reel { get { return reel; } }
        /// <summary>Another page, with a place for the video or without.</summary>
        internal Action Turned;
        readonly Image[] pictures = { new Image { Opacity = 0 }, new Image { Opacity = 0 } };
        readonly TranslateTransform[] drift = { new TranslateTransform(), new TranslateTransform() };
        readonly ScaleTransform breath = new ScaleTransform(1, 1);
        readonly Rectangle roof, foot;
        readonly Arc light = new Arc();
        readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
        readonly Dictionary<string, BitmapSource> made = new Dictionary<string, BitmapSource>();
        readonly List<string> order = new List<string>(); // least lately used first
        readonly HashSet<string> making = new HashSet<string>();
        static readonly object one = new object();
        List<string> ahead = new List<string>();
        Vista on = Vista.Games;
        string wanted;
        int front;
        bool running, breathing;
        /// <summary>Where the next picture comes from: 1 from below, -1 from above.</summary>
        public int Way = 1;

        /// <summary>The picture that is there now, for the self-test; null while it changes.</summary>
        public string Seen { get; private set; }
        public Vista Shape { get { return on; } }
        public Arc Light { get { return light; } }

        public Evening()
        {
            Visibility = Visibility.Collapsed;
            IsHitTestVisible = false;
            ClipToBounds = true;
            Ui.Unmirrored(this);
            RenderOptions.SetBitmapScalingMode(night, BitmapScalingMode.Linear);
            for (int i = 0; i < 2; i++)
            {
                Image p = pictures[i];
                p.Stretch = Stretch.Fill;
                p.RenderTransform = new TransformGroup { Children = { breath, drift[i] } };
                p.RenderTransformOrigin = new Point(0.55, 0.4);
                RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.Linear);
                stills.Children.Add(p);
            }
            place.Children.Add(plate);
            place.Children.Add(stills);
            reel = new Reel(place, stills);
            roof = Band(VerticalAlignment.Top, 130, new[] { 0.8, 0.45, 0 }, new[] { 0, 0.45, 1.0 });
            foot = Band(VerticalAlignment.Bottom, 150, new[] { 0, 0.6, 0.85 }, new[] { 0, 0.55, 1.0 });
            foot.Opacity = 0;
            foreach (UIElement e in new UIElement[] { place, dim, veil, side }) scene.Children.Add(e);
            dim.Visibility = veil.Visibility = side.Visibility = Visibility.Collapsed;
            water = new Water(scene, 0.68, 30);
            foreach (UIElement e in new UIElement[] { water, deep, shoreline }) sea.Children.Add(e);
            foreach (UIElement e in new UIElement[] { night, mist, scene, sea, roof, foot, light }) Children.Add(e);
            SizeChanged += delegate { if (Visibility != Visibility.Visible) return; made.Clear(); order.Clear(); mist.Forget(); string w = wanted; wanted = null; Seen = null; Frame(); if (w != null) Show(w, on); };
            wait.Tick += delegate { wait.Stop(); Begin(wanted); };
        }

        static Rectangle Band(VerticalAlignment v, double high, double[] strong, double[] where)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            for (int i = 0; i < 3; i++) b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * strong[i]), 11, 12, 16), where[i]));
            b.Freeze();
            return new Rectangle { Height = high, VerticalAlignment = v, Fill = b };
        }

        double Wide { get { return ActualWidth < 100 ? 1920 : ActualWidth; } }
        double High { get { return ActualHeight < 100 ? 1080 : ActualHeight; } }

        /// <summary>Another colour for the light.</summary>
        public void SetTheme(Theme t) { light.InvalidateVisual(); }

        /// <summary>This theme is on, or not.</summary>
        /// <param name="tiles">It is the Tiles theme, not Horizon: the page in tiles over the picture far out of focus, and no evening.</param>
        public void Use(bool yes, bool motion, bool tiles = false, bool still = false)
        {
            calm = still;
            Background = calm ? Base : null;
            Water.Moves = yes && calm && motion;
            dim.Visibility = veil.Visibility = side.Visibility = calm ? Visibility.Visible : Visibility.Collapsed;
            if (!calm) { sea.Visibility = Visibility.Collapsed; scene.ClearValue(HeightProperty); scene.VerticalAlignment = VerticalAlignment.Stretch; scene.ClipToBounds = false; }
            tiled = tiles;
            night.Visibility = roof.Visibility = foot.Visibility = light.Visibility = tiles || calm ? Visibility.Hidden : Visibility.Visible;
            mist.Visibility = tiles ? Visibility.Visible : Visibility.Collapsed;
            if (!tiles) { mist.Forget(); place.Clip = null; plate.Opacity = 0; }
            Visibility = yes ? Visibility.Visible : Visibility.Collapsed;
            running = yes && motion;
            if (yes) Frame();
            if (yes && night.Source == null) Net.Later("The evening sky", () => Vista.Night(), b => night.Source = b);
            if (!yes) { Show(null, on); mist.Forget(); made.Clear(); order.Clear(); foreach (Image i in pictures) i.Source = null; }
            Breathe(running);
        }

        /// <summary>Nothing moves while nobody sees it.</summary>
        public void Rest(bool rest) { Breathe(running && !rest); if (calm) Water.Moves = running && !rest; }

        void Breathe(bool yes)
        {
            if (yes == breathing) return;
            breathing = yes;
            if (yes && clocks.Count == 0) foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) clocks.Add(Ui.LoopClock(breath, p, 1, grow, 14));
            else foreach (AnimationClock c in clocks) if (yes) c.Controller.Resume(); else c.Controller.Pause(); // it stays where it is, and goes on from there
        }
        readonly List<AnimationClock> clocks = new List<AnimationClock>();

        /// <summary>The video goes where the picture is.</summary>
        void Frame()
        {
            Rect r = on.On(Wide, High);
            bool flip = Lang.Rtl;
            Vista v = on;
            Rect here = new Rect(flip ? Wide - r.Right : r.Left, r.Top, r.Width, r.Height);
            if (tiled)
            {
                bool box = v.Round > 0;
                if (box) { RectangleGeometry g = new RectangleGeometry(here, v.Round, v.Round); g.Freeze(); place.Clip = g; plate.Width = here.Width; plate.Height = here.Height; Canvas.SetLeft(plate, here.X); Canvas.SetTop(plate, here.Y); }
                plate.BeginAnimation(OpacityProperty, null);
                plate.Opacity = 0;
                if (box) Ui.To(plate, OpacityProperty, 1, 240);
            }
            if (calm)
            {
                bool shore = v.H < 1080 && v.Soft == 0;
                double low = shore ? here.Bottom : High;
                scene.VerticalAlignment = VerticalAlignment.Top;
                scene.ClipToBounds = true;
                scene.Height = low;
                Ui.To(dim, OpacityProperty, v.Dim, 260);
                side.Fill = v.Side == 0 ? null : v.Side < 0 ? flip ? LeftFlip : Left : flip ? RightFlip : Right;
                sea.Visibility = shore ? Visibility.Visible : Visibility.Collapsed;
                if (shore)
                {
                    water.Lay(Wide, low, High - low + 200);
                    Canvas.SetTop(water, low);
                    deep.Width = shoreline.Width = Wide;
                    deep.Height = High - low;
                    Canvas.SetTop(deep, low);
                    Canvas.SetTop(shoreline, low - 1);
                    sea.BeginAnimation(OpacityProperty, null);
                    sea.Opacity = 0;
                    Ui.To(sea, OpacityProperty, 1, 420);
                }
            }
            reel.Lay(v.Name + "|" + r + (flip ? "|rtl" : ""), v.Film, here, got => got(v.Veil(flip)));
        }

        double grow = 1.03;
        /// <summary>How far the picture moves, for the 3D picture of the settings, and how soft it is.</summary>
        public void SetPicture(double far, int blur)
        {
            if (far != grow) { grow = far; foreach (AnimationClock c in clocks) c.Controller.Remove(); clocks.Clear(); if (breathing) { breathing = false; Breathe(true); } }
            place.Effect = blur <= 0 ? null : new System.Windows.Media.Effects.BlurEffect { Radius = 2 * blur, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance };
        }

        string Key(string path, Vista v) { return path + "|" + v.Name + "|" + (int)Wide + "x" + (int)High + (Lang.Rtl ? "|rtl" : ""); }

        /// <summary>The picture in the evening, at its place on this page. The last one goes at once, so it is never seen beside another game's name.</summary>
        public void Show(string path, Vista v)
        {
            Line(v.Line());
            Show2(path, v);
        }

        /// <summary>For a page that bends the arc itself.</summary>
        public void Show(string path, Vista v, Ray line)
        {
            Line(line);
            Show2(path, v);
        }

        public void Line(Ray r) { light.Go(r, running ? 640 : 0); }

        void Show2(string path, Vista v)
        {
            if (path == wanted && v == on) return;
            bool turned = v != on;
            on = v;
            if (tiled) mist.Show(path, Wide, High, running);
            if (turned)
            {
                roof.Height = v.Roof > 0 ? v.Roof : 130;
                Ui.To(roof, OpacityProperty, v.Roof > 0 ? 1 : 0, 300);
                Ui.To(foot, OpacityProperty, v.Foot, 300);
                Frame();
                if (Turned != null) Turned();
            }
            wanted = path;
            Seen = null;
            wait.Stop();
            Off();
            if (path == null) return;
            if (v.Bare) { Seen = path; return; }
            if (made.ContainsKey(Key(path, v))) Appear(path);
            else if (turned) Begin(path); // another page: nobody is hurrying past
            else wait.Start();
        }

        /// <summary>The picture goes; the next one is still on its way.</summary>
        public void Melt()
        {
            wait.Stop();
            wanted = null;
            Seen = null;
            Off();
        }

        void Off()
        {
            if (reel.Over) { pictures[front].BeginAnimation(OpacityProperty, null); pictures[front].Opacity = 0; } // under the video: nobody sees it go
            else Ui.To(pictures[front], OpacityProperty, 0, 210);
            if (running && on.Y < 0) Ui.To(drift[front], TranslateTransform.YProperty, -24 * Way, 280);
        }

        /// <summary>There is a sharper copy of this picture now: it is painted once more, in the same place.</summary>
        public void Sharper(string path)
        {
            if (path == null || Visibility != Visibility.Visible) return;
            if (making.Any(k => k.StartsWith(path + "|"))) { Ui.After(400, () => Sharper(path)); return; } // that one is still the old picture
            foreach (string k in made.Keys.Where(k => k.StartsWith(path + "|")).ToList()) { made.Remove(k); order.Remove(k); }
            if (Seen == path && !on.Bare) Begin(path);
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
        void Ahead() { if (on.Bare) return; string next = ahead.FirstOrDefault(p => !made.ContainsKey(Key(p, on)) && !making.Contains(Key(p, on))); if (next != null) Begin(next); }

        void Begin(string path)
        {
            if (path == null || Visibility != Visibility.Visible) return;
            Vista v = on;
            string key = Key(path, v);
            if (!making.Add(key)) return;
            bool flip = Lang.Rtl;
            double sharp = Math.Max(1, Math.Min(2, Upscaler.LinesOf(path) / 1080.0)), wide = Wide, high = High;
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource b = null;
                lock (one)
                    try { b = v.Paint(path, wide, high, sharp, flip); }
                    catch (Exception e) { Log.Error("Evening light on " + path, e); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    making.Remove(key);
                    if (b != null)
                    {
                        made[key] = b;
                        order.Remove(key);
                        order.Add(key);
                        while (order.Count > Kept || (order.Count > 2 && made.Values.Sum(x => x.PixelWidth * x.PixelHeight) > Room)) { Tidy.Gone(made[order[0]]); made.Remove(order[0]); order.RemoveAt(0); }
                    }
                    if (path == wanted && v == on && Seen == null) { if (b != null && made.ContainsKey(Key(path, v))) Appear(path); }
                    else if (path == Seen && v == on && b != null) Refine(b);
                    else if (b != null) Ahead();
                }));
            });
        }

        /// <summary>The same picture, but sharper: it comes softly over the other, in the same place.</summary>
        void Refine(BitmapSource b)
        {
            Image old = pictures[front], now = pictures[1 - front];
            if (reel.Over || old.Opacity < 0.9) { old.Source = b; return; }
            front = 1 - front;
            int mine = front;
            now.BeginAnimation(OpacityProperty, null);
            now.Opacity = 0;
            now.Width = old.Width;
            now.Height = old.Height;
            Canvas.SetLeft(now, Canvas.GetLeft(old));
            Canvas.SetTop(now, Canvas.GetTop(old));
            drift[front].BeginAnimation(TranslateTransform.YProperty, null);
            drift[front].Y = 0;
            now.Source = b;
            Panel.SetZIndex(now, 1);
            Panel.SetZIndex(old, 0);
            Ui.To(now, OpacityProperty, 1, 300, 0, () => { if (front != mine) return; old.BeginAnimation(OpacityProperty, null); old.Opacity = 0; });
        }

        void Appear(string path)
        {
            string key = Key(path, on);
            Seen = path;
            order.Remove(key);
            order.Add(key);
            front = 1 - front;
            Image now = pictures[front];
            now.BeginAnimation(OpacityProperty, null);
            now.Opacity = 0;
            Rect r = on.On(Wide, High);
            now.Width = r.Width;
            now.Height = r.Height;
            Canvas.SetLeft(now, Lang.Rtl ? Wide - r.Right : r.Left);
            Canvas.SetTop(now, r.Top);
            now.Source = made[key];
            Panel.SetZIndex(now, 1);
            Panel.SetZIndex(pictures[1 - front], 0);
            Ui.To(now, OpacityProperty, 1, running ? 520 : 250);
            drift[front].BeginAnimation(TranslateTransform.YProperty, null);
            drift[front].Y = running && on.Y < 0 ? 34 * Way : 0;
            if (running && on.Y < 0) Ui.To(drift[front], TranslateTransform.YProperty, 0, 900);
            Ahead();
        }

        /// <summary>For the self-test: how much there is to see of a picture that is not the wanted one, 0 to 1.</summary>
        public double Old { get { return pictures[1 - front].Opacity; } }
    }

    /// <summary>The names of games as their makers drew them, without the empty space around.</summary>
    public static class Logos
    {
        static readonly Dictionary<string, BitmapSource> known = new Dictionary<string, BitmapSource>();
        static readonly List<string> order = new List<string>();

        static string Of(Game g) { return g == null || g.TitleEdited || string.IsNullOrEmpty(g.Logo) || !File.Exists(g.Logo) ? null : g.Logo; }

        /// <summary>Null if there is none. Answers at once if it is known.</summary>
        public static void Load(Game g, Action<BitmapSource> done)
        {
            string path = Of(g);
            BitmapSource b;
            if (path == null) { done(null); return; }
            if (known.TryGetValue(path, out b)) { done(b); return; }
            Net.Later("Logo", () => Read(path), x =>
            {
                if (!known.ContainsKey(path))
                {
                    known[path] = x;
                    order.Add(path);
                    if (order.Count > 24) { known.Remove(order[0]); order.RemoveAt(0); }
                }
                done(x);
            });
        }

        static BitmapSource Read(string path)
        {
            BitmapImage i = new BitmapImage();
            using (MemoryStream m = new MemoryStream(File.ReadAllBytes(path)))
            {
                int real = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0].PixelWidth;
                m.Position = 0;
                i.BeginInit();
                i.CacheOption = BitmapCacheOption.OnLoad;
                i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                if (real > 1100) i.DecodePixelWidth = 1100;
                i.StreamSource = m;
                i.EndInit();
            }
            FormatConvertedBitmap f = new FormatConvertedBitmap(i, PixelFormats.Pbgra32, null, 0);
            int w = f.PixelWidth, h = f.PixelHeight, l = w, t = h, r = -1, b = -1;
            byte[] a = new byte[w * h * 4];
            f.CopyPixels(a, w * 4, 0);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (a[(y * w + x) * 4 + 3] > 8) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y; }
            if (r < l) return null;
            CroppedBitmap c = new CroppedBitmap(f, new Int32Rect(l, t, r - l + 1, b - t + 1));
            BitmapSource s = new WriteableBitmap(c);
            s.Freeze();
            return s;
        }
    }
}
