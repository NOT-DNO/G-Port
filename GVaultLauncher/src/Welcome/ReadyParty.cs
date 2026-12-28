using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>The end of the first setup: the covers in a ring that turns, and the pictures of the games one after the other behind it, over the whole window.</summary>
    class ReadyParty : Grid
    {
        const double Each = 1.7; // seconds a picture is seen
        class Card1 { public Border Box; public double X, Y, W, H; public ScaleTransform Size = new ScaleTransform(1, 1); public TranslateTransform Place = new TranslateTransform(); }

        readonly List<string> pictures;
        readonly List<Card1> cards = new List<Card1>();
        readonly Image[] two = { new Image(), new Image() };
        readonly ScaleTransform[] grow = { new ScaleTransform(1, 1), new ScaleTransform(1, 1) };
        readonly DispatcherTimer next = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Each) };
        readonly Stopwatch time = Stopwatch.StartNew();
        readonly Canvas wall;
        readonly bool moves;
        int at, front;
        bool runs, away;

        public ReadyParty(List<string> pictures, Canvas wall, List<Border> covers, bool moves)
        {
            this.pictures = pictures;
            this.wall = wall;
            this.moves = moves;
            IsHitTestVisible = false;
            ClipToBounds = true;
            Ui.Unmirrored(this);
            for (int i = 0; i < 2; i++)
            {
                two[i].Stretch = Stretch.UniformToFill;
                two[i].HorizontalAlignment = HorizontalAlignment.Center;
                two[i].VerticalAlignment = VerticalAlignment.Center;
                two[i].Opacity = 0;
                two[i].RenderTransformOrigin = new Point(0.5, 0.45);
                two[i].RenderTransform = grow[i];
                RenderOptions.SetBitmapScalingMode(two[i], BitmapScalingMode.Linear);
                Children.Add(two[i]);
            }
            // Dark where the words are, so they can be read over any picture.
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            double[] where = { 0, 0.3, 0.42, 0.68, 0.8, 1 };
            byte[] dark = { 205, 190, 120, 110, 190, 225 };
            for (int i = 0; i < where.Length; i++) b.GradientStops.Add(new GradientStop(Color.FromArgb(dark[i], 6, 8, 12), where[i]));
            b.Freeze();
            Rectangle veil = new Rectangle { Fill = b, Opacity = 0 };
            Children.Add(veil);
            if (pictures.Count > 0) Ui.To(veil, OpacityProperty, 1, 700);
            foreach (Border c in covers)
            {
                Card1 k = new Card1 { Box = c, X = Canvas.GetLeft(c), Y = Canvas.GetTop(c), W = c.Width, H = c.Height };
                c.RenderTransformOrigin = new Point(0.5, 0.5);
                c.RenderTransform = new TransformGroup { Children = { k.Size, k.Place } };
                cards.Add(k);
            }
            next.Tick += delegate { Next(); };
            Loaded += delegate { Next(); if (pictures.Count > 1) next.Start(); if (moves) Run(true); };
            Unloaded += delegate { Stop(); };
        }

        public void Stop()
        {
            next.Stop();
            Run(false);
        }

        void Run(bool on)
        {
            if (on == runs) return;
            runs = on;
            if (on) CompositionTarget.Rendering += Frame; else CompositionTarget.Rendering -= Frame;
        }

        void Next()
        {
            if (pictures.Count == 0 || away) return;
            string path = pictures[at++ % pictures.Count];
            Images.Load(path, 1600, b =>
            {
                if (b == null || away || !IsLoaded) return;
                Image old = two[front];
                ScaleTransform g = grow[front = 1 - front];
                Image now = two[front];
                now.Source = b;
                SetZIndex(now, 0);
                SetZIndex(old, -1);
                now.BeginAnimation(OpacityProperty, null);
                now.Opacity = 0;
                Ui.To(now, OpacityProperty, 1, 520, 0, () => { if (two[front] == now) old.Opacity = 0; });
                if (!moves) return;
                foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
                    g.BeginAnimation(p, new System.Windows.Media.Animation.DoubleAnimation(1.12, 1.02, TimeSpan.FromSeconds(Each + 0.9)));
            });
        }

        static double Soft(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        /// <summary>From its place in the rows, one after the other, into the ring.</summary>
        void Frame(object o, EventArgs e)
        {
            double t = time.Elapsed.TotalSeconds;
            int n = cards.Count;
            double mx = wall.Width / 2 - 47, my = wall.Height / 2, tall = n == 0 ? 1 : 250 / cards[0].H;
            for (int i = 0; i < n; i++)
            {
                Card1 k = cards[i];
                double p = Soft((t - 0.35 - 0.6 * i / n) / 1.15), hop = Math.Sin(Math.PI * p) * 90;
                double a = 2 * Math.PI * i / n + 0.42 * Math.Max(0, t - 0.4) + Math.PI, near = (1 + Math.Cos(a)) / 2; // 1: right in front
                double x = mx + 740 * Math.Sin(a), y = my + 34 * Math.Cos(a) - 6, size = tall * (0.42 + 0.72 * near * near);
                k.Place.X = (x - k.X - k.W / 2) * p;
                k.Place.Y = (y - k.Y - k.H / 2) * p - hop;
                k.Size.ScaleX = k.Size.ScaleY = 1 + (size - 1) * p;
                k.Box.Opacity = 1 - p * 0.62 * (1 - near);
                Panel.SetZIndex(k.Box, (int)(near * 1000 * p));
            }
        }

        /// <summary>The last moment: they come towards one and are gone.</summary>
        public void Away()
        {
            if (away) return;
            away = true;
            next.Stop();
            ScaleTransform s = new ScaleTransform(1, 1);
            wall.RenderTransformOrigin = new Point(0.5, 0.5);
            wall.RenderTransform = s;
            Ui.To(s, ScaleTransform.ScaleXProperty, 1.5, 650);
            Ui.To(s, ScaleTransform.ScaleYProperty, 1.5, 650);
            Ui.To(wall, OpacityProperty, 0, 520);
        }
    }
}
