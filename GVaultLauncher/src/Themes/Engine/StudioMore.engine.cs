using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WPath = System.Windows.Shapes.Path;

namespace GStudio
{
    /// <summary>What the themes of the launcher are drawn with: the ring of the G-Port mark, light, clouds, the signs of the pages.</summary>
    static class More
    {
        const string Ring = "M375,314 C520,222 690,150 820,108 C900,84 960,76 1010,76 C1075,76 1111,100 1111,146 C1111,200 1060,262 985,330 C900,406 800,474 700,535 C590,602 440,672 320,709 C265,728 220,741 180,741 C130,741 99,722 99,688 C99,630 160,545 240,470 C295,420 350,385 405,362 C340,415 285,465 245,512 C205,560 190,592 190,618 C190,652 220,671 268,671 C340,671 430,640 560,580 C690,520 790,448 880,358 C950,288 986,232 986,190 C986,152 950,133 890,133 C800,133 690,170 560,226 C490,258 430,285 375,314 Z";

        public static string Sign(string page)
        {
            switch (page)
            {
                case "Hub": return "\uE80F"; case "Games": return "\uE7FC"; case "Apps": return "\uE71D"; case "Library": return "\uE8F1"; case "Store": return "\uE719"; case "Search": return "\uE721"; case "Settings": return "\uE713";
                case "Profile": return "\uE77B"; case "Look": return "\uE790"; case "Background": return "\uE7F4"; case "Sound": return "\uE767"; case "Controls": return "\uE7FC"; case "Emulators": return "\uE950"; case "System": return "\uE7F8"; case "Credits": return "\uE946";
                default: return "\uE7C3";
            }
        }
        public static TextBlock Letter(string page, double size, Brush ink) { return Signs.Text(Sign(page)[0], size * 1.75); } static TextBlock Letter0(string page, double size, Brush ink) { return new TextBlock { Text = Sign(page), FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = Math.Max(1, size), Foreground = ink }; }

        // ------------------------------------------------------------------ the mark

        static Geometry[] ring;
        /// <summary>The whole ring, what lies behind the ball, and what lies before it. On a sheet of 1210 x 817.</summary>
        public static Geometry RingPart(string part)
        {
            if (ring == null)
            {
                Geometry whole = Geometry.Parse(Ring); whole.Freeze();
                PathGeometry far = new PathGeometry(new[] { new PathFigure(new Point(-380, 997), new PathSegment[] { new LineSegment(new Point(1620, -229), false), new LineSegment(new Point(1620, -1116), false), new LineSegment(new Point(-380, -1116), false) }, true) });
                Geometry near = far.Clone(); near.Transform = new TranslateTransform(0, -2.5);
                Geometry back = Geometry.Combine(Geometry.Combine(whole, far, GeometryCombineMode.Intersect, null, .05, ToleranceType.Absolute), new EllipseGeometry(new Point(620, 384), 196.7, 196.7), GeometryCombineMode.Exclude, null, .05, ToleranceType.Absolute);
                Geometry front = Geometry.Combine(whole, near, GeometryCombineMode.Exclude, null, .05, ToleranceType.Absolute); back.Freeze(); front.Freeze();
                ring = new[] { whole, back, front };
            }
            return ring[part == "Behind" ? 1 : part == "Before" ? 2 : 0];
        }
        static Color Mix(Color a, Color b, double t) { return Color.FromArgb(a.A, (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
        /// <summary>Metal: the same colour, brighter and darker along the ring.</summary>
        public static Brush Metal(Color c)
        {
            LinearGradientBrush b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(130, 760), EndPoint = new Point(1130, 170) };
            foreach (double[] s in new[] { new[] { .22, 0 }, new[] { 0, .15 }, new[] { .42, .45 }, new[] { .04, .72 }, new[] { 0, .88 }, new[] { .28, 1.0 } }) b.GradientStops.Add(new GradientStop(Mix(c, Colors.Black, s[0]), s[1]));
            b.Freeze(); return b;
        }

        public static Brush Clear(Color c, params double[] strongAt)
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i + 1 < strongAt.Length; i += 2) { Color k = c; k.A = (byte)(c.A * strongAt[i]); b.GradientStops.Add(new GradientStop(k, strongAt[i + 1])); }
            b.Freeze(); return b;
        }

        /// <summary>Light from the upper left and night at the lower right: a flat round picture becomes a ball.</summary>
        public static void Globe(Canvas c, double w, double h)
        {
            Color n = Color.FromRgb(2, 5, 12); RadialGradientBrush dark = new RadialGradientBrush { Center = new Point(.38, .35), GradientOrigin = new Point(.38, .35), RadiusX = .8, RadiusY = .8 };
            foreach (double[] s in new[] { new[] { 0.0, 0 }, new[] { 0, .52 }, new[] { 66, .76 }, new[] { 158, .93 }, new[] { 200.0, 1 } }) dark.GradientStops.Add(new GradientStop(Color.FromArgb((byte)s[0], n.R, n.G, n.B), s[1]));
            RadialGradientBrush light = new RadialGradientBrush { Center = new Point(.36, .19), GradientOrigin = new Point(.36, .19), RadiusX = .32, RadiusY = .18 };
            light.GradientStops.Add(new GradientStop(Color.FromArgb(62, 255, 255, 255), 0)); light.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), .45)); light.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            dark.Freeze(); light.Freeze(); Geometry g = new EllipseGeometry(new Rect(0, 0, w, h)); g.Freeze();
            c.Children.Add(new WPath { Data = g, Fill = dark }); c.Children.Add(new WPath { Data = g, Fill = light });
            LinearGradientBrush rim = new LinearGradientBrush(Color.FromArgb(170, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), new Point(.1, .05), new Point(.62, .72)); rim.Freeze(); c.Children.Add(new WPath { Data = g, Stroke = rim, StrokeThickness = 1.8 });
        }

        /// <summary>Fine strands of light through two corners across from each other.</summary>
        public static Geometry Strands(double w, double h)
        {
            StreamGeometry s = new StreamGeometry();
            using (StreamGeometryContext k = s.Open()) for (int i = 0; i < 26; i++)
                {
                    double u = i / 25.0, v = Math.Sin(i * 2.4) * .5 + .5;
                    k.BeginFigure(new Point(w * (.60 + .07 * u), -4), false, false); k.BezierTo(new Point(w * (.80 + .03 * v), h * (.06 + .05 * u)), new Point(w * (.93 + .03 * u), h * (.22 + .06 * v)), new Point(w + 4, h * (.52 + .12 * v)), true, true);
                    k.BeginFigure(new Point(-4, h * (.42 + .12 * v)), false, false); k.BezierTo(new Point(w * (.05 + .03 * u), h * (.72 + .05 * v)), new Point(w * (.18 + .04 * v), h * (.92 + .04 * u)), new Point(w * (.36 + .07 * u), h + 4), true, true);
                }
            s.Freeze(); return s;
        }

        // ------------------------------------------------------------------ clouds

        static double Corner(int x, int y, int seed, double dx, double dy)
        {
            int h = unchecked(x * 374761393 + y * 668265263 + seed * 1274126177); h = unchecked((h ^ (h >> 13)) * 1103515245);
            double a = ((h ^ (h >> 16)) & 0xffff) / 65536.0 * Math.PI * 2; return Math.Cos(a) * dx + Math.Sin(a) * dy;
        }
        static double Soft(double t) { return t * t * t * (t * (t * 6 - 15) + 10); }
        static double Noise(double x, double y, int seed)
        {
            double sum = 0, k = 1;
            for (int o = 0; o < 5; o++)
            {
                int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); double fx = x - x0, fy = y - y0, u = Soft(fx), v = Soft(fy);
                double a = Corner(x0, y0, seed + o, fx, fy), b = Corner(x0 + 1, y0, seed + o, fx - 1, fy), c = Corner(x0, y0 + 1, seed + o, fx, fy - 1), d = Corner(x0 + 1, y0 + 1, seed + o, fx - 1, fy - 1);
                a += (b - a) * u; c += (d - c) * u; sum += (a + (c - a) * v) * k; x *= 2; y *= 2; k *= .5;
            }
            return sum;
        }

        static readonly Dictionary<string, Brush> clouds = new Dictionary<string, Brush>();
        /// <summary>The same sides fade away as with a soft edge, but in the shape of clouds. Worked out once for every size.</summary>
        public static Brush Clouds(double w, double h, double[] fade)
        {
            string key = (int)w + "x" + (int)h + "|" + string.Join(",", fade.Select(f => (int)f)); Brush made; if (clouds.TryGetValue(key, out made)) return made;
            double each = Math.Max(4, Math.Max(w / 480, h / 320)); int mw = Math.Max(2, (int)(w / each)), mh = Math.Max(2, (int)(h / each)); byte[] a = new byte[mw * mh * 4];
            for (int y = 0; y < mh; y++) for (int x = 0; x < mw; x++)
                {
                    double px = (x + .5) / mw, py = (y + .5) / mh, sum = 0;
                    double[] far = { px, 1 - px, py, 1 - py };
                    for (int i = 0; i < 4; i++) if (fade[i] > 0) { double t = 1 - far[i] / (fade[i] / 100); if (t > 0) sum += t * t; }
                    double inside = 1 - Math.Sqrt(sum); // 1 where the picture is whole, 0 at the edge
                    double v = 1; if (inside < 1) { double rough = Noise(px * w * .009, py * h * .013, 7); v = Math.Max(0, Math.Min(1, (inside - .42 + rough * .5) * 3.2 + .5)); v *= Math.Max(0, Math.Min(1, inside * 5)); v = v * v * (3 - 2 * v); }
                    a[(y * mw + x) * 4 + 3] = (byte)(255 * v);
                }
            BitmapSource s = BitmapSource.Create(mw, mh, 96, 96, PixelFormats.Bgra32, null, a, mw * 4); s.Freeze(); made = new ImageBrush(s) { Stretch = Stretch.Fill }; made.Freeze();
            if (clouds.Count > 40) clouds.Clear(); clouds[key] = made; return made;
        }

        // ------------------------------------------------------------------ covers in groups, one group for each platform

        public struct Spot { public double X, Y, W, H, See; }
        public class Tag { public string Text; public double X, Y, W; public bool On, Middle; }

        /// <summary>Shelves: a row for each platform, the covers lie on each other. Towers: they stand on the ground side by side.</summary>
        public static Dictionary<int, Spot> Groups(string style, List<int> ids, int now, double w, double h, double gap, int tall, double grow, List<Tag> tags)
        {
            Dictionary<int, Spot> all = new Dictionary<int, Spot>(); tall = tall <= 0 ? 3 : tall;
            if (ids.Count > 36) ids = ids.Skip(Math.Max(0, ids.IndexOf(now)) / 36 * 36).Take(36).ToList();
            List<List<int>> groups = ids.GroupBy(i => Game.All[i].Platform ?? "").OrderByDescending(g => g.Count()).Select(g => g.ToList()).ToList(); if (groups.Count == 0) return all;
            if (style == "Shelves")
            {
                int at = Math.Max(0, groups.FindIndex(g => g.Contains(now))), first = Math.Max(0, Math.Min(groups.Count - tall, at - tall / 2)); double row = h / tall, label = w * .2;
                for (int r = 0; r < tall && first + r < groups.Count; r++)
                {
                    List<int> g = groups[first + r]; bool on = first + r == at; double big = row * .96, small = big / Math.Max(1, grow), cw = small / 1.5, room = w - label - big / 1.5 - 12, step = Math.Max(14, Math.Min(cw + gap, room / g.Count)), x = label;
                    tags.Add(new Tag { Text = Game.All[g[0]].Platform + "\n" + g.Count, X = 0, Y = r * row + row / 2 - 34, W = label - 20, On = on });
                    foreach (int id in g) { bool me = id == now; double hh = me ? big : small, see = me ? big / 1.5 + 12 : step; all[id] = new Spot { X = x, Y = r * row + (row - hh) / 2, W = hh / 1.5, H = hh, See = id == g[g.Count - 1] || me ? hh / 1.5 : step }; x += see; }
                }
                return all;
            }
            double space = w * .035, foot = 76, bend = h * .045; int cols = groups.Sum(g => (g.Count + tall - 1) / tall);
            double cell = Math.Max(20, Math.Min((w - space * (groups.Count - 1) - gap * (cols - groups.Count)) / cols, (h - foot - bend - gap * (tall - 1)) / tall / 1.5)), high = cell * 1.5, wide = cols * cell + space * (groups.Count - 1) + gap * (cols - groups.Count), left = (w - wide) / 2;
            foreach (List<int> g in groups)
            {
                int n = (g.Count + tall - 1) / tall; double gw = n * cell + (n - 1) * gap, u = (left + gw / 2 - w / 2) / (w / 2), ground = h - foot - bend * (1 - u * u);
                for (int k = 0; k < g.Count; k++) { int col = k / tall, in1 = Math.Min(tall, g.Count - col * tall); all[g[k]] = new Spot { X = left + col * (cell + gap), Y = ground - (in1 - k % tall) * (high + gap) + gap, W = cell, H = high, See = cell }; }
                tags.Add(new Tag { Text = Game.All[g[0]].Platform + "\n" + g.Count, X = left - 60, Y = ground + 14, W = gw + 120, On = g.Contains(now), Middle = true }); left += gw + space;
            }
            return all;
        }
    }
}
