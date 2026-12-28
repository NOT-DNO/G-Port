using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GStudio
{
    /// <summary>More light, shadow and air.</summary>
    static class MoreLight
    {
        public static readonly string[] Lights = { "Water light", "Wall lamps", "Lattice", "Palm leaves", "Skylight", "Lamp" }; // these can be made softer with Block.Blur
        public static readonly string[] Airs = { "Northern lights", "Rain on glass", "Snow" };   // these are as they are
        public static readonly string[] Fine = { "Rain on glass" };   // worked out in full size, 1920 x 1080; the others in half of it

        /// <summary>How strong it is at a point of 1920 x 1080: 0 to 1.</summary>
        public static double At(string what, double x, double y, int s)
        {
            switch (what)
            {
                case "Wall lamps": return Lamps(x, y, s);
                case "Lattice": return Lattice(x, y, s);
                case "Palm leaves": return .84 + .5 * Scene.Rough(x / 900, y / 700, s + 3, 2) - .34 * Scene.Step(900, 2700, (1920 - x) + y * 1.1);
                case "Skylight": return Sky(x, y, s);
                case "Lamp": return Lamp(x, y, s);
                case "Northern lights": return North(x, y, s);
                case "Rain on glass": return .20 + .30 * Scene.Rough(x / 420, y / 300, s, 3) + .10 * y / 1080;
            }
            return 0;
        }

        /// <summary>Lamps high up, close to the wall: their light runs down it in soft shells.</summary>
        static double Lamps(double x, double y, int s)
        {
            int n = 3 + (int)(Scene.Hash(5, 1, s) * 2.99); double sum = 0, step = 1920.0 / n; y += 40;
            for (int i = 0; i < n; i++) { double dx = (x - (i + .5) * step) / 150, dy = y / 150, r2 = dx * dx + dy * dy + 1, r = Math.Sqrt(r2), c = dy / r; sum += Scene.Step(.60, .93, c) * (.35 + .65 * c) / Math.Pow(r2, .82) * 5.2; }
            return sum / (1 + sum);
        }

        /// <summary>The sun through carved wood: eight-pointed stars and crosses in two tall pointed windows.</summary>
        static double Lattice(double x, double y, int s)
        {
            const double cell = 134; double v = y - x * .16 + 210 + Scene.Hash(1, 2, s) * 60, u = x + v * .42 - 150 + 926 + (Scene.Hash(3, 1, s) - .5) * 700, k = Math.Floor(u / 1500), f = u - k * 1500 - 750, half = 295; double t = v - 40, w = Math.Abs(f);
            if (t < 330) { double q = 330 - t; w = Math.Sqrt((w + 165) * (w + 165) + q * q) - 165; } if (w > half + 26 || v > 1130) return 0; double frame = Scene.Step(half, half - 5, w) * (v < 1100 ? 1 : 0); if (frame <= 0) return 0;
            double cx = (f + 295) / cell, cy = t / cell; cx = (cx - Math.Floor(cx) - .5) * cell; cy = (cy - Math.Floor(cy) - .5) * cell; double a = Math.Abs(cx), b = Math.Abs(cy), star = Math.Min(Math.Max(a, b), (a + b) * .7071) - cell * .3536;
            return frame * Scene.Step(7, 9, Math.Abs(star)) * (.80 + .4 * Scene.Rough(x / 500, y / 400, s + 7, 2));
        }

        /// <summary>Light from an opening in the ceiling: sharp close to it, softer the further it falls.</summary>
        static double Sky(double x, double y, int s)
        {
            double u = x + y * .62 - 560 - Scene.Hash(1, 1, s) * 260, soft = 5 + y * .050, one = 236, n = 5, sum = 0; for (int i = 0; i < n; i++) sum += Scene.Step(i * one - soft, i * one + soft, u) * Scene.Step(i * one + 208 + soft, i * one + 208 - soft, u);
            double end = 600 + (u / (n * one) - .5) * -120, v = Math.Min(1, sum) * Scene.Step(end + 74, end - 74, y) * (1 - .42 * Scene.Step(0, 700, y)); double wash = Math.Exp(-y / 330) * .22 * Scene.Step(-500, 500, u) * Scene.Step(n * one + 600, n * one - 300, u); return v * .9 + wash * (1 - v);
        }

        /// <summary>A small lamp on the wall, its middle at 1400, 540: it shines up and down, brightest close to it and without an edge.</summary>
        static double Lamp(double x, double y, int s)
        {
            double sum = 0, dx = x - 1400; for (int i = 0; i < 2; i++)
            {
                double dy = i == 0 ? 500 - y : y - 580, r = Math.Sqrt(dx * dx + dy * dy), way = Math.Atan2(Math.Abs(dx), dy), wide = i == 0 ? .50 : .56; sum += Math.Exp(-way * way / (wide * wide)) * (i == 0 ? 2.6 : 2.2) / (1 + Math.Pow(r / 170, 1.7)) * Scene.Step(-24, 40, dy);
            }
            double far = (dx * dx + (y - 540) * (y - 540)) / 230000; sum += .20 / Math.Pow(1 + far, 1.5); return sum / (1 + sum);
        }
        /// <summary>One calm curtain of light in the sky, and a weak one behind it.</summary>
        static double North(double x, double y, int s)
        {
            double sum = 0; for (int i = 0; i < 2; i++)
            {
                double lean = x + (600 - y) * (.10 + .07 * i), edge = 455 - i * 170 + Scene.Rough(lean / 900 + i * 9, i, s + i * 5, 2) * 430 + Math.Sin(lean / 330 + s + i) * 34, t = edge - y;
                double ray = .46 + .36 * Scene.Value(lean / 62, i, s + 9 + i) + .30 * (Scene.Value(lean / 19, i, s + 14 + i) - .3), tall = 90 + 210 * Scene.Value(lean / 210, i + 5, s + 20), v = t < 0 ? Math.Exp(-t * t / 5200) : Math.Exp(-t / tall); v *= t < 0 ? 1 : 1 ; double here = .25 + .75 * Scene.Step(.25, .72, Scene.Value(lean / 480, i, s + 30 + i));
                sum += v * ray * here * (i == 0 ? 1.05 : .24);
            }
            return sum / (1 + sum * .35) * Scene.Step(960, 640, y);
        }

        // ------------------------------------------------------------------ one by one

        /// <summary>After At: things that are drawn one by one into the finished sheet of w x h (leaves, drops).</summary>
        public static void Stamp(string what, float[] a, int w, int h, int s)
        {
            if (what == "Water light") Water(a, w, h, s); else if (what == "Palm leaves") Palm(a, w, h, s); else if (what == "Rain on glass") Rain(a, w, h, s); else if (what == "Snow") Flakes(a, w, h, s);
        }

        /// <summary>Real light through real waves: every ray is bent by the water and lands somewhere else on the floor. Where many land it is bright.</summary>
        static void Water(float[] a, int w, int h, int s)
        {
            const int edge = 60; int gw = w + 2 * edge, gh = h + 2 * edge; Random r = new Random(s); const int n = 22; double[] kx = new double[n], ky = new double[n], ph = new double[n], am = new double[n];
            for (int i = 0; i < n; i++) { double len = 62 + 120 * Math.Pow(r.NextDouble(), 1.2), way = r.NextDouble() * Math.PI * 2, k = 2 * Math.PI / len; kx[i] = Math.Cos(way) * k; ky[i] = Math.Sin(way) * k * 1.35; ph[i] = r.NextDouble() * 7; am[i] = Math.Pow(len, .92) * .036; }
            float[] mx = new float[gw * gh], my = new float[gw * gh]; Parallel.For(0, gh, delegate(int y) { for (int x = 0; x < gw; x++) { double sx = 0, sy = 0; for (int i = 0; i < n; i++) { double c = Math.Cos(x * kx[i] + y * ky[i] + ph[i]) * am[i] * 2.1; sx += c * kx[i] / Math.Sqrt(kx[i] * kx[i] + ky[i] * ky[i]); sy += c * ky[i] / Math.Sqrt(kx[i] * kx[i] + ky[i] * ky[i]); } mx[y * gw + x] = (float)sx; my[y * gw + x] = (float)sy; } });
            float[] sum = new float[w * h]; const int fine = 3; for (int y = 0; y < gh - 1; y++) for (int x = 0; x < gw - 1; x++)
                {
                    int o = y * gw + x; for (int j = 0; j < fine; j++) for (int i = 0; i < fine; i++)
                        {
                            float u = i / (float)fine, v = j / (float)fine, tx = x + u - edge + (mx[o] + (mx[o + 1] - mx[o]) * u) + (mx[o + gw] - mx[o]) * v, ty = y + v - edge + (my[o] + (my[o + 1] - my[o]) * u) + (my[o + gw] - my[o]) * v; if (tx < 0 || ty < 0) continue; int px = (int)tx, py = (int)ty; if (px >= w - 1 || py >= h - 1) continue;
                            float fx = tx - px, fy = ty - py; int q = py * w + px; sum[q] += (1 - fx) * (1 - fy); sum[q + 1] += fx * (1 - fy); sum[q + w] += (1 - fx) * fy; sum[q + w + 1] += fx * fy;
                        }
                }
            Parallel.For(0, h, delegate(int y) { for (int x = 0; x < w; x++) { double v = sum[y * w + x] / (fine * fine); v = Math.Max(0, v - .35) * .30; a[y * w + x] = (float)(v / (1 + v) * 1.25 * (.62 + .9 * Scene.Value(x / 210.0, y / 150.0, s + 60))); } });
        }

        /// <summary>One leaf of a palm: a bent rib with long thin leaves on both sides.</summary>
        static void Frond(float[] a, int w, int h, Random r, double x, double y, double way, double length, double bend, double wide)
        {
            const int n = 34; double px = x, py = y, d = way; for (int i = 0; i < n; i++)
            {
                double t = i / (double)n, step = length / n; d += bend / n; double nx = px + Math.Cos(d) * step, ny = py + Math.Sin(d) * step; Blade(a, w, h, px, py, d, step * 1.5, 2.6 * (1 - t) + .8);
                double l = length * .36 * Math.Pow(Math.Sin(Math.PI * Math.Min(1, t * .80 + .16)), .8) * (.86 + r.NextDouble() * .24); if (t > .07) for (int k = -1; k <= 1; k += 2) { double la = d + k * (1.06 - .62 * t + (r.NextDouble() - .5) * .16); Blade(a, w, h, px, py, la + .10 * k * -1, l, wide * (.8 + r.NextDouble() * .4) * (1 - .35 * t)); }
                px = nx; py = ny;
            }
        }
        /// <summary>A thin leaf that starts at x, y and hangs down a little at its end.</summary>
        static void Blade(float[] a, int w, int h, double x, double y, double way, double l, double wide)
        {
            double c = Math.Cos(way), e = Math.Sin(way), sag = l * .10, x2 = x + c * l, y2 = y + e * l + sag; bool flat = Math.Abs(c) > Math.Abs(e); // go along it, and across only as far as it is wide
            int from = (int)Math.Max(0, flat ? Math.Min(x, x2) : Math.Min(y, y2)), to = (int)Math.Min((flat ? w : h) - 1, (flat ? Math.Max(x, x2) : Math.Max(y, y2)) + 1), reach = (int)(wide * 1.6 + 3);
            for (int i = from; i <= to; i++)
            {
                double p = flat ? (i - x) / (x2 - x) : (i - y) / (y2 - y); if (p < 0 || p > 1) continue; double mid = flat ? y + p * e * l + sag * p * p : x + p * c * l; int most = (flat ? h : w) - 1;
                for (int j = (int)Math.Max(0, mid - reach); j <= Math.Min(most, mid + reach); j++)
                {
                    double dx = (flat ? i : j) - x, dy = (flat ? j : i) - y, along = (dx * c + dy * e) / l; if (along < 0 || along > 1) continue; dy -= sag * along * along;
                    double q = Math.Abs(-dx * e + dy * c), z = wide * Math.Sqrt(Math.Min(1, along * 5)) * (1 - along * along); int o = flat ? j * w + i : i * w + j; if (q < z + .5) a[o] = Math.Min(a[o], (float)Math.Max(0, q - z + .5));
                }
            }
        }        static void Palm(float[] a, int w, int h, int s)
        {
            Random r = new Random(s); float[] far = new float[w * h], near = new float[w * h]; for (int i = 0; i < far.Length; i++) far[i] = near[i] = 1;
            for (int i = 0; i < 3; i++) Frond(far, w, h, r, w * (.62 + .5 * r.NextDouble()), -60 + r.NextDouble() * 80, 1.7 + r.NextDouble() * 1.3, 380 + r.NextDouble() * 160, (r.NextDouble() - .7) * 1.1, 5); Scene.Soften(far, w, h, 4);
            double hx = w * (1.01 + .05 * r.NextDouble()), hy = h * (-.02 + .06 * r.NextDouble()); for (int i = 0; i < 4; i++) Frond(near, w, h, r, hx, hy, 1.80 + i * .37 + r.NextDouble() * .10, 500 + r.NextDouble() * 150, -.35 - r.NextDouble() * .4, 4.2); // all from one crown, as they grow
            for (int i = 0; i < a.Length; i++) a[i] *= (.22f + .78f * far[i]) * near[i];
        }

        /// <summary>A misted window: drops sit on it, others have run down and left a clear way.</summary>
        static void Rain(float[] a, int w, int h, int s)
        {
            Random r = new Random(s); for (int i = 0; i < 15; i++)
            {
                double x = r.NextDouble() * w, y = -20 + r.NextDouble() * h * .5, end = y + 160 + r.NextDouble() * h * .75, wide = 3.5 + r.NextDouble() * 4.5, drift = r.NextDouble() * 90, top = y;
                for (; y < end; y += 1) { double px = x + (Scene.Value(y / 120, drift, s + i) - .5) * 20, half = wide * (.72 + .5 * Scene.Value(y / 21, drift + 5, s)); int x0 = (int)Math.Max(0, px - half - 2), x1 = (int)Math.Min(w - 1, px + half + 2), yy = (int)y; if (yy < 0 || yy >= h) continue; for (int xx = x0; xx <= x1; xx++) { double d = Math.Abs(xx - px) / half, clear = Scene.Step(1.15, .8, d); a[yy * w + xx] = (float)(a[yy * w + xx] * (1 - clear * .62 * Scene.Step(0, 220, end - y + 120) * (.35 + .65 * Scene.Step(0, 260, y - top))) + Math.Exp(-Math.Pow((d - .95) / .16, 2)) * .10); } if (r.NextDouble() < .035) Drop(a, w, h, px + (r.NextDouble() - .5) * half, y, 1.6 + r.NextDouble() * 2); }
                Drop(a, w, h, x + (Scene.Value(end / 120, drift, s + i) - .5) * 20, end, wide * 1.45);
            }
            for (int i = 0; i < 1500; i++) { double q = r.NextDouble(); Drop(a, w, h, r.NextDouble() * w, r.NextDouble() * h, 1.2 + Math.Pow(q, 9) * 10 + q * 1.6); }
        }
        /// <summary>A drop shows the world upside down: the sky lies at its foot.</summary>
        static void Drop(float[] a, int w, int h, double x, double y, double size)
        {
            double tall = size * 1.16; int x0 = (int)Math.Max(0, x - size - 1), x1 = (int)Math.Min(w - 1, x + size + 1), y0 = (int)Math.Max(0, y - tall - 1), y1 = (int)Math.Min(h - 1, y + tall + 1);
            for (int yy = y0; yy <= y1; yy++) for (int xx = x0; xx <= x1; xx++) { double u = (xx - x) / size, v = (yy - y) / tall, d = Math.Sqrt(u * u + v * v), m = Scene.Step(1 + .6 / size, 1 - .6 / size, d); if (m <= 0) continue; double b = .03 + Scene.Step(.0, .9, v) * Scene.Step(1.02, .72, d) * .74, g = Math.Exp(-((u + .32) * (u + .32) + (v + .42) * (v + .42)) * 26) * (size > 3 ? .8 : .3); a[yy * w + xx] = (float)(a[yy * w + xx] * (1 - m) + Math.Min(1, b + g) * m); }
        }

        /// <summary>Few flakes: most far away and faint, some nearer, a handful close to the eye and quite out of focus. All of them without an edge.</summary>
        static void Flakes(float[] a, int w, int h, int s)
        {
            Random r = new Random(s); for (int i = 0; i < 128; i++)
            {
                double q = r.NextDouble(), size = i < 90 ? .75 + q * .55 : i < 120 ? 1.7 + q * 1.5 : 3.4 + q * 1.6, light = i < 90 ? .16 + .24 * r.NextDouble() : i < 120 ? .42 + .28 * r.NextDouble() : .40 + .14 * r.NextDouble(), x = r.NextDouble() * w, y = r.NextDouble() * h, tall = 1 + .35 * r.NextDouble(), big = size * 3.2;
                for (int yy = (int)Math.Max(0, y - big * tall); yy <= Math.Min(h - 1, y + big * tall); yy++) for (int xx = (int)Math.Max(0, x - big); xx <= Math.Min(w - 1, x + big); xx++) { double u = (xx - x) / size, v = (yy - y) / size / tall; a[yy * w + xx] = (float)Math.Min(1, a[yy * w + xx] + light * Math.Exp(-(u * u + v * v) * .8)); }
            }
        }
    }
}
