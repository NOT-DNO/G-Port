using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace GStudio
{
    /// <summary>Shizuka at night, with her lantern: it swings and flickers, and its light falls on her. The drawing is 2560 x 1440, cut into layers, which are in the folder of the theme.</summary>
    class LanternFigure : FrameworkElement
    {
        const double K = .75, Right = 2450 * K, HX = .84 * 2588 + 130, HY = .84 * 782 - 20; // the page is 1920 wide; the lantern's right side; where it hangs
        // Her pictures are large, and she is made anew with every page: one copy of each serves for as long as anything still shows it.
        static readonly Dictionary<string, WeakReference> pics = new Dictionary<string, WeakReference>();
        static BitmapImage Pic(string f) { WeakReference w; BitmapImage b = pics.TryGetValue(f, out w) ? w.Target as BitmapImage : null; if (b == null) pics[f] = new WeakReference(b = Read(f)); return b; }
        static BitmapImage Read(string f) { BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; using (Stream s = GVault.StudioThemes.File(f)) { b.StreamSource = s; b.EndInit(); } b.Freeze(); return b; }

        // the lantern always stays on the page; she is smaller where a page needs more room
        static readonly Dictionary<string, double> size = new Dictionary<string, double> { { "Hub", .76 }, { "Games", .79 }, { "Game page", .77 }, { "Library", .76 }, { "Store", .765 }, { "Apps", .76 }, { "Search", .77 }, { "Settings", .67 } };
        public static double At(string p) { double x; return size.TryGetValue(p, out x) ? x : .79; }

        static readonly List<WeakReference> all = new List<WeakReference>(); static bool moving = true;
        /// <summary>It moves, or rests: nobody sees it, or nothing is to move.</summary>
        public static void Wake(bool on)
        {
            if (moving == on) return; moving = on;
            foreach (WeakReference w in all.ToArray()) { LanternFigure e = w.Target as LanternFigure; if (e == null) all.Remove(w); else if (on) e.Go(); else e.Rest(); }
        }

        /// <summary>Seconds. Everything that moves follows from it.</summary>
        static readonly DependencyProperty Time = DependencyProperty.Register("Time", typeof(double), typeof(LanternFigure), new PropertyMetadata(0.0, (d, e) => ((LanternFigure)d).Show((double)e.NewValue)));
        double from = 3;
        void Go() { DoubleAnimation a = new DoubleAnimation(from, from + 36000, TimeSpan.FromSeconds(36000)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 60); BeginAnimation(Time, a); } // enough for what sways slowly, also on a screen of 240 Hz
        void Rest() { from = (double)GetValue(Time); if (from < 3) from = 3; BeginAnimation(Time, null); SetValue(Time, from); }

        // the flame is never quite still, and now and then the wind nearly takes it
        static double Hash(double n) { double s = Math.Sin(n * 127.1 + 11.7) * 43758.5453; return s - Math.Floor(s); }
        static double Noise(double x) { double i = Math.Floor(x), f = x - i, u = f * f * (3 - 2 * f); return Hash(i) * (1 - u) + Hash(i + 1) * u; }
        internal static double Flame(double t)
        {
            double l = .90 + .20 * (Noise(t * 1.4) - .5) + .20 * (Noise(t * 8 + 50) - .5), i = Math.Floor(t / 5.5), at = 1 + 3 * Hash(i + 300), s = t - i * 5.5 - at, lasts = .5 + .5 * Hash(i + 500);
            if (s > 0 && s < lasts) l *= 1 - Math.Sin(Math.PI * s / lasts) * (.30 + .42 * Noise(t * 17 + 90)); return Math.Max(.22, Math.Min(1, l));
        }
        static double Wind(double t) { return .85 + .25 * Math.Sin(t * .31) + .14 * Math.Sin(t * .73 + 1); }
        static double Sway(double t) { return (4.4 * Math.Sin(t * 1.42) + 1.3 * Math.Sin(t * .83 + 1)) * (.80 + .2 * Wind(t)); }

        readonly RotateTransform swing = new RotateTransform(0, HX * K, HY * K), tassel = new RotateTransform(0, HX * K, (HY + .84 * 440) * K);
        readonly ScaleTransform breath = new ScaleTransform(1, 1, 0, 1080), glowing = new ScaleTransform(1, 1, 375, 375);
        readonly TranslateTransform glowAt = new TranslateTransform();
        readonly List<UIElement> lit = new List<UIElement>(); readonly List<Cloth> cloth = new List<Cloth>(); readonly List<UIElement> stars = new List<UIElement>();
        readonly List<Tuple<TranslateTransform, RotateTransform>> birds = new List<Tuple<TranslateTransform, RotateTransform>>(); readonly List<TranslateTransform> snow = new List<TranslateTransform>();
        UIElement glow;

        void Show(double t)
        {
            double l = Flame(t), a = Sway(t), r = a * Math.PI / 180, far = .84 * 262 * K; swing.Angle = a; tassel.Angle = Sway(t - .32) * 1.9 - a;
            breath.ScaleY = 1 - 2.4 * Math.Sin(t * 1.25) / 1440; glowAt.X = -Math.Sin(r) * far; glowAt.Y = (Math.Cos(r) - 1) * far; glowing.ScaleX = glowing.ScaleY = .90 + .12 * l; glow.Opacity = Math.Min(1, .22 + .86 * l);
            foreach (UIElement e in lit) e.Opacity = l; foreach (Cloth c in cloth) c.At(t);
            for (int i = 0; i < stars.Count; i++) stars[i].Opacity = .5 + .5 * Math.Sin(t * (.9 + i * .55) + i * 2.1);
            for (int i = 0; i < birds.Count; i++) { birds[i].Item1.X = 13 * Math.Sin(t * (.42 - i * .05) + i * 2.1); birds[i].Item1.Y = 6 * Math.Sin(t * (.71 - i * .07) + i * 1.3); birds[i].Item2.Angle = 2.5 * Math.Sin(t * .7 + i * 2); }
            for (int i = 0; i < snow.Count; i++) { double z = i / (snow.Count - 1.0), x = -t * (11 + 20 * z) + (8 + 12 * z) * Math.Sin(t * (.5 + i * .13) + i), y = t * (20 + 42 * z); snow[i].X = x - Math.Floor(x / 1920) * 1920 - 1920; snow[i].Y = y - Math.Floor(y / 1080) * 1080 - 1080; }
        }

        static Image Put(Panel c, string file, double x, double y, double w, double h)
        {
            Image i = new Image { Source = Pic(file), Width = w * K, Height = h * K, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(i, x * K); Canvas.SetTop(i, y * K); c.Children.Add(i); return i;
        }
        void Lit(Panel c, string file, double x, double y, double w, double h) { Put(c, file + " dark.png", x, y, w, h); lit.Add(Put(c, file + ".png", x, y, w, h)); }
        void Soft(Panel c, string file, bool hair, double x, double y, double w, double h) { Image i = Put(c, file, x, y, w, h); Cloth m = new Cloth((BitmapSource)i.Source, hair, 5); i.Effect = m; cloth.Add(m); }
        static void Turned(FrameworkElement e) { e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = new ScaleTransform(-1, 1); }
        static Canvas Group(Canvas c, ScaleTransform s, double w)
        {
            TransformGroup g = new TransformGroup(); g.Children.Add(new TranslateTransform(-Right, -1080)); g.Children.Add(s); g.Children.Add(new TranslateTransform(w, 1080)); Canvas n = new Canvas { RenderTransform = g }; c.Children.Add(n); return n;
        }

        public static FrameworkElement Make(Player p, out ScaleTransform zoom)
        {
            Canvas c = new Canvas { Width = 1920, Height = 1080, ClipToBounds = true, IsHitTestVisible = false }; LanternFigure f = new LanternFigure(); zoom = new ScaleTransform(At(p.Place), At(p.Place)); bool rtl = World.Now.Rtl; const double side = 1888;
            Put(c, "sky.jpg", 0, 0, 2560, 1440); foreach (string s in new[] { "stars1.png", "stars2.png" }) f.stars.Add(Put(c, s, 0, 0, 2560, 1440));
            Image word = Put(c, "word.png", 2190, 84, 320, 320); // the word and her name stand in the free sky, never under what one reads
            Canvas back = Group(c, zoom, side); Image moon = Put(back, "moon.png", 1092, 0, 1116, 1058); LinearGradientBrush fade = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, new Point(0, 0), new Point(0, .08)); fade.Freeze(); moon.OpacityMask = fade; Put(back, "ring.png", 1160, 16, 990, 980);
            Put(c, "hills.png", 0, 916, 2560, 524);
            Canvas front = Group(c, zoom, side), her = new Canvas { RenderTransform = f.breath }; front.Children.Add(her);
            Image glow = Put(her, "glow.png", HX - 500, HY + .84 * 262 - 500, 1000, 1000); TransformGroup g = new TransformGroup(); g.Children.Add(f.glowing); g.Children.Add(f.glowAt); glow.RenderTransform = g; f.glow = glow;
            f.Soft(her, "hair.png", true, 1664 - 40, 440, 332 + 80, 562); f.Lit(her, "coat", 1252, 750, 946, 690); Put(her, "face.png", 1388, 478, 366, 354); f.Soft(her, "front.png", true, 1400 - 40, 404, 422 + 80, 552); f.Lit(her, "stick", 1304, 594, 1060, 654);
            Canvas lamp = new Canvas { RenderTransform = f.swing }; her.Children.Add(lamp); Put(lamp, "tassel.png", 2284, 1000, 38, 104).RenderTransform = null;
            Image tail = (Image)lamp.Children[0]; lamp.Children.Clear(); Canvas hang = new Canvas { RenderTransform = f.tassel }; hang.Children.Add(tail); lamp.Children.Add(hang);
            Image low = Put(lamp, "lantern dark.png", 2158, 638, 292, 374), high = Put(lamp, "lantern.png", 2158, 638, 292, 374); f.lit.Add(high);
            f.Soft(her, "tail.png", false, 1570 - 706 * .76, 754 - 60, 706 * .76, 354 + 120); f.Lit(her, "scarf", 1428, 650, 398, 266); f.Lit(her, "hat", 1206, 142, 894, 414); Put(her, "sleeve.png", 1442, 1032, 494, 408); Put(her, "hand.png", 1378, 1102, 190, 224);
            int n = 0; foreach (double[] r in new[] { new[] { 1128.0, 84, 180, 118 }, new[] { 1122.0, 262, 114, 54 }, new[] { 1290.0, 6, 88, 76 } })
            {
                Image b = Put(front, "bird" + ++n + ".png", r[0], r[1], r[2], r[3]); TranslateTransform t = new TranslateTransform(); RotateTransform o = new RotateTransform(0, r[2] * K / 2, r[3] * K / 2); TransformGroup m = new TransformGroup(); m.Children.Add(o); m.Children.Add(t); b.RenderTransform = m; f.birds.Add(Tuple.Create(t, o));
            }
            Image name = Put(c, "name.png", 2456, 440, 50, 175);
            foreach (string s in new[] { "snow1.png", "snow2.png", "snow3.png" })
            {
                ImageBrush b = new ImageBrush(Pic(s)) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1920, 1080), Stretch = Stretch.Fill }; b.Freeze(); TranslateTransform t = new TranslateTransform(); f.snow.Add(t);
                c.Children.Add(new Rectangle { Width = 3840, Height = 2160, Fill = b, RenderTransform = t });
            }
            if (rtl) { c.FlowDirection = FlowDirection.LeftToRight; Turned(c); foreach (Image i in new[] { word, name, low, high }) Turned(i); } // she stands on the other side; what is written can still be read
            c.Children.Add(f); f.Show(3); f.SetValue(Time, 3.0);
            if (p.Live) { c.Loaded += delegate { all.RemoveAll(w => !w.IsAlive || w.Target == f); all.Add(new WeakReference(f)); if (moving) f.Go(); }; c.Unloaded += delegate { f.Rest(); all.RemoveAll(w => w.Target == f); }; }
            c.Tag = f; return c;
        }
    }
}
