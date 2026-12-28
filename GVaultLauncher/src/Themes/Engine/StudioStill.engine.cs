using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using WPath = System.Windows.Shapes.Path;

namespace GStudio
{
    /// <summary>The ripples on still water, drawn by the graphics card (Water.hlsl). Without it, and in the pictures of pages, the water is a plain mirror.</summary>
    class Ripples : ShaderEffect
    {
        static readonly PixelShader shader; public static readonly bool Works;
        static Ripples()
        {
            using (System.IO.Stream s = typeof(Ripples).Assembly.GetManifestResourceStream("Water.ps")) if (s != null && RenderCapability.IsPixelShaderVersionSupported(3, 0)) { shader = new PixelShader { ShaderRenderMode = ShaderRenderMode.HardwareOnly }; shader.SetStreamSource(s); Works = true; }
        }
        static DependencyProperty Number(string name, int n) { return DependencyProperty.Register(name, typeof(double), typeof(Ripples), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(n))); }
        static readonly DependencyProperty AboveProperty = RegisterPixelShaderSamplerProperty("Above", typeof(Ripples), 0, SamplingMode.Bilinear);
        public static readonly DependencyProperty TimeProperty = Number("Time", 0), WideProperty = Number("Wide", 1), HighProperty = Number("High", 2), SwingProperty = Number("Swing", 3), StrongProperty = Number("Strong", 4);
        public Ripples(double strong, double swing, double w, double h)
        {
            PixelShader = shader; SetValue(StrongProperty, strong); SetValue(SwingProperty, swing); SetValue(WideProperty, w); SetValue(HighProperty, h);
            foreach (DependencyProperty p in new[] { AboveProperty, TimeProperty, WideProperty, HighProperty, SwingProperty, StrongProperty }) UpdateShaderValue(p);
        }
    }

    /// <summary>What still water shows of a piece that stands at it.</summary>
    static class Still
    {
        /// <summary>How far down the reflection reaches: half of the piece, or to the foot of the page under a large one.</summary>
        public static double Deep(Block b) { double left = Theme.High - b.Y - b.H, half = b.H * .5; return Math.Max(4, b.W >= 1200 && b.H > 400 && left > 40 ? Math.Min(left, b.H) : Math.Min(260, half)); }

        /// <summary>A strip of water under something. It lies below its box and takes no room.</summary>
        public static FrameworkElement Under(Visual what, double w, double h, double deep, double strong, bool moves)
        {
            VisualBrush look = new VisualBrush(what) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, h - deep, w, deep), Stretch = Stretch.Fill };
            WPath sheet = new WPath { Data = new RectangleGeometry(new Rect(0, 0, w, deep)), Fill = look, Width = w, Height = deep }; strong = Math.Max(0, Math.Min(1, strong));
            Grid all = new Grid { Width = w, Height = deep, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, h + 1, -w, -deep - 1) }; all.Children.Add(sheet);
            if (moves && Ripples.Works)
            {
                Ripples r = new Ripples(strong * 1.15, 26, w, deep); sheet.Effect = r; all.CacheMode = new BitmapCache(.6); // it is soft anyway: painted small it costs little
                DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(48)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 30);
                all.Loaded += delegate { r.BeginAnimation(Ripples.TimeProperty, a); }; all.Unloaded += delegate { r.BeginAnimation(Ripples.TimeProperty, null); };
                return all;
            }
            sheet.RenderTransform = new ScaleTransform(1, -1, 0, deep / 2); all.OpacityMask = Fall(strong); return all;
        }
        static Brush Fall(double strong)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            for (int i = 0; i <= 6; i++) { double t = i / 6.0; b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * strong * Math.Pow(1 - t, 1.35)), 0, 0, 0), t)); } b.Freeze(); return b;
        }

        // ------------------------------------------------------------------ buttons of glass, words on a line of water

        public static bool Lined(string shape) { return shape == "Word" || shape == "Water line"; }
        static Brush Down(Color c, double from, double to) { Color a = c, b = c; a.A = (byte)(c.A * from); b.A = (byte)(c.A * to); LinearGradientBrush g = new LinearGradientBrush(a, b, new Point(0, 0), new Point(0, 1)); g.Freeze(); return g; }

        /// <summary>One coat of a glass button: the plate with its fine edge, and the start of its reflection under it.</summary>
        public static Canvas Glass(Color c, double w, double h, double corner, bool strong)
        {
            Canvas all = new Canvas { IsHitTestVisible = false }; double thick = strong ? 2 : 1.3, k = thick / 2, r = Math.Min(corner, h / 2), seen = Math.Min(22, h * .36), y = h + 4 + k;
            all.Children.Add(new WPath { Data = new RectangleGeometry(new Rect(k, k, Math.Max(1, w - thick), Math.Max(1, h - thick)), r, r), Fill = Down(c, strong ? .35 : .19, strong ? .10 : .08), Stroke = Down(c, strong ? 1 : .53, strong ? .51 : .22), StrokeThickness = thick });
            StreamGeometry g = new StreamGeometry(); double q = Math.Min(r, seen);
            using (StreamGeometryContext d = g.Open()) { d.BeginFigure(new Point(k, h + 4 + seen), true, false); d.LineTo(new Point(k, y + q), true, true); d.ArcTo(new Point(k + q, y), new Size(q, q), 0, false, SweepDirection.Clockwise, true, true); d.LineTo(new Point(w - k - q, y), true, true); d.ArcTo(new Point(w - k, y + q), new Size(q, q), 0, false, SweepDirection.Clockwise, true, true); d.LineTo(new Point(w - k, h + 4 + seen), true, true); }
            g.Freeze(); all.Children.Add(new WPath { Data = g, Fill = Down(c, strong ? .13 : .09, 0), Stroke = Down(c, strong ? .43 : .24, 0), StrokeThickness = thick }); return all;
        }
        /// <summary>The line that matters shines down into the water.</summary>
        public static WPath Glow(Color c, double w, double h) { return new WPath { Data = new RectangleGeometry(new Rect(0, h, w, 26)), Fill = Down(c, .37, 0), IsHitTestVisible = false }; }

        // ------------------------------------------------------------------ tiles

        /// <summary>Column, row, width and height of every tile on a sheet of 6 x 4. The two places at the lower left stay free for facts.</summary>
        static readonly int[][] board = { new[] { 0, 0, 4, 3 }, new[] { 4, 0, 1, 2 }, new[] { 5, 0, 1, 1 }, new[] { 5, 1, 1, 1 }, new[] { 4, 2, 2, 1 }, new[] { 2, 3, 1, 1 }, new[] { 3, 3, 1, 1 }, new[] { 4, 3, 1, 1 }, new[] { 5, 3, 1, 1 } };
        public static int Tiles { get { return board.Length; } }
        public static Rect Tile(int i, double w, double h, double gap)
        {
            int[] q = board[Math.Max(0, Math.Min(board.Length - 1, i))]; double u = (w - 5 * gap) / 6, v = (h - 3 * gap) / 4;
            return new Rect(q[0] * (u + gap), q[1] * (v + gap), Math.Max(1, q[2] * u + (q[2] - 1) * gap), Math.Max(1, q[3] * v + (q[3] - 1) * gap));
        }
        public static bool Tall(int i) { return i == 1; }

        /// <summary>A wall in which the open one takes four places and the others close up round it. Place i: column, row, 1 or 2 places wide.</summary>
        public static int[] Grown(int i, int open, int cols, int rows)
        {
            if (open < 0 || cols < 2 || rows < 2) return new[] { i % cols, i / cols, 1 };
            int c = Math.Min(open % cols, cols - 2), r = Math.Min(open / cols, rows - 2); if (i == open) return new[] { c, r, 2 };
            int at = 0, want = i > open ? i - 1 : i; for (int cell = 0; ; cell++) { int x = cell % cols, y = cell / cols; if (x >= c && x < c + 2 && y >= r && y < r + 2) continue; if (at++ == want) return new[] { x, y, 1 }; }
        }
    }
}
