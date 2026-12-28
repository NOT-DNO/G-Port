using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace GVault
{
    /// <summary>
    /// The G-Port mark: an open silver orbit around a ball. Drawn as shapes, so it is sharp at any size.
    /// build.ps1 reads the shapes below to draw the program's icon.
    /// </summary>
    public class Emblem : Grid
    {
        public const string Orbit = "M375,314 C520,222 690,150 820,108 C900,84 960,76 1010,76 C1075,76 1111,100 1111,146 C1111,200 1060,262 985,330 C900,406 800,474 700,535 C590,602 440,672 320,709 C265,728 220,741 180,741 C130,741 99,722 99,688 C99,630 160,545 240,470 C295,420 350,385 405,362 C340,415 285,465 245,512 C205,560 190,592 190,618 C190,652 220,671 268,671 C340,671 430,640 560,580 C690,520 790,448 880,358 C950,288 986,232 986,190 C986,152 950,133 890,133 C800,133 690,170 560,226 C490,258 430,285 375,314 Z";
        public const string Letters = "M398,942 H312 Q288,942 288,966 V1000 Q288,1024 312,1024 H378 Q402,1024 402,1000 V986 H343 M422,988 H470 M495,1028 V942 H581 Q604,942 604,965 Q604,988 581,988 H508 M646,965 H696 Q718,965 718,987 V1002 Q718,1024 696,1024 H646 Q624,1024 624,1002 V987 Q624,965 646,965 Z M742,1028 V987 Q742,965 764,965 H802 M840,938 V1002 Q840,1024 862,1024 H890 M812,965 H890";
        internal const double Left = 99, Top = 76, Wide = 1012, High = 665; // where the mark sits in the units above

        public Emblem(double height)
        {
            double k = height / High;
            bool small = height < 60; // thicker, or the thin parts would vanish
            Width = Wide * k;
            Height = height;
            Canvas ink = new Canvas { RenderTransform = new MatrixTransform(k, 0, 0, k, -Left * k, -Top * k) };

            LinearGradientBrush metal = Metal();
            metal.Freeze();
            Geometry orbit = Geometry.Parse(Orbit);
            orbit.Freeze();
            ink.Children.Add(new Path { Data = orbit, Fill = metal, Stroke = small ? metal : null, StrokeThickness = 20, StrokeLineJoin = PenLineJoin.Round });
            ink.Children.Add(new Path { Data = new EllipseGeometry(new Point(620, 384), small ? 102 : 87, small ? 102 : 87), Fill = Ball() });

            Children.Add(new Canvas { Children = { ink } });
            if (!small) Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 24, ShadowDepth = 0, Opacity = 0.28 };
        }

        internal static LinearGradientBrush Metal()
        {
            LinearGradientBrush metal = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(130, 760), EndPoint = new Point(1130, 170) };
            foreach (double[] s in new[] { new[] { 200.0, 0 }, new[] { 255, 0.13 }, new[] { 226, 0.32 }, new[] { 184, 0.5 }, new[] { 246, 0.68 }, new[] { 255, 0.86 }, new[] { 186.0, 1 } })
                metal.GradientStops.Add(new GradientStop(Grey(s[0]), s[1]));
            return metal;
        }

        internal static Brush Ball()
        {
            RadialGradientBrush round = new RadialGradientBrush { Center = new Point(0.42, 0.24), GradientOrigin = new Point(0.38, 0.2), RadiusX = 0.82, RadiusY = 0.82 };
            foreach (double[] s in new[] { new[] { 255.0, 0 }, new[] { 226, 0.25 }, new[] { 168, 0.6 }, new[] { 112.0, 1 } })
                round.GradientStops.Add(new GradientStop(Grey(s[0]), s[1]));
            round.Freeze();
            return round;
        }

        static Color Grey(double v) { return Color.FromRgb((byte)v, (byte)v, (byte)Math.Min(255, v + 2)); }
    }

    /// <summary>
    /// Two sheets of fine threads that twist in from the sides and thin out towards the middle.
    /// They are redrawn about 20 times a second, but only while Running.
    /// </summary>
    public class Silk : FrameworkElement
    {
        const int Threads = 18, Steps = 34;
        readonly Stopwatch time = Stopwatch.StartNew();
        readonly Pen[][] pens = new Pen[2][];
        readonly Brush[] fills = new Brush[2];
        double last;
        bool running;

        public Silk()
        {
            Width = 1920;
            Height = 1080;
            IsHitTestVisible = false;
        }

        public bool Running
        {
            set
            {
                if (value == running) return;
                running = value;
                if (value) CompositionTarget.Rendering += Frame; else CompositionTarget.Rendering -= Frame;
            }
        }

        public void SetColour(Color c, Color bright)
        {
            for (int side = 0; side < 2; side++)
            {
                pens[side] = new[] { Thread(side, c, 1, 74), Thread(side, c, 8, 42), Thread(side, bright, 1.7, 230) };
                fills[side] = Along(side, c, 34);
            }
            InvalidateVisual();
        }

        static Brush Along(int side, Color c, byte alpha)
        {
            // Bright at the screen edge, gone at the tip.
            LinearGradientBrush b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(side == 0 ? 0 : 1920, 0), EndPoint = new Point(side == 0 ? 742 : 1148, 0) };
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, (byte)(alpha * 0.75)), 0));
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, alpha), 0.36));
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, (byte)(alpha * 0.6)), 0.72));
            b.GradientStops.Add(new GradientStop(Ui.Fade(c, 0), 1));
            b.Freeze();
            return b;
        }

        static Pen Thread(int side, Color c, double width, byte alpha)
        {
            Pen p = new Pen(Along(side, c, alpha), width) { LineJoin = PenLineJoin.Round };
            p.Freeze();
            return p;
        }

        void Frame(object o, EventArgs e)
        {
            double now = time.Elapsed.TotalSeconds;
            if (now - last < 0.045) return; // slow silk needs no more
            last = now;
            InvalidateVisual();
        }

        /// <summary>u runs from the screen edge (0) to the tip (1); k picks the thread, 0 to 1.</summary>
        static Point At(int side, double u, double k, double t)
        {
            double v = 1 - u, sway = Math.Sin(t * 0.31 + side * 2.1), swell = Math.Sin(t * 0.23 + side * 1.3);
            double middle = side == 0 ? 506 - 88 * v * v : 508 - 802 * v * v + 732 * v * v * v;
            middle += v * (15 * Math.Sin(t * 0.42 + u * 5 + side) + 10 * sway);
            double turn = Math.PI * u / (0.68 + 0.035 * sway);
            double spread = (side == 0 ? 128 : 178) * (1 + 0.1 * swell) * Math.Pow(v, 1.12) * (0.75 + 0.5 * v);
            double y = middle + spread * ((2 * k - 1) * Math.Cos(turn) + 0.34 * Math.Sin(turn * 1.5 + k * 3.1 + t * 0.35) * v);
            double x = -20 + u * 762;
            return new Point(side == 0 ? x : 1920 - (-20 + u * 792), y);
        }

        // Heights of the fainter sheet's edge, from the screen edge to the tip
        static readonly double[][] Veil = { new double[] { 309, 313, 347, 425, 484, 506 }, new double[] { 443, 376, 376, 427, 486, 508 } };

        static Point VeilAt(int side, double u, double t)
        {
            double[] y = Veil[side];
            double p = u * (y.Length - 1);
            int i = Math.Min((int)p, y.Length - 2);
            double f = p - i, a = y[Math.Max(0, i - 1)], b = y[i], c = y[i + 1], e = y[Math.Min(y.Length - 1, i + 2)];
            double h = b + 0.5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - e + f * (3 * (b - c) + e - a)));
            h += (1 - u) * (14 * Math.Sin(t * 0.36 + u * 4 + side * 1.7) + 8 * Math.Sin(t * 0.21 + side));
            return new Point(side == 0 ? -20 + u * 762 : 1940 - u * 792, h);
        }

        protected override void OnRender(DrawingContext d)
        {
            if (pens[0] == null) return;
            double t = time.Elapsed.TotalSeconds;
            for (int side = 0; side < 2; side++)
            {
                StreamGeometry sheet = new StreamGeometry { FillRule = FillRule.Nonzero }, threads = new StreamGeometry(), edges = new StreamGeometry();
                using (StreamGeometryContext s = sheet.Open())
                {
                    s.BeginFigure(At(side, 0, 0, t), true, true);
                    for (int i = 1; i <= Steps; i++) s.LineTo(At(side, i / (double)Steps, 0, t), false, true);
                    for (int i = Steps; i >= 0; i--) s.LineTo(At(side, i / (double)Steps, 1, t), false, true);
                }
                using (StreamGeometryContext s = threads.Open())
                using (StreamGeometryContext r = edges.Open())
                    for (int n = 0; n <= Threads; n++)
                    {
                        StreamGeometryContext to = n == 0 || n == Threads ? r : s;
                        double k = n / (double)Threads;
                        to.BeginFigure(At(side, 0, k, t), false, false);
                        for (int i = 1; i <= Steps; i++) to.LineTo(At(side, i / (double)Steps, k, t), true, true);
                    }
                sheet.Freeze();
                threads.Freeze();
                edges.Freeze();
                StreamGeometry veil = new StreamGeometry { FillRule = FillRule.Nonzero };
                using (StreamGeometryContext s = veil.Open())
                {
                    s.BeginFigure(VeilAt(side, 0, t), true, false);
                    for (int i = 1; i <= Steps; i++) s.LineTo(VeilAt(side, i / (double)Steps, t), true, true);
                    for (int i = Steps; i >= 0; i--) s.LineTo(At(side, i / (double)Steps, 0.5, t), false, true);
                }
                veil.Freeze();
                d.DrawGeometry(fills[side], pens[side][0], veil);
                d.DrawGeometry(fills[side], null, sheet);
                d.DrawGeometry(null, pens[side][0], threads);
                for (int p = 1; p < 3; p++) d.DrawGeometry(null, pens[side][p], edges);
            }
        }
    }
}
