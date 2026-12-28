using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using WPath = System.Windows.Shapes.Path;

namespace GStudio
{
    /// <summary>What a place is made of: walls and cloth, light that falls on them, air, and the shadows of the things in it.
    /// Everything is worked out here from numbers. No picture comes with it, so a theme stays small and is free to share.</summary>
    static class Scene
    {
        public static readonly string[] Materials = new[] { "Plaster", "Concrete", "Wood", "Marble", "Linen", "Paper", "Metal", "Silk" }.Concat(MoreWalls.Names).ToArray();
        public static readonly string[] Lights = new[] { "Window", "Leaves", "Blinds", "Beams", "Glow" }.Concat(MoreLight.Lights).ToArray();
        public static readonly string[] Lands = new[] { "Mountains" }.Concat(MoreLands.Names).Concat(MoreHalls.Names).ToArray(); // whole pictures, worked out from the colours of the sky, the ground and the light
        public static readonly string[] Airs = new[] { "Mist", "Stars" }.Concat(MoreLight.Airs).ToArray();
        public static readonly string[] Styles = Materials.Concat(Lights).Concat(Lands).Concat(Airs).ToArray();
        public static readonly string[] Moves = { "Still", "Sways", "Drifts", "Breathes" };

        // ------------------------------------------------------------------ noise

        public static double Hash(int x, int y, int s) { int h = unchecked(x * 374761393 + y * 668265263 + s * 1274126177); h = unchecked((h ^ (h >> 13)) * 1103515245); return ((h ^ (h >> 16)) & 0xffff) / 65535.0; }
        public static double Value(double x, double y, int s)
        {
            int a = (int)Math.Floor(x), b = (int)Math.Floor(y); double u = x - a, v = y - b; u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10);
            double p = Hash(a, b, s), q = Hash(a + 1, b, s), r = Hash(a, b + 1, s), t = Hash(a + 1, b + 1, s); return (p + (q - p) * u) * (1 - v) + (r + (t - r) * u) * v;
        }
        /// <summary>Rough at every size, around 0, about -0.5 to 0.5.</summary>
        public static double Rough(double x, double y, int s, int deep) { double sum = 0, k = .5; for (int i = 0; i < deep; i++) { sum += (Value(x, y, s + i * 17) - .5) * k; x = x * 2.03 + 13.7; y = y * 2.03 + 7.1; k *= .5; } return sum; }
        public static double Step(double a, double b, double v) { v = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return v * v * (3 - 2 * v); }

        // ------------------------------------------------------------------ made pictures

        public static string Hex(Color c) { return "#" + c.A.ToString("X2") + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        public static bool Is(string key) { return key != null && key.StartsWith("made:"); }
        public static string Key(Block b, Theme t)
        {
            int seed = Math.Max(1, Math.Min(99, (int)b.Slot + 1)); Color ink = t.Ink(b.Ink), fill = t.Ink(b.Fill);
            if (Materials.Contains(b.Style)) return "made:" + b.Style + ":" + seed + ":0:" + (Bright(fill) ? "dark" : "light") + ":" + (MoreWalls.Two.Contains(b.Style) ? Hex(ink) : "");
            if (b.Style == "Mountains") return "made:Mountains:" + seed + ":0:" + Hex(ink) + ":" + Hex(fill);
            if (Lands.Contains(b.Style)) return "made:" + b.Style + ":" + seed + ":0:" + Hex(ink) + ":" + Hex(fill) + ":" + Hex(t.Ink(b.LineInk)) + ":" + t.Sun;
            return "made:" + b.Style + ":" + seed + ":" + (int)b.Blur + ":" + Hex(ink) + ":";
        }
        static bool Bright(Color c) { return .3 * c.R + .59 * c.G + .11 * c.B > 118; }

        /// <summary>Called beside the screen, by Pics.</summary>
        public static BitmapSource Make(string key)
        {
            string[] p = key.Split(':'); string what = p[1]; int seed = int.Parse(p[2]) * 101; double soft = int.Parse(p[3]);
            if (Materials.Contains(what)) return Material(what, seed, p[4] == "dark", p[5] == "" ? Colors.Gray : (Color)ColorConverter.ConvertFromString(p[5]));
            Color ink = (Color)ColorConverter.ConvertFromString(p[4]);
            if (what == "Mountains") return Mountains(seed, ink, (Color)ColorConverter.ConvertFromString(p[5]));
            if (Lands.Contains(what)) { Color near = (Color)ColorConverter.ConvertFromString(p[5]), lamp = (Color)ColorConverter.ConvertFromString(p[6]); return MoreLands.Make(what, seed, ink, near, lamp, p[7]) ?? MoreHalls.Make(what, seed, ink, near, lamp, p[7]); }
            if (what == "Stars") return Stars(seed, ink);
            return Light(what, seed, soft, ink);
        }
        public static BitmapSource Done(byte[] px, int w, int h) { BitmapSource s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4); s.Freeze(); return s; }

        /// <summary>Only light and dark, to lie over a colour: so a wall can have any colour.</summary>
        static BitmapSource Material(string what, int s, bool onBright, Color ink)
        {
            BitmapSource own = MoreWalls.Paint(what, s, onBright, ink); if (own != null) return own; bool glossy = what == "Silk" || MoreWalls.Glossy.Contains(what);
            const int w = 1920, h = 1080; byte[] px = new byte[w * h * 4]; Func<int, int, double> f = MoreWalls.Shade(what, s, onBright);
            if (f == null) switch (what)
            {
                case "Concrete":
                    f = delegate(int x, int y)
                    {
                        double v = Rough(x / 420.0, y / 300.0, s, 5) * .34 + Rough(x / 60.0, y / 46.0, s + 3, 4) * .16 + (Hash(x, y, s) - .5) * .05, pit = Value(x / 7.0, y / 7.0, s + 9); if (pit > .93) v -= (pit - .93) * 3.2;
                        double sx = Math.Abs((x + 320) % 640 - 320), sy = Math.Abs((y + 60) % 540 - 270); sx = Math.Min((x + 320) % 640, 640 - (x + 320) % 640); sy = Math.Min((y + 180) % 540, 540 - (y + 180) % 540); double seam = Math.Min(sx, sy);
                        if (seam < 2.5) v -= .26; else if (seam < 5) v += .07; double hx = (x + 320) % 640, hy = (y + 180) % 540; hx = Math.Min(Math.Abs(hx - 90), Math.Abs(hx - 550)); hy = Math.Min(Math.Abs(hy - 80), Math.Abs(hy - 460)); double d = Math.Sqrt(hx * hx + hy * hy);
                        return v - .30 * (1 - Step(8, 11, d)) + .08 * (1 - Step(11, 14, d)) * Step(9, 11, d);
                    }; break;
                case "Wood":
                    f = delegate(int x, int y)
                    {
                        int row = y / 180; double fy = y % 180, off = Hash(row, 5, s) * 900, tone = (Hash(row, 1, s) - .5) * .16; double bend = Rough((x + off) / 520.0, y / 90.0, s + row, 4) * 5.2, ring = Math.Sin((y / 11.0 + bend * 6.0));
                        double fine = Value((x + off) / 90.0, y / 1.7, s + 4) - .5, pore = Value((x + off) / 34.0, y / 2.2, s + 6); double v = tone + ring * .055 + fine * .13 + Rough((x + off) / 700.0, y / 60.0, s + 8, 3) * .2 - (pore > .86 ? (pore - .86) * 1.1 : 0);
                        double edge = Math.Min(fy, 180 - fy); if (edge < 2) v -= .42; else if (fy < 5) v += .10; else if (edge < 7) v -= .10; return v;
                    }; break;
                case "Marble":
                    f = delegate(int x, int y)
                    {
                        double u = x / 520.0, q = y / 520.0, e = u * .82 + q * .57, l = -u * .57 + q * .82, wx = Rough(u * 1.1, q * 1.1, s, 6) * 1.5, wy = Rough(u * 1.1 + 9, q * 1.1 + 4, s + 5, 6) * 1.5, a = Math.Abs(Rough(e * .42 + wx * .5, l * 1.25 + wy, s + 11, 2)), b = Math.Abs(Rough(e * .8 + wx, l * 2.3 + wy * 1.6, s + 23, 2));
                        double vein = Math.Pow(1 - Math.Min(1, a * 7), 3) * .5 + Math.Pow(1 - Math.Min(1, b * 13), 4) * .24; return Rough(e * .6 + wx, l * 1.4 + wy, s + 31, 4) * .20 + (onBright ? -vein * .62 : vein * .62);
                    }; break;
                case "Linen":
                    f = delegate(int x, int y)
                    {
                        double wx = x + Rough(x / 40.0, y / 90.0, s, 2) * 5, wy = y + Rough(x / 90.0, y / 40.0, s + 2, 2) * 5; int tx = (int)(wx / 4), ty = (int)(wy / 4); bool over = ((tx + ty) & 1) == 0; double fx = wx / 4 - tx - .5, fy = wy / 4 - ty - .5;
                        double thread = over ? (Value(ty * 3.1, x / 60.0, s + 5) - .5) * .20 + .06 - fy * fy * .36 : (Value(tx * 3.1, y / 60.0, s + 7) - .5) * .20 - .03 - fx * fx * .36; return thread + Rough(x / 380.0, y / 380.0, s + 9, 3) * .16;
                    }; break;
                case "Paper":
                    f = delegate(int x, int y) { double a = Rough(x / 9.0, y / 9.0, s, 3), b = Rough((x + 1.5) / 9.0, (y + 1.5) / 9.0, s, 3); return (a - b) * .75 + Rough(x / 500.0, y / 400.0, s + 5, 3) * .13 + (Hash(x, y, s) - .5) * .035; }; break;
                case "Metal":
                    f = delegate(int x, int y) { double line = Value(x / 260.0, y * 1.0, s) - .5, thin = Value(x / 70.0, y * 1.0, s + 3) - .5; double band = Math.Sin(x / 1920.0 * 7.4 + Hash(1, 1, s) * 6 + y / 1080.0 * .9); return line * .15 + thin * .08 + band * .10 + Math.Pow(Math.Max(0, band), 6) * .10; }; break;
                case "Silk": // folds, lit from above
                    Func<double, double, double> high = delegate(double x, double y) { double u = x / 1920 * 1.78, q = y / 1080, b = Rough(u * .8 + 3, q * .8, s, 2) * 5, d = u * .62 + q * 1.0 + b * .34; return Math.Sin(d * 8.5 + Math.Sin(u * 2.1 - q * 1.3 + b) * 1.1) * .62 + Math.Sin(d * 17 + u * 2.6 + b * 2) * .20 + Math.Sin(d * 4 - u * 3) * .4; };
                    f = delegate(int x, int y) { double a = high(x, y), dx = high(x + 5, y) - a, dy = high(x, y + 5) - a, v = (dx * .45 - dy) * 13; v = v / Math.Sqrt(1 + v * v); return (v > 0 ? v * v * .30 + v * .06 : v * .46) + a * .05 + (Hash(x, y, s) - .5) * .012; }; break;
                default: // Plaster
                    f = delegate(int x, int y) { double r = x * .8 + y * .6, t = -x * .6 + y * .8; return Rough(x / 460.0, y / 330.0, s, 4) * .20 + Rough(r / 170.0, t / 30.0, s + 3, 4) * .055 + (Rough(x / 11.0, y / 11.0, s + 5, 2) - Rough((x + 1.6) / 11.0, (y + 1.6) / 11.0, s + 5, 2)) * .20 + (Hash(x, y, s) - .5) * .035; }; break;
            }
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0, o = y * w * 4; x < w; x++, o += 4) { double v = f(x, y); if (v > 0 && !onBright && !glossy) v *= .5; if (v > 0) px[o] = px[o + 1] = px[o + 2] = 255; px[o + 3] = (byte)(Math.Min(.8, Math.Abs(v)) * 255 + Hash(x, y, 77)); }
            });
            return Done(px, w, h);
        }

        // ------------------------------------------------------------------ light

        public static void Soften(float[] a, int w, int h, int r)
        {
            if (r < 1) return; float[] b = new float[a.Length];
            for (int i = 0; i < 3; i++) { Pass(a, b, w, h, 1, w, r); Pass(b, a, h, w, w, 1, r); }
        }
        static void Pass(float[] from, float[] to, int n, int lines, int step, int next, int r)
        {
            Parallel.For(0, lines, delegate(int y)
            {
                int o = y * next; double sum = 0; for (int i = -r; i <= r; i++) sum += from[o + Math.Max(0, Math.Min(n - 1, i)) * step];
                for (int x = 0; x < n; x++) { to[o + x * step] = (float)(sum / (2 * r + 1)); sum += from[o + Math.Min(n - 1, x + r + 1) * step] - from[o + Math.Max(0, x - r) * step]; }
            });
        }

        /// <summary>The sun through a window: leaning panes in groups of three.</summary>
        static double Panes(double x, double y, int s)
        {
            double v = y + x * .30 + Hash(1, 2, s) * 300, u = x + v * .74 + Hash(3, 1, s) * 700; double group = u / 1010 - Math.Floor(u / 1010); if (group > .62) return 0;
            double one = group / .62 * 3; one -= Math.Floor(one); double row = v / 330; row -= Math.Floor(row); return Step(0, .02, one) * Step(1, .98, one) * (one < .90 ? 1 : 0) * (row < .93 ? 1 : 0);
        }

        /// <summary>A twig with its leaves takes the light away.</summary>
        static void Twig(float[] a, int w, int h, Random r, double x, double y, double way, double length, double leaf)
        {
            double bend = (r.NextDouble() - .5) * 1.1; int n = (int)(length / (leaf * .36));
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n, d = way + bend * t, px = x + Math.Cos(d) * length * t, py = y + Math.Sin(d) * length * t, la = d + (i % 2 == 0 ? 1 : -1) * (.65 + r.NextDouble() * .45), l = leaf * (1.15 - .5 * t) * (.8 + r.NextDouble() * .4), c = Math.Cos(la), e = Math.Sin(la), mx = px + c * l * .55, my = py + e * l * .55;
                int x0 = (int)Math.Max(0, (mx - l * .6)), x1 = (int)Math.Min(w - 1, mx + l * .6), y0 = (int)Math.Max(0, my - l * .6), y1 = (int)Math.Min(h - 1, my + l * .6);
                for (int yy = y0; yy <= y1; yy++) for (int xx = x0; xx <= x1; xx++) { double dx = xx - mx, dy = yy - my, p = (dx * c + dy * e) / (l * .56), q = (-dx * e + dy * c) / (l * .17 * (1.15 - .5 * p)); if (p * p + q * q < 1) a[yy * w + xx] = 0; }
            }
        }

        static BitmapSource Light(string what, int s, double soft, Color ink)
        {
            bool own = MoreLight.Lights.Contains(what) || MoreLight.Airs.Contains(what); int fine = MoreLight.Fine.Contains(what) ? 1 : 2, w = 1920 / fine, h = 1080 / fine; float[] a = new float[w * h];
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0; x < w; x++)
                {
                    double X = x * fine, Y = y * fine, v = 0;
                    if (own) v = MoreLight.At(what, X, Y, s); else switch (what)
                    {
                        case "Window": case "Leaves": v = Panes(X, Y, s); break;
                        case "Blinds": double q = Y + X * .22, u = X + q * .5 + Hash(3, 1, s) * 500, g = u / 1240 - Math.Floor(u / 1240), line = q / 74 - Math.Floor(q / 74); v = line < .60 && g < .74 && Math.Abs(g - .37) > .008 ? 1 : 0; break;
                        case "Beams": double ox = 1500 + Hash(1, 1, s) * 500, dx = X - ox, dy = Y + 320, way = Math.Atan2(dx, dy), far = Math.Sqrt(dx * dx + dy * dy); double ray = Value(way * 11, 3, s) * .62 + Value(way * 29, 9, s) * .38; v = Step(.34, .92, ray) * Math.Pow(Math.Max(0, 1 - far / 2300), 1.25) * (.86 + .5 * Rough(X / 300, Y / 200, s + 4, 3)); break;
                        case "Glow": double gx = (X - 960) / 960, gy = (Y - 540) / 540, d = Math.Min(1, Math.Sqrt(gx * gx + gy * gy)); d = .5 + .5 * Math.Cos(d * Math.PI); v = Math.Pow(d, 1.45); break;
                        default: double body = .5 + Rough(X / 620 + Rough(X / 300, Y / 200, s + 9, 3), Y / 190, s, 5) * 1.5; v = Step(.22, 1.15, body) * Step(.12, .85, Y / 1080) * .95 + Step(.62, 1.05, Y / 1080) * .42; break; // Mist
                    }
                    a[y * w + x] = (float)Math.Max(0, Math.Min(1, v));
                }
            });
            if (what == "Leaves")
            {
                Random r = new Random(s); for (int i = 0; i < 24; i++) Twig(a, w, h, r, r.NextDouble() * w * 1.05, -30 + r.NextDouble() * h * .62, .9 + r.NextDouble() * 1.7, 150 + r.NextDouble() * 150, 44);
            }
            if (own) MoreLight.Stamp(what, a, w, h, s);
            int blur = what == "Glow" || what == "Mist" || MoreLight.Airs.Contains(what) ? 0 : own ? (int)Math.Round((1 + soft * .32) * 2 / fine) : (int)Math.Round(what == "Blinds" ? 1 + soft * .13 : 2 + soft * .32); Soften(a, w, h, blur);
            byte[] px = new byte[w * h * 4];
            Parallel.For(0, h, delegate(int y) { for (int x = 0; x < w; x++) { int o = (y * w + x) * 4; px[o] = ink.B; px[o + 1] = ink.G; px[o + 2] = ink.R; px[o + 3] = (byte)Math.Min(255, a[y * w + x] * ink.A * .999 + (a[y * w + x] > .002 ? Hash(x, y, 5) : 0)); } });
            return Done(px, w, h);
        }

        static BitmapSource Stars(int s, Color ink)
        {
            const int w = 1920, h = 1080; byte[] px = new byte[w * h * 4]; float[] a = new float[w * h]; Random r = new Random(s);
            for (int i = 0; i < 1500; i++)
            {
                double x = r.NextDouble() * w, y = r.NextDouble() * h, big = Math.Pow(r.NextDouble(), 7), size = .55 + big * 1.35, light = (.16 + .5 * r.NextDouble() + big * .5) * (1 - .55 * y / h); if (Value(x / 320, y / 240, s) < .34 && big < .5) continue;
                for (int yy = (int)y - 5; yy <= y + 5; yy++) for (int xx = (int)x - 5; xx <= x + 5; xx++) if (xx >= 0 && yy >= 0 && xx < w && yy < h) { double d = ((xx - x) * (xx - x) + (yy - y) * (yy - y)) / (size * size); a[yy * w + xx] = (float)Math.Min(1, a[yy * w + xx] + light * Math.Exp(-d)); }
            }
            for (int i = 0, o = 0; i < a.Length; i++, o += 4) { px[o] = ink.B; px[o + 1] = ink.G; px[o + 2] = ink.R; px[o + 3] = (byte)(a[i] * ink.A); }
            return Done(px, w, h);
        }

        /// <summary>Ridge behind ridge in the haze. The light of the sky is one colour, the ground close by the other.</summary>
        static BitmapSource Mountains(int s, Color sky, Color near)
        {
            const int w = 1920, h = 1080, rows = 7; byte[] px = new byte[w * h * 4]; double[][] top = new double[rows][];
            for (int k = 0; k < rows; k++)
            {
                double t = k / (rows - 1.0), base1 = 400 + 560 * Math.Pow(t, 1.15), tall = 330 - 150 * t, wide = 640 - 210 * t; double[] l = top[k] = new double[w];
                for (int x = 0; x < w; x++)
                {
                    double sum = 0, amp = .55, f = x / wide + k * 31.7; for (int i = 0; i < 8; i++) { double n = Value(f, k * 7.3, s + i * 13 + k); double ridge = 1 - Math.Abs(n * 2 - 1); sum += (i < 5 ? ridge * ridge : n) * amp; f = f * 2.07 + 5.1; amp *= i < 2 ? .46 : .5; }
                    l[x] = base1 - (sum - .5) * tall;
                    if (k >= rows - 2) { double cell = x / (k == rows - 1 ? 21.0 : 12.0), c = Math.Floor(cell), best = 0; for (int j = -1; j <= 1; j++) { double at = c + j + .2 + Hash((int)c + j, k, s) * .6, up = (.35 + .65 * Hash((int)c + j, k + 9, s)) * (k == rows - 1 ? 60 : 32) * Step(.3, .6, Value((c + j) / 14, k, s + 50)); best = Math.Max(best, up * (1 - Math.Abs(cell - at) * 1.7)); } l[x] -= Math.Max(0, best + (Hash(x / 2, k, s) - .5) * best * .12); } // the tops of trees
                }
            }
            Func<Color, Color, double, double[]> mix = delegate(Color a, Color b, double t) { return new[] { a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t }; };
            Color high = Color.FromRgb((byte)(sky.R * .5 + near.R * .42), (byte)(sky.G * .5 + near.G * .44), (byte)(sky.B * .56 + near.B * .44));
            Parallel.For(0, w, delegate(int x)
            {
                for (int y = 0; y < h; y++)
                {
                    int k = rows - 1; while (k >= 0 && y < top[k][x]) k--; double[] c;
                    if (k < 0) { double v = Step(0, 620, y); c = mix(high, sky, v); double cloud = Step(.02, .30, Rough(x / 520.0, y / 105.0, s + 70, 5)) * .30 * Step(700, 180, y); for (int i = 0; i < 3; i++) c[i] += (255 - c[i]) * cloud * .5; }
                    else
                    {
                        double t = (k + .6) / rows, deep = y - top[k][x]; c = mix(sky, near, Math.Pow(t, .82)); double a = Rough(x / 150.0, y / 96.0, s + k * 5, 4), b = Rough((x + 7) / 150.0, (y - 6) / 96.0, s + k * 5, 4), lit = (a - b) * (.35 + t * .9) * Step(0, 26, deep);
                        for (int i = 0; i < 3; i++) c[i] *= 1 + Math.Max(-.35, Math.Min(.42, lit * 1.5)); double foot = (k == rows - 1 ? 420 : top[k + 1][x] - top[k][x] + 60), haze = Step(.15, 1, deep / Math.Max(60, foot)) * (k == rows - 1 ? 0 : .80 * (1 - t * .42)); c[0] += (sky.R - c[0]) * haze; c[1] += (sky.G - c[1]) * haze; c[2] += (sky.B - c[2]) * haze;
                    }
                    int o = (y * w + x) * 4; double z = Hash(x, y, 3) - .5; px[o] = B(c[2] + z); px[o + 1] = B(c[1] + z); px[o + 2] = B(c[0] + z); px[o + 3] = 255;
                }
            });
            return Done(px, w, h);
        }
        public static byte B(double v) { return (byte)Math.Max(0, Math.Min(255, Math.Round(v))); }

        // ------------------------------------------------------------------ depth

        static readonly Dictionary<string, BitmapSource> kept = new Dictionary<string, BitmapSource>();
        public static Color Mix(Color a, Color b, double t) { return Color.FromArgb(a.A, B(a.R + (b.R - a.R) * t), B(a.G + (b.G - a.G) * t), B(a.B + (b.B - a.B) * t)); }
        static int Side(Theme t) { return t.Sun == "Right" ? -1 : t.Sun == "Left" ? 1 : 0; } // where the shadows go

        /// <param name="how">Cast: behind the thing. Hole: into an opening. Floor: on the ground before it.</param>
        static BitmapSource Shade(string how, string shape, double w, double h, double corner, double depth, Theme t, out Rect at)
        {
            double far = 8 + depth * .62, dx = Side(t) * depth * (how == "Hole" ? .22 : .34), dy = depth * (how == "Hole" ? .20 : .36), pad = Math.Ceiling(far * 1.7 + depth * .4), run = Math.Min(h * .26, 96); if (how == "Floor") { pad = Math.Ceiling(run * 1.3 + 16); }
            at = new Rect(-pad, -pad, w + 2 * pad, h + 2 * pad); if (how == "Floor") at = new Rect(-pad, h - 24, w + 2 * pad, run + 70); Color dark = Mix(t.Ink("Back"), Colors.Black, .76);
            string key = how + shape + (int)w + "x" + (int)h + "|" + (int)corner + "|" + (int)depth + "|" + t.Sun + Hex(dark); BitmapSource s; if (kept.TryGetValue(key, out s)) return s;
            double k = Math.Min(1, 300 / Math.Max(at.Width, at.Height)); int bw = Math.Max(2, (int)Math.Ceiling(at.Width * k)), bh = Math.Max(2, (int)Math.Ceiling(at.Height * k)); DrawingVisual v = new DrawingVisual();
            using (DrawingContext c = v.RenderOpen())
            {
                c.PushTransform(new ScaleTransform(bw / at.Width, bh / at.Height)); c.PushTransform(new TranslateTransform(-at.X, -at.Y));
                if (how == "Floor")
                {
                    double lean = Side(t) * run * .95; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext q = g.Open()) { q.BeginFigure(new Point(5, h - 7), true, true); q.PolyLineTo(new[] { new Point(w - 5, h - 7), new Point(w + lean + (lean == 0 ? 10 : 0), h + run), new Point(lean - (lean == 0 ? 10 : 0), h + run) }, false, false); }
                    c.DrawGeometry(new LinearGradientBrush(Colors.Black, Color.FromArgb(0, 0, 0, 0), new Point(0, .05), new Point(0, 1)), null, g);
                }
                else c.DrawGeometry(Brushes.Black, null, Shapes.Make(shape, w, h, corner));
            }
            RenderTargetBitmap m = new RenderTargetBitmap(bw, bh, 96, 96, PixelFormats.Pbgra32); m.Render(v); byte[] px = new byte[bw * bh * 4]; m.CopyPixels(px, bw * 4, 0);
            float[] a = new float[bw * bh], b = new float[a.Length]; for (int i = 0; i < a.Length; i++) a[i] = how == "Hole" ? 1 - px[i * 4 + 3] / 255f : px[i * 4 + 3] / 255f; Array.Copy(a, b, a.Length);
            double strong = .55 + .45 * depth / 100;
            if (how == "Floor") Soften(a, bw, bh, Math.Max(1, (int)Math.Round(5 * k))); else { Soften(a, bw, bh, Math.Max(1, (int)Math.Round(far * .52 * k))); Soften(b, bw, bh, (int)Math.Round(far * .13 * k)); }
            int ox = (int)Math.Round(dx * k), oy = (int)Math.Round(dy * k), nx = (int)Math.Round(dx * .22 * k), ny = (int)Math.Round(dy * .26 * k); double edge = how == "Hole" ? 1 : 0;
            for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++)
                {
                    double u; if (how == "Floor") u = a[y * bw + x] * .62;
                    else { int x1 = x - ox, y1 = y - oy, x2 = x - nx, y2 = y - ny; double far1 = x1 < 0 || y1 < 0 || x1 >= bw || y1 >= bh ? edge : a[y1 * bw + x1], close = x2 < 0 || y2 < 0 || x2 >= bw || y2 >= bh ? edge : b[y2 * bw + x2]; u = 1 - (1 - far1 * (how == "Hole" ? .62 : .46)) * (1 - close * (how == "Hole" ? .5 : .34)); }
                    int o = (y * bw + x) * 4; px[o] = dark.B; px[o + 1] = dark.G; px[o + 2] = dark.R; px[o + 3] = (byte)Math.Min(255, u * strong * 255 + (u > .004 ? Hash(x, y, 9) * .9 : 0));
                }
            s = Done(px, bw, bh); if (kept.Count > 400) kept.Clear(); kept[key] = s; return s;
        }
        static void Lay(Canvas to, BitmapSource s, Rect at, Geometry clip)
        {
            ImageBrush look = new ImageBrush(s) { Stretch = Stretch.Fill }; look.Freeze(); WPath i = new WPath { Data = new RectangleGeometry(new Rect(0, 0, at.Width, at.Height)), Fill = look }; // a path, not an Image: on a mirrored page the shadows must be mirrored too
            Canvas.SetLeft(i, at.X); Canvas.SetTop(i, at.Y);
            if (clip != null) { Geometry g = clip.Clone(); g.Transform = new TranslateTransform(-at.X, -at.Y); g.Freeze(); i.Clip = g; } to.Children.Add(i);
        }
        static Brush Sunny(Theme t, params object[] stops)
        {
            int side = Side(t); LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(side < 0 ? 1 : side > 0 ? 0 : .5, 0), EndPoint = new Point(side < 0 ? 0 : side > 0 ? 1 : .5, side == 0 ? 1 : .8) };
            for (int i = 0; i < stops.Length; i += 2) b.GradientStops.Add(new GradientStop((Color)stops[i], Convert.ToDouble(stops[i + 1]))); b.Freeze(); return b;
        }

        /// <summary>What lies behind a piece: its shadows and its rim. Null when it has none.</summary>
        public static Canvas Under(Block b, Theme t, string shape, double w, double h, double corner)
        {
            if (b.Depth <= 0 && b.Rim <= 0 && !b.Floor) return null; Canvas c = new Canvas { IsHitTestVisible = false }; double r = b.Rim; Rect at; BitmapSource s;
            if (b.Floor) { s = Shade("Floor", shape, w, h, corner, 50, t, out at); Lay(c, s, at, null); }
            if (b.Depth > 0 && (!b.Hole || r > 0)) { s = Shade("Cast", shape, w + 2 * r, h + 2 * r, corner + r, b.Depth, t, out at); at.Offset(-r, -r); Lay(c, s, at, null); }
            if (r > 0)
            {
                Color k = t.Ink(b.LineInk); WPath p = new WPath { Data = Shapes.Make(shape, w + 2 * r, h + 2 * r, corner + r), Fill = Sunny(t, Mix(k, Colors.White, .5), 0, k, .45, Mix(k, Colors.Black, .16), 1) }; Canvas.SetLeft(p, -r); Canvas.SetTop(p, -r); c.Children.Add(p);
                WPath e = new WPath { Data = Shapes.Make(shape, w + 2 * r - 1.5, h + 2 * r - 1.5, corner + r), Stroke = Sunny(t, Color.FromArgb(200, 255, 255, 255), 0, Color.FromArgb(0, 255, 255, 255), .5, Color.FromArgb(50, 0, 0, 0), 1), StrokeThickness = 1.5 }; Canvas.SetLeft(e, .75 - r); Canvas.SetTop(e, .75 - r); c.Children.Add(e);
            }
            return c;
        }
        /// <summary>What lies on it: the shadow in an opening, or the light along its upper edge.</summary>
        public static Canvas Over(Block b, Theme t, string shape, double w, double h, double corner)
        {
            if (b.Depth <= 0) return null; Canvas c = new Canvas { IsHitTestVisible = false }; Rect at;
            if (b.Hole) { BitmapSource s = Shade("Hole", shape, w, h, corner, b.Depth, t, out at); Lay(c, s, at, Shapes.Make(shape, w, h, corner)); return c; }
            WPath e = new WPath { Data = Shapes.Make(shape, Math.Max(1, w - 1.5), Math.Max(1, h - 1.5), corner), Stroke = Sunny(t, Color.FromArgb(130, 255, 255, 255), 0, Color.FromArgb(16, 255, 255, 255), .45, Color.FromArgb(46, 0, 0, 0), 1), StrokeThickness = 1.5 }; Canvas.SetLeft(e, .75); Canvas.SetTop(e, .75); c.Children.Add(e); return c;
        }
        /// <summary>A plate is a little lighter above than below.</summary>
        public static Brush Sheen()
        {
            LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; b.GradientStops.Add(new GradientStop(Color.FromArgb(34, 255, 255, 255), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), .5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), .5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(24, 0, 0, 0), 1)); b.Freeze(); return b;
        }
        /// <summary>The wall is brighter on the side of the light.</summary>
        public static Brush Fall(Theme t) { return Sunny(t, Color.FromArgb(40, 255, 255, 255), 0, Color.FromArgb(0, 255, 255, 255), .42, Color.FromArgb(0, 0, 0, 0), .42, Color.FromArgb(50, 0, 0, 0), 1); }
    }

    class SceneView : View
    {
        protected override void Build()
        {
            if (P.Live) IsHitTestVisible = false;
            string shape = B.Shape == "" ? "Sharp" : B.Shape; double corner = B.Corner < 0 ? 0 : B.Corner; bool late = false; Geometry form = Shapes.Make(shape, B.W, B.H, corner); bool wall = Scene.Materials.Contains(B.Style);
            Canvas under = Scene.Under(B, T, shape, B.W, B.H, corner); if (under != null) In.Children.Add(under);
            if (wall) { In.Children.Add(new WPath { Data = form, Fill = T.Paint(B.Fill) }); In.Children.Add(new WPath { Data = form, Fill = Scene.Fall(T) }); }
            WPath p = new WPath { Data = form }; In.Children.Add(p); if (P.Live && !wall) Living(p);
            if (Scene.Styles.Contains(B.Style)) Pics.Get(Scene.Key(B, T), 0, null, delegate(BitmapSource s)
            {
                if (s == null) return; ImageBrush b;
                if (wall) { double k = B.Zoom / 100; b = new ImageBrush(s) { Stretch = Stretch.Fill, TileMode = TileMode.FlipXY, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1920 * k, 1080 * k) }; }
                else if (B.Style == "Glow") b = new ImageBrush(s) { Stretch = Stretch.Fill };
                else { double k = Math.Max(B.W / 1920, B.H / 1080) * B.Zoom / 100, vw = Math.Min(1, B.W / (1920 * k)), vh = Math.Min(1, B.H / (1080 * k)); b = new ImageBrush(s) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect((1 - vw) * (.5 + B.MoveX / 100), (1 - vh) * (.5 + B.MoveY / 100), vw, vh) }; }
                b.Freeze(); p.Fill = b; if (late && P.Live) A.To(p, OpacityProperty, 1, 420, 0, null, 0); // it was not ready with the page: it comes softly
            }); late = true;
            Canvas over = Scene.Over(B, T, shape, B.W, B.H, corner); if (over != null) In.Children.Add(over);
            double[] f = PictureView.Edges(B.Fade); if (f[0] > 0 || f[1] > 0) In.OpacityMask = Shapes.Edge(f[0], f[1], false); if (f[2] > 0 || f[3] > 0) p.OpacityMask = Shapes.Edge(f[2], f[3], true);
        }

        /// <summary>Light that lives: leaves in a little wind, mist that goes by, a lamp that breathes. So slow that it is only felt.</summary>
        void Living(WPath p)
        {
            if (Array.IndexOf(Scene.Moves, B.Text) < 1) return; if (B.W < Theme.Wide - 4 || B.H < Theme.High - 4) In.ClipToBounds = true;
            Action<IAnimatable, DependencyProperty, double, double, double> go = delegate(IAnimatable o, DependencyProperty d, double a, double b, double seconds) { DoubleAnimation m = new DoubleAnimation(a, b, TimeSpan.FromSeconds(seconds)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; Timeline.SetDesiredFrameRate(m, 40); o.BeginAnimation(d, m); };
            if (B.Text == "Breathes") { go(In, OpacityProperty, 1, .74, 5.2); return; }
            double w = B.W, h = B.H; TransformGroup g = new TransformGroup(); TranslateTransform t = new TranslateTransform(); g.Children.Add(new ScaleTransform(B.Text == "Sways" ? 1.045 : 1.12, B.Text == "Sways" ? 1.045 : 1.04, w / 2, h / 2));
            if (B.Text == "Sways") { RotateTransform r = new RotateTransform(0, w / 2, -h * .4); g.Children.Add(r); go(r, RotateTransform.AngleProperty, -.34, .34, 7.3); go(t, TranslateTransform.YProperty, -w * .0022, w * .0022, 5.1); } else go(t, TranslateTransform.XProperty, -w * .052, w * .052, 46);
            g.Children.Add(t); p.RenderTransform = g;
        }
    }
}
