using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>Hills over water at five times of the day, with the ball of the G-Port mark as their sun. Drawn once, when they are needed.</summary>
    static class Scenes
    {
        const int W = 1600, H = 900, Sea = 610;
        /// <summary>How far across the picture the sun is.</summary>
        public const double SunAt = 0.105;
        static readonly BitmapSource[] made = new BitmapSource[5];

        // Sky from top to horizon, sun and its light, then the hills from far to near
        static readonly string[][] Colours =
        {
            new[] { "#1B1440", "#6B2F6E", "#F07A54", "#FFC27A", "#FFE9BE", "#FF9A5C", "#8E4A72", "#563062", "#2A1A42", "#120B22" },
            new[] { "#0B2A4A", "#1F6C8C", "#7FC8C2", "#FBE3B0", "#FFFBEA", "#FFE0A0", "#3F8792", "#22606F", "#123C4C", "#08202C" },
            new[] { "#160B33", "#4A2380", "#B24B9C", "#FF9FA0", "#FFE6EC", "#FF7FB0", "#7C3F92", "#4C2A72", "#2A184A", "#120A26" },
            new[] { "#04211F", "#0E5148", "#3FA183", "#C9E8A6", "#F6FFE4", "#B8F0B0", "#2C7563", "#175247", "#0B332E", "#041816" },
            new[] { "#03060F", "#0A1630", "#1C3A60", "#4C7294", "#F4F1E6", "#A9C8F0", "#1D3C5A", "#122A44", "#0A1A2E", "#040B16" }
        };

        public static void Forget() { for (int i = 0; i < made.Length; i++) made[i] = null; }

        public static BitmapSource Get(int n)
        {
            if (made[n] != null) return made[n];
            Color[] c = Colours[n].Select(x => (Color)ColorConverter.ConvertFromString(x)).ToArray();
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext d = v.RenderOpen())
            {
                double x = n == 4 ? 800 : SunAt * W, y = new[] { 330, 230, 290, 250, 290 }[n];
                d.DrawRectangle(Down(0, Sea, c[0], 0, c[1], 0.45, c[2], 0.82, c[3], 1), null, new Rect(0, 0, W, Sea));
                Random r = new Random(n + 3);
                for (int i = 0; i < (n == 4 ? 260 : 90); i++)
                {
                    double a = r.NextDouble() * (n == 4 ? 0.9 : 0.5), z = 0.5 + r.NextDouble() * 1.1;
                    d.DrawEllipse(Ui.Solid((byte)(a * 220), 255, 255, 255), null, new Point(r.NextDouble() * W, r.NextDouble() * Sea * (n == 4 ? 0.75 : 0.4)), z, z);
                }
                d.DrawEllipse(Glow(c[5], 150), null, new Point(x, y), 520, 420);
                if (n < 4) d.DrawEllipse(Glow(c[4], 235), null, new Point(x, y), 150, 150);
                if (n < 4) d.DrawEllipse(new SolidColorBrush(c[4]), null, new Point(x, y), 62, 62);
                Clouds(d, r, c[3]);
                Hills(d, 470, 120, n * 1.7 + 1.1, c[6], 0.75);
                Hills(d, 535, 90, n * 2.3 + 4.2, c[7], 0.5);
                // The light on the water
                d.DrawRectangle(Down(Sea, H, c[3], 0, c[7], 0.32, c[8], 0.7, c[9], 1), null, new Rect(0, Sea, W, H - Sea));
                for (int i = 0; i < 70; i++)
                {
                    double k = r.NextDouble(), at = Sea + 3 + k * k * 210, wide = 20 + k * 130;
                    d.DrawRectangle(Ui.Solid((byte)(150 * (1 - k * 0.75) * r.NextDouble()), c[4].R, c[4].G, c[4].B), null, new Rect(x + (r.NextDouble() - 0.5) * (70 + k * 420) - wide / 2, at, wide, 1.2 + k * 2));
                }
                Hills(d, 640, 60, n * 3.1 + 2.6, c[8], 0.3);
                Hills(d, 800, 90, n * 1.3 + 6.4, c[9], 0.2);
            }
            RenderTargetBitmap b = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            FormatConvertedBitmap f = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0);
            BitmapSource still = new CachedBitmap(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            still.Freeze();
            return made[n] = still;
        }

        static Brush Down(double from, double to, params object[] stops)
        {
            LinearGradientBrush b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, from), EndPoint = new Point(0, to) };
            for (int i = 0; i < stops.Length; i += 2) b.GradientStops.Add(new GradientStop((Color)stops[i], Convert.ToDouble(stops[i + 1])));
            return b;
        }

        static Brush Glow(Color c, byte a)
        {
            RadialGradientBrush b = new RadialGradientBrush();
            foreach (double[] s in new[] { new[] { 1.0, 0 }, new[] { 0.42, 0.3 }, new[] { 0.12, 0.65 }, new[] { 0.0, 1 } }) b.GradientStops.Add(new GradientStop(Ui.Fade(c, (byte)(a * s[0])), s[1]));
            return b;
        }

        static void Clouds(DrawingContext d, Random r, Color c)
        {
            for (int i = 0; i < 9; i++)
            {
                RadialGradientBrush b = new RadialGradientBrush(Ui.Fade(c, 70), Ui.Fade(c, 0));
                d.DrawEllipse(b, null, new Point(r.NextDouble() * W, 330 + r.NextDouble() * 200), 160 + r.NextDouble() * 260, 6 + r.NextDouble() * 12);
            }
        }

        /// <summary>A line of hills: sums of waves, sharper or rounder.</summary>
        static void Hills(DrawingContext d, double at, double high, double seed, Color c, double sharp)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open())
            {
                s.BeginFigure(new Point(-10, H + 10), true, true);
                for (int x = -10; x <= W + 10; x += 4)
                {
                    double n = Math.Sin(x * 0.0036 + seed) * 0.5 + Math.Sin(x * 0.0089 + seed * 2.3) * 0.28 + Math.Sin(x * 0.024 + seed * 4.1) * 0.1 + Math.Sin(x * 0.061 + seed * 7) * 0.035;
                    n = n * (1 - sharp) + (1 - 2 * Math.Abs(Math.Sin(x * 0.0058 + seed * 1.7)) + n * 0.35) * sharp;
                    s.LineTo(new Point(x, at - n * high), true, false);
                }
                s.LineTo(new Point(W + 10, H + 10), true, false);
            }
            g.Freeze();
            LinearGradientBrush b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, at - high), EndPoint = new Point(0, at + high * 2.2) };
            b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)Math.Min(255, c.R * 1.25 + 8), (byte)Math.Min(255, c.G * 1.25 + 8), (byte)Math.Min(255, c.B * 1.25 + 8)), 0));
            b.GradientStops.Add(new GradientStop(c, 0.6));
            d.DrawGeometry(b, null, g);
        }
    }
}
