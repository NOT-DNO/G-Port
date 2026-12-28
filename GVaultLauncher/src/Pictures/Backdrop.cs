using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace GVault
{
    public enum Scene { Waves, Streaks }

    /// <summary>
    /// The moving background: silk waves or streaks of light in the theme's colours, with the selected
    /// game's picture over them. Shapes are drawn once, cached as pictures and only slid around,
    /// so the graphics card does the work.
    /// </summary>
    public partial class Backdrop : Grid
    {
        readonly Rectangle sky = new Rectangle();
        readonly Silk silk = new Silk();
        bool moving;
        Scene scene = Scene.Streaks;
        readonly Canvas waves = new Canvas { Opacity = 0 }, streaks = new Canvas();
        readonly Grid art = new Grid { Opacity = 0 };
        readonly Grid lens = new Grid(); // fades the picture as a whole, whatever art itself is doing
        readonly Image[] images = { new Image(), new Image() };
        /// <summary>
        /// Each picture fades with what it stands in, never by itself: with a living picture inside the blur, the graphics
        /// card forgets a picture's own opacity, and it is there at once instead of fading in.
        /// </summary>
        readonly Grid[] veils = { new Grid { Opacity = 0 }, new Grid { Opacity = 0 } };
        int front, ticket;
        string shown = "";
        string drawn;      // the picture in front; "shown" may still be loading
        bool drawnIsHero;

        /// <summary>The dark over a picture, from top to bottom: strength and place.</summary>
        internal static readonly double[][] Shade = { new[] { 150.0, 0 }, new[] { 35, 0.16 }, new[] { 15, 0.42 }, new[] { 75, 0.64 }, new[] { 180, 0.84 }, new[] { 238.0, 1 } };

        public Backdrop()
        {
            ClipToBounds = true;
            foreach (UIElement e in new UIElement[] { sky, waves, streaks }) Children.Add(e);
            foreach (Image i in images)
            {
                i.Stretch = Stretch.UniformToFill;
                i.HorizontalAlignment = HorizontalAlignment.Center;
                i.VerticalAlignment = VerticalAlignment.Center;
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            }
            for (int n = 0; n < 2; n++) { veils[n].Children.Add(images[n]); art.Children.Add(veils[n]); }
            AddMotion();
            LinearGradientBrush shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            foreach (double[] s in Shade)
                shade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)s[0], 5, 8, 15), s[1]));
            shade.Freeze();
            Rectangle dark = new Rectangle { Fill = shade };
            Panel.SetZIndex(dark, 6); // the newest picture is at 1, the video at 5
            art.Children.Add(dark);
            lens.Children.Add(art);
            Children.Add(lens);
        }

        public void SetTheme(Theme t, bool motion)
        {
            LinearGradientBrush g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.35, 1) };
            g.GradientStops.Add(new GradientStop(Mix(t.Bottom, t.Top, 0.25), 0));
            g.GradientStops.Add(new GradientStop(Mix(t.Bottom, t.Top, 0.6), 0.45));
            g.GradientStops.Add(new GradientStop(t.Bottom, 1));
            g.Freeze();
            sky.Fill = g;

            foreach (AnimationClock c in lights) c.Controller.Remove();
            lights.Clear();
            waves.Children.Clear();
            silk.SetColour(Color.FromRgb(158, 170, 192), Color.FromRgb(232, 237, 247)); // the opening screen is silver whatever the theme
            RadialGradientBrush night = new RadialGradientBrush(Color.FromRgb(17, 20, 28), Color.FromRgb(8, 10, 13)) { Center = new Point(0.5, 0.42), GradientOrigin = new Point(0.5, 0.42), RadiusX = 0.75, RadiusY = 0.85 };
            night.Freeze();
            waves.Children.Add(new Rectangle { Width = 1920, Height = 1080, Fill = night });
            waves.Children.Add(silk);
            Stars(motion);
            moving = motion;
            foreach (Image i in images) if (!motion || !living) Flat(i);
            if (!motion) StopClip();
            silk.Running = moving && !covered && !away && scene == Scene.Waves;

            streaks.Children.Clear();
            if (!Shell.Alone(t.Name)) // it cannot be seen there
            {
                Streaks(t, false, motion);
                Streaks(t, true, motion);
                Dust(t, motion);
            }
            lightsRest = false;
            RestLights();
        }

        // ---- Resting while nobody sees them ----

        readonly List<AnimationClock> lights = new List<AnimationClock>(); // the movement of stars, streaks and dust
        bool lightsRest, away;

        /// <summary>The window is minimized, or back.</summary>
        public void Away(bool on)
        {
            if (on == away) return;
            away = on;
            silk.Running = moving && !covered && !away && scene == Scene.Waves;
            RestLights();
        }

        void RestLights()
        {
            bool rest = covered || away;
            if (rest == lightsRest) return;
            lightsRest = rest;
            foreach (AnimationClock c in lights) if (rest) c.Controller.Pause(); else c.Controller.Resume();
        }

        static Color Mix(Color a, Color b, double k)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k));
        }

        void Stars(bool motion)
        {
            Random r = new Random(12);
            for (int i = 0; i < 18; i++)
            {
                double size = 1.6 + r.NextDouble() * 1.8, light = 0.25 + r.NextDouble() * 0.6;
                Ellipse e = new Ellipse { Width = size, Height = size, Fill = Ui.White, Opacity = light };
                Canvas.SetLeft(e, 60 + r.NextDouble() * 1800);
                Canvas.SetTop(e, 110 + r.NextDouble() * 860);
                waves.Children.Add(e);
                if (motion) lights.Add(Ui.LoopClock(e, OpacityProperty, light, light * 0.2, 2.5 + r.NextDouble() * 4));
            }
        }

        // ---- Streaks ----

        /// <summary>A bundle of fine arcs sweeping through one corner.</summary>
        void Streaks(Theme t, bool lowerLeft, bool motion)
        {
            Canvas bundle = new Canvas { Width = 1920, Height = 1080 };
            Random r = new Random(lowerLeft ? 21 : 8);
            for (int i = 0; i < 30; i++)
            {
                double off = r.NextDouble() * 230 - 60, bend = r.NextDouble() * 80 - 40;
                Point p0 = new Point(1040 + off, -40), p1 = new Point(1500 + off * 0.6, 60 + bend), p2 = new Point(1790 + off * 0.3, 330 + bend), p3 = new Point(1960, 760 + off * 1.3);
                if (lowerLeft)
                {
                    p0 = new Point(-40, 480 + off * 1.2);
                    p1 = new Point(150 + off * 0.3, 760 + bend);
                    p2 = new Point(480 + off * 0.4, 960 + bend);
                    p3 = new Point(1000 + off * 1.5, 1120);
                }
                PathFigure f = new PathFigure { StartPoint = p0 };
                f.Segments.Add(new BezierSegment(p1, p2, p3, true));
                PathGeometry g = new PathGeometry(new[] { f });
                g.Freeze();
                double at = 0.2 + r.NextDouble() * 0.6;
                bool main = i % 7 == 0;
                foreach (double w in main ? new[] { 1.8, 7.0 } : new[] { 0.6 + r.NextDouble() })
                {
                    byte alpha = (byte)(w > 5 ? 34 : main ? 190 : 25 + r.Next(75));
                    LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                    b.GradientStops.Add(new GradientStop(Ui.Fade(t.Rim2, 0), 0));
                    b.GradientStops.Add(new GradientStop(Ui.Fade(t.Rim1, alpha), at));
                    b.GradientStops.Add(new GradientStop(Ui.Fade(t.Rim2, 0), 1));
                    b.Freeze();
                    bundle.Children.Add(new Path { Data = g, Stroke = b, StrokeThickness = w });
                }
            }
            RotateTransform turn = new RotateTransform(0, lowerLeft ? 0 : 1920, lowerLeft ? 1080 : 0);
            bundle.RenderTransform = turn;
            bundle.CacheMode = new BitmapCache();
            streaks.Children.Add(bundle);
            if (motion) lights.Add(Ui.LoopClock(turn, RotateTransform.AngleProperty, -2.2, 2.2, lowerLeft ? 17 : 21));
        }

        void Dust(Theme t, bool motion)
        {
            Random r = new Random(4);
            for (int i = 0; i < 70; i++)
            {
                double size = 1.5 + r.NextDouble() * r.NextDouble() * 9;
                RadialGradientBrush b = new RadialGradientBrush(Ui.Fade(t.Rim1, 230), Ui.Fade(t.Rim2, 0));
                b.Freeze();
                double k = r.NextDouble(), spread = (r.NextDouble() - 0.5) * 420;
                bool left = i % 2 == 0;
                TranslateTransform m = new TranslateTransform();
                Ellipse e = new Ellipse { Width = size, Height = size, Fill = b, Opacity = 0.2 + r.NextDouble() * 0.5, RenderTransform = m };
                Canvas.SetLeft(e, left ? k * 900 + spread * 0.5 : 1150 + k * 760);
                Canvas.SetTop(e, left ? 560 + k * 480 + spread * 0.6 : k * 640 + spread * 0.6);
                streaks.Children.Add(e);
                if (!motion) continue;
                lights.Add(Ui.LoopClock(m, TranslateTransform.XProperty, 0, (r.NextDouble() - 0.5) * 160, 10 + r.NextDouble() * 14));
                lights.Add(Ui.LoopClock(m, TranslateTransform.YProperty, 0, (r.NextDouble() - 0.5) * 160, 10 + r.NextDouble() * 14));
            }
        }

        // ---- What is on show ----

        /// <summary>Turns a tiny copy of a cover into a smooth wash of its colours.</summary>
        public static BitmapSource Soften(BitmapSource b)
        {
            FormatConvertedBitmap f = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0);
            int w = f.PixelWidth, h = f.PixelHeight, r = 5;
            byte[] a = new byte[w * h * 4], o = new byte[a.Length];
            f.CopyPixels(a, w * 4, 0);
            for (int pass = 0; pass < 6; pass++)
            {
                bool across = pass % 2 == 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        for (int c = 0; c < 3; c++)
                        {
                            int sum = 0;
                            for (int k = -r; k <= r; k++)
                            {
                                int px = across ? Math.Max(0, Math.Min(w - 1, x + k)) : x, py = across ? y : Math.Max(0, Math.Min(h - 1, y + k));
                                sum += a[(py * w + px) * 4 + c];
                            }
                            o[(y * w + x) * 4 + c] = (byte)(sum / (2 * r + 1));
                        }
                byte[] t = a; a = o; o = t;
            }
            BitmapSource s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, a, w * 4);
            s.Freeze();
            return s;
        }

        /// <summary>The picture in front, without a rest of the last one.</summary>
        void Alone()
        {
            fade++;
            free = DateTime.MinValue;
            Grid now = veils[front];
            now.BeginAnimation(OpacityProperty, null);
            now.Opacity = drawnIsHero ? 1 : 0.85;
            Clear(1 - front);
        }

        /// <summary>Lets go of a picture that is out of sight.</summary>
        void Clear(int n)
        {
            veils[n].BeginAnimation(OpacityProperty, null);
            veils[n].Opacity = 0;
            Still(images[n]);
            BitmapSource b = images[n].Source as BitmapSource;
            images[n].Source = null;
            Tidy.Gone(b);
        }

        /// <summary>This picture, or a video for it, is all there is to see.</summary>
        public bool Showing(string picture)
        {
            if (ClipVisible && ClipCover > 0.98) return true;
            if (clipLeaving && clip.Opacity > 0.02) return false; // the last game's video
            return picture != null && drawn == picture && shown == picture && veils[front].Opacity > 0.98 && veils[1 - front].Opacity < 0.02 && art.Opacity > 0.98;
        }

        /// <summary>There is a sharper copy of this picture now. If it is on the screen it takes the place of the other, exactly where that is.</summary>
        public void Sharper(string path)
        {
            if (path == null || path != shown || !drawnIsHero) return;
            if (drawn != path || DateTime.UtcNow < free) { int then = ticket; Ui.After(400, () => { if (then == ticket) Sharper(path); }); return; }
            int mine = ticket;
            BigPicture.Load(path, () => mine == ticket, b =>
            {
                if (b == null || mine != ticket) return;
                Image i = images[front];
                BitmapSource old = i.Source as BitmapSource;
                if (old != null && old.PixelWidth == b.PixelWidth && old.PixelHeight == b.PixelHeight && Upscaler.Better(path) == path) return;
                i.Source = b;
                if (i.Effect is Living) ((Living)i.Effect).SetPicture(b);
                Tidy.Gone(old);
            });
        }

        public void Show(Scene s)
        {
            scene = s;
            silk.Running = moving && !covered && !away && s == Scene.Waves;
            Ui.To(waves, OpacityProperty, s == Scene.Waves ? 1 : 0, 700);
            Ui.To(streaks, OpacityProperty, s == Scene.Streaks ? 1 : 0, 700);
        }

        public void Show(Game g) { Picture(g); }

        const int FadeIn = 420, Settle = 140;
        int fade;
        DateTime free, asked; // when the running fade is over; when a picture was last asked for

        /// <summary>Does it after a while, unless another picture is asked for by then.</summary>
        void Wait(int ms, int mine, Action what)
        {
            Ui.After(ms, () => { if (mine == ticket) what(); });
        }

        /// <summary>
        /// One fade after the other, each to its end. While the selection moves fast the background stays as it is, and changes
        /// once, when the user settles on a game.
        /// </summary>
        void Picture(Game g)
        {
            string hero = g == null ? null : g.HeroPath, cover = g == null ? null : g.CoverPath;
            if (cover != null && cover.EndsWith("_icon.png")) cover = null;
            string path = hero ?? cover;
            if (path == shown) return;
            shown = path;
            int mine = ++ticket;
            bool fast = (DateTime.UtcNow - asked).TotalMilliseconds < 260;
            asked = DateTime.UtcNow;
            if (path == null) { Covered(false); Ui.To(art, OpacityProperty, 0, 450); return; }
            Action<BitmapSource> show = null;
            show = b =>
            {
                if (mine != ticket) return;
                int left = (int)Math.Ceiling((free - DateTime.UtcNow).TotalMilliseconds);
                if (left > 0) { Wait(left, mine, () => show(b)); return; }
                if (b == null) { Covered(false); Ui.To(art, OpacityProperty, 0, 450); return; }
                Image next = images[1 - front];
                int old = front;
                front = 1 - front;
                drawn = path;
                drawnIsHero = hero != null;
                Clear(front);
                next.Source = hero != null ? b : Soften(b);
                Begin(next);
                Enliven();
                Panel.SetZIndex(veils[front], 1);
                Panel.SetZIndex(veils[old], 0);
                if (art.Opacity < 0.02) Alone();
                else
                {
                    // It comes over the last one, which stays whole until it is covered: so nothing gets darker in between.
                    int one = ++fade;
                    free = DateTime.UtcNow.AddMilliseconds(FadeIn + 20);
                    if (hero == null) Ui.To(veils[old], OpacityProperty, 0, FadeIn); // seen through
                    Ui.To(veils[front], OpacityProperty, hero != null ? 1 : 0.85, FadeIn, 0, () => { if (one == fade) Clear(old); });
                }
                Ui.To(art, OpacityProperty, 1, 350);
                if (hero == null) Covered(false);
                else Ui.After(700, () => { if (mine == ticket) Covered(true); });
            };
            Action load = () =>
            {
                if (hero != null) BigPicture.Load(path, () => mine == ticket, show); else Images.Load(path, 64, show);
            };
            if (fast) Wait(Settle, mine, load); else load();
        }
    }
}
