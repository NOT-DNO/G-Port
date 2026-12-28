using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GStudio
{
    /// <summary>More walls and cloth. Most of them are first worked out as a height for every point; then the light falls on it from above.</summary>
    static class MoreWalls
    {
        public static readonly string[] Names = { "Brick", "Glazed tiles", "Split stone", "Clay layers", "Slats", "Herringbone", "Curtain", "Corduroy", "Leather", "Terrazzo", "Ribbed glass", "Sand" };
        public static readonly string[] Two = { "Terrazzo" };    // these have a second colour (Block.Ink)
        public static readonly string[] Glossy = { "Glazed tiles", "Ribbed glass", "Leather", "Curtain" }; // their light stays strong on a dark colour too

        const int W = 1920, H = 1080;

        // ------------------------------------------------------------------ tools

        static float[] Map(Func<int, int, double> f)
        {
            float[] z = new float[W * H]; Parallel.For(0, H, delegate(int y) { for (int x = 0, o = y * W; x < W; x++) z[o + x] = (float)f(x, y); }); return z;
        }
        static double At(float[] z, int x, int y) { return z[Math.Max(0, Math.Min(H - 1, y)) * W + Math.Max(0, Math.Min(W - 1, x))]; }
        static double Round(double v) { return v / Math.Sqrt(1 + v * v); }
        /// <summary>What looks up is bright, what looks down is dark. About -1 to 1.</summary>
        static double Slope(float[] z, int x, int y, double strong) { return Round((At(z, x, y + 1) - At(z, x, y - 1)) * .5 * strong); }
        /// <summary>The shadow of what stands out higher up on the wall: 0 to 1. The light falls "fall" down for one step out.</summary>
        static double Cast(float[] z, int x, int y, int far, double fall, double soft)
        {
            double here = At(z, x, y), most = 0; for (int k = 2; k <= far; k += 2) { double d = At(z, x, y - k) - here - k * fall; if (d > most) most = d; } return Math.Min(1, most / soft);
        }
        /// <summary>The two nearest of many scattered points: how far they are, which one is nearest and where it lies.</summary>
        static void Near(double x, double y, int s, double loose, out double f1, out double f2, out double dx, out double dy, out int id)
        {
            int a = (int)Math.Floor(x), b = (int)Math.Floor(y); f1 = f2 = 99; dx = dy = 0; id = 0;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    double px = a + i + .5 + (Scene.Hash(a + i, b + j, s) - .5) * loose - x, py = b + j + .5 + (Scene.Hash(a + i, b + j, s + 7) - .5) * loose - y, d = px * px + py * py;
                    if (d < f1) { f2 = f1; f1 = d; dx = px; dy = py; id = (a + i) * 7919 + (b + j) * 104729; } else if (d < f2) f2 = d;
                }
            f1 = Math.Sqrt(f1); f2 = Math.Sqrt(f2);
        }

        // ------------------------------------------------------------------ the walls

        /// <summary>How much lighter (up to .8) or darker (down to -.8) the wall is at a point of 1920 x 1080. Null: not one of these.</summary>
        public static Func<int, int, double> Shade(string what, int s, bool onBright)
        {
            switch (what)
            {
                case "Brick": return Brick(s, onBright);
                case "Glazed tiles": return Tiles(s, onBright);
                case "Split stone": return Stone(s, onBright);
                case "Clay layers": return Clay(s);
                case "Slats": return Slats(s);
                case "Herringbone": return Herring(s);
                case "Curtain": return Curtain(s, onBright);
                case "Corduroy": return Cord(s);
                case "Leather": return Leather(s, onBright);
                case "Ribbed glass": return Ribbed(s, onBright);
                case "Sand": return Sand(s);
            }
            return null;
        }

        static Func<int, int, double> Brick(int s, bool onBright)
        {
            const double bw = 192, bh = 60; float[] tone = new float[W * H];
            float[] z = Map(delegate(int x, int y)
            {
                double wx = x + Scene.Rough(x / 90.0, y / 34.0, s, 2) * 7, wy = y + Scene.Rough(x / 120.0, y / 50.0, s + 4, 2) * 8; int row = (int)Math.Floor(wy / bh); double u = wx + (row & 1) * bw / 2; int col = (int)Math.Floor(u / bw); double fx = u - col * bw, fy = wy - row * bh;
                double l = fx - 4 - 3 * Scene.Hash(col, row, s + 1), r = bw - fx - 4 - 3 * Scene.Hash(col, row, s + 2), t = fy - 4 - 2.5 * Scene.Hash(col, row, s + 3), b = bh - fy - 4 - 2.5 * Scene.Hash(col, row, s + 5), ex = Math.Min(l, r), ey = Math.Min(t, b);
                double d = ex < 7 && ey < 7 ? 7 - Math.Sqrt((7 - ex) * (7 - ex) + (7 - ey) * (7 - ey)) : Math.Min(ex, ey); d += Scene.Rough(x / 13.0, y / 11.0, s + 6, 3) * 5.5; double body = Scene.Step(-1.5, 5, d);
                double grain = Scene.Rough(x / 16.0, y / 12.0, s + 8, 4), pit = Scene.Value(x / 6.5, y / 5.5, s + 9), old = Scene.Rough(x / 70.0 + col * 5, y / 40.0 + row * 3, s + 11, 3);
                double own = (Scene.Hash(col, row, s + 12) - .5) * .24 - (Scene.Hash(col, row, s + 13) > .86 ? .15 : 0); tone[y * W + x] = (float)(body * (own + old * .26) + (1 - body) * (.05 + grain * .14));
                return body * (7 + Scene.Hash(col, row, s + 14) * 2.5 + (fy / bh - .5) * (Scene.Hash(col, row, s + 15) - .5) * 4) + grain * (1.6 + body * 2.6) - (pit > .88 ? (pit - .88) * 26 * body : 0);
            });
            return delegate(int x, int y) { return tone[y * W + x] + Slope(z, x, y, .62) * .30 - Cast(z, x, y, 12, .72, 5) * .40 + (Scene.Hash(x, y, s) - .5) * .03; };
        }

        /// <summary>Hand-made glazed tiles: every one lies a little differently, so every one catches another piece of the light.</summary>
        static Func<int, int, double> Tiles(int s, bool onBright)
        {
            const double a = 96, b = 1080 / 11.0;
            return delegate(int x, int y)
            {
                double wx = x + Scene.Rough(x / 60.0, y / 60.0, s, 2) * 4, wy = y + Scene.Rough(x / 60.0, y / 60.0, s + 3, 2) * 4; int i = (int)Math.Floor(wx / a), j = (int)Math.Floor(wy / b); double fx = wx - i * a, fy = wy - j * b, u = fx / a - .5, v = fy / b - .5;
                double cut = 2.4 + Scene.Hash(i, j, s + 1) * 1.5, l = fx - cut, r = a - fx - cut, t = fy - cut, f = b - fy - cut, ex = Math.Min(l, r), ey = Math.Min(t, f), d = ex < 5 && ey < 5 ? 5 - Math.Sqrt((5 - ex) * (5 - ex) + (5 - ey) * (5 - ey)) : Math.Min(ex, ey); d += Scene.Rough(x / 15.0, y / 15.0, s + 5, 2) * 2.2;
                if (d < 0) return onBright ? -.20 - .10 * Scene.Hash(x, y, s) : -.34;
                double own = Scene.Hash(i, j, s + 6), nx = (Scene.Hash(i, j, s + 7) - .5) * 1.5 + u * .9 + Scene.Rough(x / 70.0 + i * 3, y / 70.0, s + 8, 1) * 1.5, ny = (Scene.Hash(i, j, s + 9) - .5) * 1.5 + v * 1.2 + Scene.Rough(x / 70.0, y / 70.0 + j * 3, s + 10, 1) * 1.5;
                double g = Math.Exp(-((nx - .28) * (nx - .28) * 3.4 + (ny + .62) * (ny + .62) * 11)), sky = Scene.Step(.7, -.9, ny) * .10; // what is mirrored in the glaze: a window high up, and the bright room above
                double m = (own - .5) * .20 + (own > .84 ? -.07 : 0) + Scene.Rough(x / 26.0, y / 26.0, s + 12, 3) * .05 + sky - .05 + g * (onBright ? .38 : .17), rim = Scene.Step(7, 0, d); // the glaze is thin at the edge and thick before it
                return m + (t < f && t < ex ? rim * .15 : f < ex ? -rim * .16 : -rim * .05);
            };
        }

        static Func<int, int, double> Stone(int s, bool onBright)
        {
            Random q = new Random(s); List<int> tops = new List<int>(); for (int y = 0; y < H; ) { tops.Add(y); y += 24 + (int)(Math.Pow(q.NextDouble(), 1.4) * 46); if (H - y < 24) y = H; } tops.Add(H + 40);
            int rows = tops.Count - 1; int[] rowOf = new int[H + 120]; for (int y = 0; y < rowOf.Length; y++) { int r = 0; while (r < rows - 1 && y - 60 >= tops[r + 1]) r++; rowOf[y] = r; }
            int[][] ends = new int[rows][], which = new int[rows][]; for (int r = 0; r < rows; r++) { List<int> e = new List<int>(); int x = -(int)(q.NextDouble() * 260); while (x < W + 60) { e.Add(x); x += 100 + (int)(q.NextDouble() * 330); } e.Add(x); ends[r] = e.ToArray(); which[r] = new int[W + 80]; for (int i = 0; i < W + 80; i++) { int k = 0; while (k < e.Count - 2 && i - 40 >= e[k + 1]) k++; which[r][i] = k; } }
            float[] tone = new float[W * H]; float[] z = Map(delegate(int x, int y)
            {
                double wy = Math.Max(-59, Math.Min(H + 58, y + Scene.Rough(x / 150.0, y / 400.0, s, 3) * 9)); int r = rowOf[(int)Math.Floor(wy) + 60]; double wx = Math.Max(-39, Math.Min(W + 38, x + Scene.Rough(x / 40.0, y / 34.0, s + 3, 3) * 9)); int k = which[r][(int)Math.Floor(wx) + 40];
                double t = wy - tops[r], b = tops[r + 1] - wy, l = wx - ends[r][k], e = ends[r][k + 1] - wx, h1 = Scene.Hash(k, r, s + 5), d = Math.Min(Math.Min(t, b), Math.Min(l, e) * .8) + Scene.Rough(x / 18.0, y / 8.0, s + 6, 2) * 2.4, body = Scene.Step(-.5, 3.2, d); int id = k * 31 + r * 17;
                double split = Scene.Rough(x / 95.0 + id * 3.1, y / 15.0 + id, s + 7, 5) + Scene.Rough(x / 16.0, y / 6.5 + id, s + 15, 3) * .34, chips = Math.Abs(Scene.Rough(x / 60.0 + id, y / 24.0, s + 9, 3));
                tone[y * W + x] = (float)((Scene.Hash(k, r, s + 8) - .5) * .22 + split * .09 + Scene.Rough(x / 7.0, y / 5.0, s + 13, 2) * .07 - (1 - body) * .34);
                return body * (4 + h1 * h1 * 13 + (t / (t + b + .1) - .5) * (Scene.Hash(k, r, s + 10) - .45) * 8 + split * 15 - chips * 12);
            });
            return delegate(int x, int y) { return tone[y * W + x] + Slope(z, x, y, .75) * .30 - Cast(z, x, y, 18, .62, 7) * .42; };
        }

        /// <summary>Earth that was stamped layer upon layer.</summary>
        static Func<int, int, double> Clay(int s)
        {
            Random q = new Random(s); List<double> line = new List<double>(); for (double y = -40; y < H + 120; ) { line.Add(y); y += 34 + Math.Pow(q.NextDouble(), 1.6) * 92; }
            double[] edge = line.ToArray();
            return delegate(int x, int y)
            {
                double wy = y + Scene.Rough(x / 520.0, y / 260.0, s, 3) * 58 + Scene.Rough(x / 46.0, y / 30.0, s + 2, 3) * 7; int k = 0; while (k < edge.Length - 2 && wy >= edge[k + 1]) k++; double t = wy - edge[k], b = edge[k + 1] - wy, tall = t + b;
                double own = (Scene.Hash(k, 1, s) - .5) * .30, coarse = Scene.Hash(k, 2, s), a = Scene.Rough(x / 15.0, y / 9.0, s + 4, 4), c = Scene.Rough(x / 15.0, (y + 2) / 9.0, s + 4, 4), bed = Scene.Rough(x / 210.0, y / 9.0, s + 6, 3);
                double stone = Scene.Value(x / 9.0, y / 7.0, s + 8 + k), v = own + bed * .16 + Scene.Rough(x / 330.0, y / 200.0, s + 9, 3) * .16 + (c - a) * (.36 + .6 * coarse) + (Scene.Hash(x, y, s) - .5) * .05;
                double open = Scene.Step(.42, .72, Scene.Value(x / 75.0, k * 3.7, s + 10)); v += (t / tall - .5) * -.10 - Scene.Step(5, 0, Math.Min(t, b)) * (.05 + .20 * open); if (stone > .90 && coarse > .35) v += (stone - .90) * (Scene.Hash(k, 5, s) > .5 ? 1.6 : -1.7);
                return v;
            };
        }

        static Func<int, int, double> Slats(int s)
        {
            const double step = 48, gap = 13;
            return delegate(int x, int y)
            {
                int i = x / (int)step; double f = x - i * step + .5, e = Math.Min(f - gap / 2, step - gap / 2 - f); if (e < 0) return -.70  - .06 * y / H; // the dark behind
                double off = Scene.Hash(i, 2, s) * 700, own = (Scene.Hash(i, 1, s) - .5) * .20, bend = Scene.Rough(x / 44.0 + i * 7, (y + off) / 620.0, s + i, 3), ring = Math.Sin((f / 5.4 + bend * 19));
                double fine = Scene.Value(x / 1.4, (y + off) / 95.0, s + 4) - .5, pore = Scene.Value(x / 1.8, (y + off) / 30.0, s + 6), v = own + ring * .045 + fine * .11 + Scene.Rough(x / 40.0 + i, (y + off) / 520.0, s + 8, 3) * .22 - (pore > .87 ? (pore - .87) * 1.0 : 0);
                return v + (e < 1.6 ? .13 : e < 3 ? .05 : 0) - Scene.Step(0, 260, y) * .02 + Scene.Step(300, 0, y) * .05;
            };
        }

        /// <summary>Short boards laid as arrows.</summary>
        static Func<int, int, double> Herring(int s)
        {
            const int n = 5; double wide = 1920 / 5.0 / (Math.Sqrt(2) * n), q = Math.Sqrt(.5);
            return delegate(int x, int y)
            {
                double u = (x + y) * q / wide, v = (y - x) * q / wide; int i = (int)Math.Floor(u), j = (int)Math.Floor(v), k = ((i - j) % (2 * n) + 2 * n) % (2 * n); double along, across; int a, b; bool flat = k < n;
                if (flat) { a = i - k; b = j; along = u - a; across = v - j; } else { a = i; b = j - (2 * n - 1 - k); along = v - b; across = u - i; }
                int id = a * 131 + b * 977; double off = Scene.Hash(id, 3, s) * 900, p = along * wide, c = across * wide, e = Math.Min(Math.Min(c, wide - c), Math.Min(p, n * wide - p));
                double bend = Scene.Rough((p + off) / 260.0, c / 40.0, s + id, 3) * 4, ring = Math.Sin(c / 6.5 + bend * 5 + Scene.Hash(id, 4, s) * 6), fine = Scene.Value((p + off) / 60.0, c / 1.5 + id % 97, s + 5) - .5, pore = Scene.Value((p + off) / 24.0, c / 1.9 + id % 89, s + 7);
                double m = (Scene.Hash(id, 1, s) - .5) * .24 + (flat ? .045 : -.045) + ring * .04 + fine * .12 + Scene.Rough((p + off) / 200.0, c / 30.0, s + id, 3) * .16 - (pore > .86 ? (pore - .86) * .9 : 0);
                if (e < 1.5) m -= .40; else if (e < 3.4) m += (flat ? (c < wide / 2 ? .11 : -.09) : (c > wide / 2 ? -.09 : .11)); return m;
            };
        }

        /// <summary>Heavy cloth that hangs in deep folds; the light comes a little from the right.</summary>
        static Func<int, int, double> Curtain(int s, bool onBright)
        {
            float[] z = Map(delegate(int x, int y)
            {
                double u = x / 124.0 + Scene.Rough(x / 300.0, y / 5200.0, s, 2) * 3.0 + Scene.Rough(x / 190.0, y / 1500.0, s + 3, 2) * .42, k = Math.Floor(u), f = u - k, own = .62 + .38 * Scene.Value(u * .9, y / 1600.0, s + 5);
                double big = Math.Pow(Math.Sin(Math.PI * f), .82) * own, small = .5 + .5 * Math.Sin(u * 14.3 + Scene.Rough(x / 120.0, y / 500.0, s + 7, 2) * 9); return big * 74 + small * 7 * (1 - big) + Scene.Rough(x / 60.0, y / 260.0, s + 9, 2) * 6;
            });
            return delegate(int x, int y)
            {
                double d = (At(z, x - 3, y) - At(z, x + 3, y)) / 6, l = Round(d * .62), deep = At(z, x, y) / 74, nap = (Scene.Value(x / 2.1, y / 7.0, s + 11) - .5) * .05 + Scene.Rough(x / 26.0, y / 120.0, s + 13, 2) * .07;
                double v = l > 0 ? l * l * .20 + l * .05 : l * .26; v -= Math.Pow(Math.Max(0, 1 - deep), 1.5) * .50; v += Math.Exp(-Math.Pow((l - .55) / .22, 2)) * (onBright ? .10 : .07); return v + nap + .02; // the pile shines where one looks along it
            };
        }

        static Func<int, int, double> Cord(int s)
        {
            return delegate(int x, int y)
            {
                double wx = x + Scene.Rough(x / 260.0, y / 340.0, s, 3) * 16, u = wx / 16, k = Math.Floor(u), f = u - k, round = Math.Sqrt(Math.Max(0, Math.Sin(Math.PI * f)));
                double pile = Scene.Rough(x / 4.0, y / 9.0, s + 2, 3) * .16, own = (Scene.Hash((int)k, 1, s) - .5) * .05, a = Scene.Rough(x / 620.0, y / 520.0, s + 4, 2), b = Scene.Rough(x / 620.0, (y - 40) / 520.0, s + 4, 2), worn = Scene.Rough(x / 300.0, y / 700.0, s + 6, 2);
                return (round - .80) * .52 + (f > .5 ? .02 : -.02) + pile + own + (b - a) * .7 + a * .10 + worn * .10 * round;
            };
        }

        /// <summary>Large soft panels of leather with a stitched seam between them.</summary>
        static Func<int, int, double> Leather(int s, bool onBright)
        {
            const double a = 480, b = 360;
            float[] z = Map(delegate(int x, int y)
            {
                double f1, f2, dx, dy; int id; double wx = x + Scene.Rough(x / 30.0, y / 30.0, s, 2) * 12, wy = y + Scene.Rough(x / 30.0, y / 30.0, s + 2, 2) * 12, big = 10.5; Near(wx / big, wy / big, s + 4, .95, out f1, out f2, out dx, out dy, out id);
                double fx = (x + 240) % a, fy = (y + 180) % b, ex = Math.Min(fx, a - fx), ey = Math.Min(fy, b - fy), e = Math.Min(ex, ey), puff = 1 - Math.Exp(-ex / 34), pufy = 1 - Math.Exp(-ey / 34); double pull = Scene.Value((ex < ey ? y : x) / 13.0, 3 + Math.Floor(x / a) + Math.Floor(y / b) * 5, s + 6) * Math.Exp(-e / 30) * 2.4;
                return Scene.Step(0, .30, f2 - f1) * 1.7 + Scene.Rough(x / 5.0, y / 5.0, s + 8, 2) * .9 + puff * pufy * 34 + pull + Scene.Rough(x / 210.0, y / 170.0, s + 10, 1) * 16;
            });
            return delegate(int x, int y)
            {
                double fx = (x + 240) % a, fy = (y + 180) % b, ex = Math.Min(fx, a - fx), ey = Math.Min(fy, b - fy), e = Math.Min(ex, ey), up = (At(z, x, y + 1) - At(z, x, y - 1)) * .5, wide = (At(z, x, y + 9) - At(z, x, y - 9)) / 18;
                double v = Round(up * .8) * .15 + Round(wide * 1.5) * .18 + Scene.Rough(x / 260.0, y / 200.0, s + 12, 2) * .10; if (wide > 0) v += Math.Pow(Math.Min(1, wide * 1.3), 2) * (onBright ? .12 : .09); v -= Math.Exp(-e / 9) * .20; if (e < 1.8) v -= .34;
                bool side = ex < ey; double run = side ? y : x, off = Math.Abs((side ? ex : ey) - 9), st = run / 17 - Math.Floor(run / 17); // two rows of stitches
                if (Math.Max(ex, ey) > 14) { if (off < 2.1 && st > .16 && st < .82) v += .34 * (1 - off / 3) + .05; else if (off < 4 && st > .08 && st < .92) v -= .12; } return v;
            };
        }

        /// <summary>Glass with upright ribs: behind it there is light and shade that cannot be made out.</summary>
        static Func<int, int, double> Ribbed(int s, bool onBright)
        {
            const double rib = 40;
            return delegate(int x, int y)
            {
                double k = Math.Floor(x / rib), f = (x + .5) / rib - k - .5, bx = (k + .5) * rib - f * rib * 4.6, big = Scene.Value(bx / 820 + y / 2600.0, y / 1500.0, s) - .5;
                double behind = big * (onBright ? .42 : .34) + .02, edge = Math.Abs(f) * 2, v = behind; v -= Math.Pow(edge, 6) * .30; v += Math.Exp(-Math.Pow((f + .30) / .045, 2)) * .13 + Math.Exp(-Math.Pow((f - .34) / .03, 2)) * .06; return v + Scene.Step(620, 0, y) * .05;
            };
        }

        /// <summary>Sand as the wind left it.</summary>
        static Func<int, int, double> Sand(int s)
        {
            float[] z = Map(delegate(int x, int y)
            {
                double far = Scene.Rough(x / 760.0, y / 420.0, s, 3), bend = Scene.Rough(x / 230.0, y / 150.0, s + 3, 3), p = (y + x * .10) / 40.0 + far * 4.6 + bend * 1.5, f = p - Math.Floor(p), up = f < .70 ? Scene.Step(0, .70, f) : 1 - Scene.Step(.70, 1, f), own = .45 + .75 * Scene.Value(x / 260.0, y / 130.0, s + 6);
                return up * 9.5 * own + far * 90 + Scene.Rough(x / 40.0, y / 30.0, s + 8, 2) * 3;
            });
            return delegate(int x, int y)
            {
                double d = (At(z, x, y + 2) - At(z, x, y - 2)) / 4, v = -Round(d * 1.5); // the long side lies in the light, the steep one in the shade
                double g = Scene.Hash(x, y, s) - .5, spark = Scene.Hash(x / 2, y / 2, s + 5); return (v > 0 ? v * .26 : v * .20) + g * .075 + (spark > .985 ? .06 : spark < .02 ? -.05 : 0) + Scene.Rough(x / 640.0, y / 420.0, s + 9, 3) * .14;
            };
        }

        // ------------------------------------------------------------------ with a second colour

        /// <summary>For walls that need more than light and dark: a whole picture that lies over the colour of the wall. Null: use Shade.</summary>
        public static BitmapSource Paint(string what, int s, bool onBright, Color ink)
        {
            if (what != "Terrazzo") return null; byte[] px = new byte[W * H * 4]; double[] size = { 74, 34, 15 }, much = { .20, .24, .30 };
            Parallel.For(0, H, delegate(int y)
            {
                for (int x = 0, o = y * W * 4; x < W; x++, o += 4)
                {
                    double r = 0, g = 0, b = 0, a = 0; double wx = x + Scene.Rough(x / 17.0, y / 17.0, s, 2) * 4, wy = y + Scene.Rough(x / 17.0, y / 17.0, s + 2, 2) * 4;
                    for (int l = 0; l < 3; l++)
                    {
                        double f1, f2, dx, dy; int id; Near(wx / size[l], wy / size[l], s + l * 19, 1, out f1, out f2, out dx, out dy, out id); if (Scene.Hash(id, l, s + 5) > much[l]) continue;
                        double thin = .10 + .30 * Scene.Hash(id, l, s + 6), m = Scene.Step(thin, thin + 1.6 / size[l], f2 - f1); if (m <= 0) continue; double c = Scene.Hash(id, l, s + 7), t = Scene.Hash(id, l, s + 8), vein = Scene.Rough(x / 14.0 + id % 50, y / 11.0, s + 9, 3) * .5, A; Color k;
                        if (c < .42) { k = Scene.Mix(ink, t < .5 ? Colors.White : Colors.Black, .30 * t); A = .24 + .34 * t; } else if (c < .74) { k = Colors.White; A = (onBright ? .30 : .06) + .14 * t; } else { k = Colors.Black; A = .10 + .18 * t; }
                        A = Math.Max(0, Math.Min(1, A * (1 + vein))) * m; r = k.R * A + r * (1 - A); g = k.G * A + g * (1 - A); b = k.B * A + b * (1 - A); a = A + a * (1 - A);
                    }
                    double v = Scene.Rough(x / 6.0, y / 6.0, s + 12, 2) * .07 * (1 - a) + Scene.Rough(x / 700.0, y / 420.0, s + 14, 3) * .16, w = Math.Abs(v), q = v > 0 ? 255 : 0; r = q * w + r * (1 - w); g = q * w + g * (1 - w); b = q * w + b * (1 - w); a = w + a * (1 - w);
                    if (a > 0) { px[o] = Scene.B(b / a); px[o + 1] = Scene.B(g / a); px[o + 2] = Scene.B(r / a); } px[o + 3] = (byte)Math.Min(255, a * 255 + Scene.Hash(x, y, 77) * .99);
                }
            });
            return Scene.Done(px, W, H);
        }
    }
}
