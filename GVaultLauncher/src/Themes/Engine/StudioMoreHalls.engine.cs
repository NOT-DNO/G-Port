using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GStudio
{
    /// <summary>Built places seen from inside: halls, stairs, courtyards. Each is a small model in metres (x to the right, y up, z away from us);
    /// the light in it is worked out as it is in a real room: one sun, the sky, and what the walls give back.</summary>
    static class MoreHalls
    {
        public static readonly string[] Names = { "Arcade", "Wide stairs", "Courtyard pool", "Gallery hall", "Niches", "Doorways", "Loft window", "Sea terrace", "Desert house", "Lattice room" };

        /// <summary>A finished picture of 1920 x 1080, or null when it is not one of these.</summary>
        /// <param name="sun">Left, Above or Right: where the light of the theme comes from.</param>
        public static BitmapSource Make(string what, int s, Color sky, Color ground, Color light, string sun)
        {
            HaPlace p;
            switch (what)
            {
                case "Arcade": p = new HaArcade(); break;
                case "Wide stairs": p = new HaStairs(); break;
                case "Courtyard pool": p = new HaCourt(); break;
                case "Gallery hall": p = new HaGallery(); break;
                case "Niches": p = new HaNiches(); break;
                case "Doorways": p = new HaDoors(); break;
                case "Loft window": p = new HaLoft(); break;
                case "Sea terrace": p = new HaTerrace(); break;
                case "Desert house": p = new HaDesert(); break;
                case "Lattice room": p = new HaLattice(); break;
                default: return null;
            }
            return new HaLight(p, s, sky, ground, light, sun).Paint();
        }
    }

    /// <summary>A model: how far any point is from the nearest surface, where the camera stands and how the sun falls.</summary>
    abstract class HaPlace
    {
        public double Ex = 0, Ey = 1.6, Ez = 0, Focus = 1000, Cx = 960, Cy = 540, Yaw = 0;    // the camera: always level, so that walls stay upright; Cx, Cy is where it looks at
        public double High = 38, Turn = 0, Size = .016;                                      // the sun: height in degrees; turn 0 is from the right, 90 from ahead, -90 from behind us; how soft its shadows are
        public double Sun = 6, Sky = 1, Fill = .25, Air = 0, Gloss = 0, Rough = .05, Far = 70, Top = 1e9, Water = -1e9, Lamp = 0, Grain = 1;
        public bool Closed, Sea, Calm;                                                       // Closed: the sun can come from one side only, so the picture is turned over for the other side
        public abstract double Map(double x, double y, double z);
        /// <summary>0 plaster, 1 stone floor, 2 wood, 3 dark metal, 4 sand, 5 plain floor.</summary>
        public virtual int Skin(double x, double y, double z, double ny) { return ny > .7 && y < .02 ? 1 : 0; }
        public virtual void LampAt(double x, double y, double z, out double lx, out double ly, out double lz) { lx = ly = lz = 0; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)] protected static double Max(double a, double b) { return a > b ? a : b; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] protected static double Min(double a, double b) { return a < b ? a : b; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] protected static double Abs(double a) { return a < 0 ? -a : a; }
        /// <summary>What is in both, with a round edge.</summary>
        protected static double Both(double a, double b, double r) { a += r; b += r; if (a > 0 && b > 0) return Math.Sqrt(a * a + b * b) - r; return (a > b ? a : b) - r; }
        protected static double Blend(double a, double b, double r) { double h = r - Abs(a - b); if (h < 0) return Min(a, b); return Min(a, b) - h * h * .25 / r; }
        protected static double Box(double x, double y, double z, double cx, double cy, double cz, double hx, double hy, double hz, double r)
        {
            x = Abs(x - cx) - hx + r; y = Abs(y - cy) - hy + r; z = Abs(z - cz) - hz + r; double m = Max(x, Max(y, z)); if (m <= 0) return m - r;
            if (x < 0) x = 0; if (y < 0) y = 0; if (z < 0) z = 0; return Math.Sqrt(x * x + y * y + z * z) - r;
        }
        protected static double Box2(double x, double y, double hx, double hy) { x = Abs(x) - hx; y = Abs(y) - hy; if (x > 0 && y > 0) return Math.Sqrt(x * x + y * y); return x > y ? x : y; }
        /// <summary>An opening with a round top; less than 0 is in it.</summary>
        protected static double Arch(double x, double y, double r, double h) { if (y < h) return Abs(x) - r; y -= h; return Math.Sqrt(x * x + y * y) - r; }
        protected static double Cell(double v, double step) { return v - Math.Floor(v / step + .5) * step; }
        protected static double Cell(double v, double step, double from, double to) { double k = Math.Floor(v / step + .5); if (k < from) k = from; else if (k > to) k = to; return v - k * step; }
    }

    // ================================================================== the places

    /// <summary>We stand in a vaulted walk. The sun falls in between the arches.</summary>
    class HaArcade : HaPlace
    {
        public HaArcade() { Ex = .35; Ey = 1.62; Ez = 1.1; Focus = 1010; Cx = 1130; Cy = 610; High = 33; Turn = 24; Sun = 9; Sky = 1.1; Fill = .16; Closed = true; Far = 40; Top = 7; Gloss = .5; Rough = .10; Air = .003; }
        public override double Map(double x, double y, double z)
        {
            double q = Cell(z - 1.35, 3.3), pier = Abs(1.65 - Abs(q)), v = y - 3.9, r = v > 0 ? Math.Sqrt(x * x + v * v) : Abs(x); if (r < 1.97 && z < 33.5) return Min(y, Min(2.13 - r, 33.9 - z));
            if (x > 3.2) return Min(Min(y, x - 2.84), Max(13 - x, y - 3.4));
            if (x < 0 && z < 33.5) return Min(Min(y, 33.9 - z), Min(v > 0 ? 2.3 - r : x + 2.3, pier > .6 ? pier - .25 : Both(pier - .25, 2.15 - r, .02))); // the closed side
            double wall = Both(-Arch(q, y, 1.22, 2.25), Max(2.3 - x, x - 2.85), .012);
            double left = x + 2.3, e = 2.3 - Abs(x), roof = v > 0 ? (x < 2.6 ? 2.3 - r : 9) : Math.Sqrt(e * e + v * v);
            double band = x > 2.6 ? 9 : Both(pier - .25, 2.15 - r, .02), end = Both(-Arch(x, y, 1.1, 2.3), 34 - z, .03), yard = Max(13 - x, y - 3.4), d = y;            return Min(Min(d, left), Min(Min(wall, roof), Min(Min(band, yard), end)));
        }
    }

    /// <summary>Wide steps climb to an opening. A tall wall at the left keeps the shade.</summary>
    class HaStairs : HaPlace
    {
        const double A = .40, H = .165, From = 5.4;
        public HaStairs() { Ey = 1.75; Focus = 1080; Cx = 960; Cy = 600; High = 40; Turn = -14; Sun = 7; Sky = 1.2; Fill = .16; Far = 60; Top = 12; Size = .012; }
        public override double Map(double x, double y, double z)
        {
            double d = y, u = z - From, line = (y - u * H / A - H) * .92; if (line > .4) d = Min(d, line); else d = Min(d, Steps(u, y));
            double left = Max(Both(x + 1.6, 4.5 - z, .05), y - 9), right = Both(5.8 - x, y - 6.4, .05), back = 12.9 - z; // the quiet wall stands at the left
            if (back < .4) { back = Both(-Arch(x - 2.1, y - 14 * H, 1.25, 2.3), Max(back, z - 13.9), .04); back = Max(back, y - 8.2); }
            return Min(d, Min(Min(left, right), back));
        }
        static double Steps(double u, double y)
        {
            double d = 9, k0 = Math.Floor((u * A + y * H) / (A * A + H * H)); for (int i = -1; i <= 1; i++) { double k = k0 + i; if (k < 0) k = 0; if (k > 13) k = 13; double a = k * A - u, b = y - (k + 1) * H, e = a > 0 && b > 0 ? Math.Sqrt(a * a + b * b) : Max(a, b); if (e < d) d = e; } return d - .008;
        }
        public override int Skin(double x, double y, double z, double ny) { return ny > .7 && y < 2.6 ? 5 : 0; }
    }

    /// <summary>A long pool that mirrors the arches at the far side of a courtyard.</summary>
    class HaCourt : HaPlace
    {
        public HaCourt() { Ex = 0; Ey = 1.7; Focus = 1060; Cx = 1120; Cy = 560; High = 36; Turn = -24; Sun = 6.5; Sky = 1.25; Fill = .2; Far = 70; Top = 9; Water = -.10; Size = .012; Lamp = 2.6; }
        public override void LampAt(double x, double y, double z, out double lx, out double ly, out double lz) { double k = Math.Floor((x - .55) / 3 + .5); if (k < -1) k = -1; if (k > 2) k = 2; lx = .55 + k * 3; ly = 3.5; lz = 19.0; }
        public override double Map(double x, double y, double z)
        {
            double pool = Box2(x - .55, z - 10.1, 2.6, 5.0), d = Both(-pool, y, .02); d = Min(d, y + .8);
            double left = Max(x + 5.2, y - 5.0), right = Max(8.0 - x, y - 6.4); if (z < 16.6) return Min(Min(d, 16.98 - z), Min(left, right)); // the house is far still
            double front = Both(-Arch(Cell(x - .55, 3.0, -1, 2), y, 1.12, 2.35), Max(17.2 - z, z - 17.9), .006); front = Max(front, y - 5.6);
            double back = Max(20.6 - z, y - 5.6), roof = Max(Max(17.3 - z, 4.5 - y), y - 5.6), rim = Box(x, y, z, 0, 5.62, 17.5, 30, .11, .48, .03);
            return Min(Min(d, Min(front, back)), Min(Min(roof, rim), Min(left, right)));
        }
        public override int Skin(double x, double y, double z, double ny) { return ny > .7 && y < .05 ? 1 : 0; }
    }

    /// <summary>An empty hall for pictures. Light comes through a slit in the ceiling and runs down the wall.</summary>
    class HaGallery : HaPlace
    {
        public HaGallery() { Ex = 0; Ey = 1.65; Focus = 1000; Cx = 1010; Cy = 600; High = 71; Turn = -52; Sun = 3.6; Sky = 2.6; Fill = .12; Closed = true; Far = 60; Top = 6.4; Gloss = 1; Rough = .035; Size = .02; Grain = .6; }
        public override double Map(double x, double y, double z)
        {
            double d = Min(y, x + 6.6); d = Min(d, 6.2 - x);
            double low = Min(5.0 - y, 15.6 - z), aside = Max(y - .5, Abs(z - 11.0) - .42); if (low > .3 && aside > .3) return Min(d, Min(low, aside));
            double roof = Both(-Box2(x - 2.7, z - 14.75, 3.3, .85), Max(5.0 - y, y - 5.7), .02);
            double back = Both(-Box2(x - 4.3, y - 1.0, .9, 1.9), Max(15.6 - z, z - 16.3), .02); back = Max(back, y - 5.7);
            double room = Min(23 - z, Both(-Box2(z - 19.6, y - 4, 1.8, 2.4), 7 - x, .02));                         // the next room, with its own window
            double bench = Box(x, y, z, .9, .22, 11.0, 1.35, .22, .36, .03);
            return Min(Min(d, roof), Min(Min(back, room), bench));
        }
        public override int Skin(double x, double y, double z, double ny) { return y < .02 && ny > .7 ? 5 : y < .47 && z > 10.5 && z < 11.5 && x > -.6 && x < 2.4 ? 2 : 0; }
    }

    /// <summary>Deep niches in a thick wall. After sunset a small lamp burns in each.</summary>
    class HaNiches : HaPlace
    {
        public HaNiches() { Ex = 0; Ey = 1.7; Ez = -6.2; Focus = 1160; Cx = 960; Cy = 600; High = 34; Turn = -36; Sun = 6; Sky = 1.1; Fill = .22; Far = 40; Lamp = 1.1; Top = 6; Size = .014; }
        public override double Map(double x, double y, double z)
        {
            double qx = Cell(x - .95, 1.0, 0, 3), hole = Arch(qx, y - 1.72, .36, .72), up = Arch(qx, y - 3.12, .36, .72);
            hole = Max(hole, 1.72 - y); up = Max(up, 3.12 - y); hole = Min(hole, up);
            double wall = Both(-hole, -z, .035); wall = Min(wall, .62 - z);
            return Min(Min(wall, y), Box(x, y, z, 0, -.5, .2, 30, .62, 1.3, .03));
        }
        public override void LampAt(double x, double y, double z, out double lx, out double ly, out double lz) { double k = Math.Floor((x - .95) + .5); if (k < 0) k = 0; if (k > 3) k = 3; lx = .95 + k; ly = y < 2.98 ? 2.62 : 4.02; lz = .22; }
        public override int Skin(double x, double y, double z, double ny) { return ny > .7 && y < .3 && z < 0 ? 5 : 0; }
    }

    /// <summary>One room behind the other, seen through their doors.</summary>
    class HaDoors : HaPlace
    {
        public HaDoors() { Ex = 0; Ey = 1.62; Focus = 1120; Cx = 1265; Cy = 610; High = 35; Turn = -8; Calm = true; Sun = 6; Sky = 2.0; Fill = .12; Closed = true; Far = 60; Gloss = .55; Rough = .06; Top = 5.2; }
        public override double Map(double x, double y, double z)
        {
            double d = Min(Min(y, Max(4.6 - y, x - 4.7)), x + 7.5), q = Cell(z - 6.2, 4.4, 0, 5);
            double wall = Abs(q) - .24; if (wall < .3) wall = Both(-Box2(x, y - 1.2, 1.02, 2.0), wall, .02);
            double w = Cell(z - 4.0, 4.4, 0, 6), side = Max(4.2 - x, x - 4.7); if (side < .3) side = Both(-Box2(w, y - 1.6, .75, 1.9), side, .02); double end = 32 - z; if (end < .3) end = Both(-Box2(x, y - 1.2, 1.02, 2.0), end, .02);
            return Min(Min(d, wall), Min(side, end));
        }
    }

    /// <summary>A tall window with thin bars. Its light lies on a wooden floor.</summary>
    class HaLoft : HaPlace
    {
        public HaLoft() { Ex = -.2; Ey = 1.6; Focus = 1060; Cx = 960; Cy = 630; High = 35; Turn = 62; Sun = 10; Sky = 2.4; Fill = .14; Closed = true; Far = 50; Gloss = .35; Rough = .05; Top = 6.6; Calm = true; Size = .010; Air = .003; }
        public override double Map(double x, double y, double z)
        {
            double d = Min(y, Max(Min(5.6 - y, Min(x + 7.2, 6.0 - x)), z - 10)); double u = x - 2.9, v = y - 2.62;
            d = Min(d, Max(23 - z, y - 2.3)); if (y > 4.6) { double beam = Cell(z - 1.2, 2.9); d = Min(d, Max(Max(Abs(beam) - .13, 5.18 - y), z - 9.4)); } else d = Min(d, Max(5.18 - y, z - 9.4));
            if (z < 9) return Min(d, 9.38 - z); double wall = Both(-Box2(u, v, 1.75, 2.22), Max(9.4 - z, z - 10), .02); if (z > 10.4) return Min(d, wall);
            double bu = Cell(u, 1.166), bv = Cell(v - .02, 1.11); bu = .583 - Abs(bu); bv = .555 - Abs(bv);
            double bars = Max(Max(Min(bu, bv) - .022, Abs(z - 9.78) - .03), Box2(u, v, 1.76, 2.23));
            return Min(Min(d, wall), bars);
        }
        public override int Skin(double x, double y, double z, double ny) { return y < .01 && ny > .7 ? 2 : z > 9.65 && z < 9.9 && Box2(x - 2.9, y - 2.62, 1.73, 2.2) < 0 ? 3 : 0; }
    }

    /// <summary>From a shaded room over a terrace to the sea.</summary>
    class HaTerrace : HaPlace
    {
        public HaTerrace() { Ex = 0; Ey = 1.65; Focus = 980; Cx = 960; Cy = 560; High = 36; Turn = 34; Sun = 6; Sky = 1.5; Fill = .26; Far = 60; Top = 6; Sea = true; Size = .012; }
        public override double Map(double x, double y, double z)
        {
            double d = y; if (z > 13) d = Math.Sqrt(y * y + (z - 13) * (z - 13)) - .02;
            double a = Cell(x - .9, 2.75, 0, 2), wall = Both(-Arch(a, y, 1.16, 2.35), Max(6.2 - z, z - 6.75), .015);
            double low = Box(x, y, z, 0, .32, 12.8, 40, .34, .20, .03), roof = Max(Max(4.35 - y, y - 5.4), z - 6.75), side = x + 7.4;
            return Min(Min(d, wall), Min(low, Min(roof, side)));
        }
    }

    /// <summary>Round walls in the sand, low sun.</summary>
    class HaDesert : HaPlace
    {
        public HaDesert() { Ex = 0; Ey = 1.8; Focus = 1050; Cx = 960; Cy = 630; Ez = 2.4; High = 24; Turn = -28; Sun = 7; Sky = 1.2; Fill = .16; Far = 46; Top = 7; Size = .016; Lamp = .7; }
        public override void LampAt(double x, double y, double z, out double lx, out double ly, out double lz) { lx = 1.0; ly = 1.8; lz = 12.5; }
        static double Drum(double x, double y, double z, double cx, double cz, double r, double h, double thick)
        {
            x -= cx; z -= cz; double q = Math.Sqrt(x * x + z * z) - r, o = Both(q, y - h, .12); return Max(o, -Both(q + thick, h - .5 - y, .05));
        }
        public override double Map(double x, double y, double z)
        {
            if (y > 5.3) return y - 4.98; double dune = y - .5; if (dune < .7) dune = z < 7 ? y : (y - Dune(x, z)) * .88; double near = Math.Sqrt((x - 4) * (x - 4) + (z - 15.6) * (z - 15.6)) - 12.4; if (near > 1) return Min(dune, near); double hull = Math.Sqrt((x + 2.6) * (x + 2.6) + (z - 17.6) * (z - 17.6)) - 5.64, front = 10.4 - z; if (front > .6 && hull > .6) return Min(dune, Min(front, hull));
            double a = Drum(x, y, z, 5.2, 15.5, 3.4, 4.9, .35), b = Drum(x, y, z, 1.1, 13.6, 2.3, 3.1, .3), c = Drum(x, y, z, 9.6, 13.4, 2.9, 3.6, .3);
            double u = x - 1.0, door = Max(Arch(u, y, .62, 1.55), z - 13); b = Both(b, -door, .04);
            double slit = Box2((x - 5.6) , y - 3.35, .16, .75); slit = Max(slit, z - 14); a = Both(a, -slit, .03);
            double low = Both(Abs(hull + .24) - .22, y - 1.35, .1);
            return Min(dune, Blend(Blend(a, b, .3), Blend(c, low, .1), .25));
        }
        static double Swing(double v) { v = (v - Math.Floor(v)) * 2 - 1; return 4 * v * (1 - Abs(v)); }
        static double Dune(double x, double z) { return .24 * Swing(x * .0334 + z * .027 + .1) * Swing(z * .0366 - x * .0095) * Min(1, Max(0, (z - 7) * .12)); }
        public override int Skin(double x, double y, double z, double ny) { return y < .26 && y < Dune(x, z) + .02 ? 4 : 0; }
    }

    /// <summary>A pierced screen at the side throws its pattern on the wall and the floor.</summary>
    class HaLattice : HaPlace
    {
        public HaLattice() { Ex = 0; Ey = 1.6; Focus = 1060; Cx = 960; Cy = 610; High = 30; Turn = -40; Sun = 9; Sky = 1.6; Fill = .16; Closed = true; Far = 40; Top = 5.6; Size = .006; Gloss = .3; Rough = .07; Calm = true; }
        public override double Map(double x, double y, double z)
        {
            double d = Min(y, Min(Max(Min(4.7 - y, 8.2 - z), x - 5.32), x + 7)), thick = Max(5.2 - x, x - 5.32); if (thick > .3) return Min(d, thick);
            double u = Cell(z, .62), v = Cell(y - .1, .62), star = Min(Max(Abs(u), Abs(v)), (Abs(u) + Abs(v)) * .7071) - .185;     // a star of eight points
            double u2 = Cell(z + .31, .62), v2 = Cell(y + .21, .62), small = Max(Abs(u2), Abs(v2)) * .7071 + (Abs(u2) + Abs(v2)) * .3 - .075;
            return Min(d, Max(thick, -Min(star, small)));
        }
    }

    // ================================================================== the light

    class HaLight
    {
        const int W = 1920, H = 1080, HW = 960, HH = 540, GW = 240, GH = 135, Rays = 18;
        readonly HaPlace p; readonly int seed; readonly bool flip; readonly double sx, sy, sz, cy, sn; double tx, ty, tz, bx, by, bz; // the sun and two ways across it
        readonly double[] sunC, skyC, wallC; readonly Color sky, ground, light; readonly double dark, deepness;                                   // dark: 1 when the sky is that of the night
        float[] T, first; short[] N; byte[] K;                                                                                                 // for each dot: how far, which way the surface looks, what it is (0 surface, 1 sky, 2 mirrored surface, 3 mirrored sky)
        float[] E, I, V; float[] shine; float[] air, deep;

        static readonly object gate = new object(); static float[] tile; const int TS = 512;

        static double Lin(double v) { v /= 255; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
        static double Srgb(double v) { return v <= .0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055; }
        static double[] Lin(Color c) { return new[] { Lin(c.R), Lin(c.G), Lin(c.B) }; }
        static double Lum(double r, double g, double b) { return r * .2126 + g * .7152 + b * .0722; }
        /// <summary>Only the colour of it, as bright as asked for, and less strong when keep is small.</summary>
        static double[] Tint(double[] c, double bright, double keep) { double l = Math.Max(1e-4, Lum(c[0], c[1], c[2])); double[] r = new double[3]; for (int i = 0; i < 3; i++) r[i] = (1 + (Math.Min(4, c[i] / l) - 1) * keep) * bright; return r; }

        public HaLight(HaPlace place, int s, Color sky, Color ground, Color light, string sun)
        {
            p = place; seed = s; this.sky = sky; this.ground = ground; this.light = light; dark = 1 - Scene.Step(.02, .12, Lum(Lin(sky.R), Lin(sky.G), Lin(sky.B)));
            double way = p.Turn, high = p.High; if (s > 101) { way += (Scene.Hash(s, 1, 7) - .5) * 14; high += (Scene.Hash(s, 2, 7) - .5) * 9; } // another number, another hour
            if (p.Closed) flip = sun == "Left"; if (sun == "Left" && !p.Closed) way = 180 - way; else if (sun == "Above" && !p.Closed) high = Math.Max(high, 58);
            way *= Math.PI / 180; high *= Math.PI / 180; sx = Math.Cos(high) * Math.Cos(way); sy = Math.Sin(high); sz = Math.Cos(high) * Math.Sin(way);
            double l = Math.Sqrt(sx * sx + sz * sz); tx = sz / l; ty = 0; tz = -sx / l; bx = sy * tz - sz * ty; by = sz * tx - sx * tz; bz = sx * ty - sy * tx; cy = Math.Cos(p.Yaw * Math.PI / 180); sn = Math.Sin(p.Yaw * Math.PI / 180);
            sunC = Tint(Lin(light), p.Sun, .85); skyC = Tint(Lin(sky), p.Sky, .5); deepness = 1 - Scene.Step(.03, .25, Lum(Lin(ground.R), Lin(ground.G), Lin(ground.B))); wallC = Tint(Lin(ground), .56, 1 - .82 * deepness); double m = wallC.Max(); if (m > .9) for (int i = 0; i < 3; i++) wallC[i] = wallC[i] / m * .9;
            lock (gate) if (tile == null) { float[] t = new float[TS * TS]; Parallel.For(0, TS, delegate(int y) { for (int x = 0; x < TS; x++) { double sum = 0, k = .5; int n = 8; for (int i = 0; i < 6; i++) { sum += (Wrapped(x * (double)n / TS, y * (double)n / TS, n, i) - .5) * k; k *= .56; n *= 2; } t[y * TS + x] = (float)sum; } }); tile = t; }
        }
        static double Wrapped(double x, double y, int n, int s)
        {
            int a = (int)x, b = (int)y; double u = x - a, v = y - b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int a1 = (a + 1) % n, b1 = (b + 1) % n;
            double q = Scene.Hash(a, b, s + 900), r = Scene.Hash(a1, b, s + 900), t = Scene.Hash(a, b1, s + 900), w = Scene.Hash(a1, b1, s + 900); return (q + (r - q) * u) * (1 - v) + (t + (w - t) * u) * v;
        }
        /// <summary>Unevenness out of a table, about -0.4 to 0.4.</summary>
        static double Wear(double x, double y)
        {
            x *= TS; y *= TS; double fx = Math.Floor(x), fy = Math.Floor(y); double u = x - fx, v = y - fy; int a = (int)fx & (TS - 1), b = (int)fy & (TS - 1), a1 = (a + 1) & (TS - 1), b1 = (b + 1) & (TS - 1); float[] t = tile;
            return (t[b * TS + a] * (1 - u) + t[b * TS + a1] * u) * (1 - v) + (t[b1 * TS + a] * (1 - u) + t[b1 * TS + a1] * u) * v;
        }

        // ------------------------------------------------------------------ going along a ray

        double March(double ox, double oy, double oz, double dx, double dy, double dz, double t, double far, double eps, double grow, int most)
        {
            double top = p.Top; for (int i = 0; i < most; i++)
            {
                double y = oy + dy * t, d = p.Map(ox + dx * t, y, oz + dz * t); if (d < eps + grow * t) return t; t += d; if (t > far || (dy > 0 && y > top)) return -1;
            }
            return t;
        }
        void Normal(double x, double y, double z, double h, out double nx, out double ny, out double nz)
        {
            double a = p.Map(x + h, y - h, z - h), b = p.Map(x - h, y - h, z + h), c = p.Map(x - h, y + h, z - h), d = p.Map(x + h, y + h, z + h); nx = a - b - c + d; ny = -a - b + c + d; nz = -a + b - c + d; double l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-9) { nx = 0; ny = 1; nz = 0; return; } l = 1 / l; nx *= l; ny *= l; nz *= l;
        }
        bool Lit(double x, double y, double z, double dx, double dy, double dz) { return March(x, y, z, dx, dy, dz, .004, p.Far, .0015, 0, 90) < 0; }

        void Ray(double x, double y, out double dx, out double dy, out double dz) { dx = (x - p.Cx) / p.Focus; dy = (p.Cy - y) / p.Focus; double l = 1 / Math.Sqrt(dx * dx + dy * dy + 1), z = l; dx *= l; dy *= l; double a = dx * cy + z * sn; dz = z * cy - dx * sn; dx = a; }

        /// <summary>A soft swell on the water turns the mirrored ray a little.</summary>
        void Mirror(double wx, double wz, double t, ref double dx, ref double dy, ref double dz)
        {
            double k = .020 / (1 + t * .05), a = Wear(wx * .09 + .2, wz * .035) * k + Math.Sin(wx * 1.3 + wz * 2.1) * .0009, b = Wear(wx * .07 + .6, wz * .05 + .3) * k; double l = 1 / Math.Sqrt(1 + a * a + b * b), nx = a * l, ny = l, nz = b * l, q = 2 * (dx * nx + dy * ny + dz * nz); dx -= q * nx; dy -= q * ny; dz -= q * nz; if (dy < .001) dy = .001;
        }
        /// <summary>What the eye meets at this place of the picture.</summary>
        void Look(double x, double y, double t0, bool bend, out double t, out double nx, out double ny, out double nz, out byte kind)
        {
            double dx, dy, dz; Ray(x, y, out dx, out dy, out dz); double grow = .35 / p.Focus; nx = 0; ny = 1; nz = 0; t = March(p.Ex, p.Ey, p.Ez, dx, dy, dz, t0, p.Far, .0004, grow, 140); if (t < 0) { t = 0; kind = 1; return; }
            double X = p.Ex + dx * t, Y = p.Ey + dy * t, Z = p.Ez + dz * t; kind = 0;
            if (Y < p.Water)
            {
                double tw = (p.Water - p.Ey) / dy; X = p.Ex + dx * tw; Y = p.Water; Z = p.Ez + dz * tw; Mirror(X, Z, tw, ref dx, ref dy, ref dz); double t2 = March(X, Y, Z, dx, dy, dz, .02, p.Far, .001, grow, 110); if (t2 < 0) { t = 0; kind = 3; return; }
                kind = 2; t = t2; X += dx * t2; Y += dy * t2; Z += dz * t2; Normal(X, Y, Z, .004, out nx, out ny, out nz); return;
            }
            if (bend) Normal(X, Y, Z, Math.Max(.0012, t * .5 / p.Focus), out nx, out ny, out nz);
        }
        void Spot(double x, double y, double t, byte kind, out double X, out double Y, out double Z)
        {
            double dx, dy, dz; Ray(x, y, out dx, out dy, out dz); if (kind < 2) { X = p.Ex + dx * t; Y = p.Ey + dy * t; Z = p.Ez + dz * t; return; }
            double tw = (p.Water - p.Ey) / dy; X = p.Ex + dx * tw; Y = p.Water; Z = p.Ez + dz * tw; Mirror(X, Z, tw, ref dx, ref dy, ref dz); X += dx * t; Y += dy * t; Z += dz * t;
        }

        // ------------------------------------------------------------------ what a surface gives back

        double[] skinR = new double[6], skinG = new double[6], skinB = new double[6];
        void Skins()
        {
            double[] bright = { 1, .86, .44, .10, .92, .74 }; for (int i = 0; i < 6; i++) { skinR[i] = wallC[0] * bright[i]; skinG[i] = wallC[1] * bright[i]; skinB[i] = wallC[2] * bright[i]; }
            skinR[2] *= 1.22; skinB[2] *= .66; skinR[4] *= 1.05; skinB[4] *= .88; skinR[3] = skinG[3] = skinB[3] = .02;
        }
        /// <summary>The light of the sky from one side: brighter near the horizon and round the sun.</summary>
        double SkyAt(double dx, double dy, double dz) { if (dy < 0) return .34; double s = dx * sx + dy * sy + dz * sz; if (s < 0) s = 0; s *= s; return .82 + .34 * (1 - dy) * (1 - dy) + .5 * s * s; }

        /// <summary>The light that comes to a surface from everywhere but the sun itself: rays go out, and what they meet is lit by the sun as well.</summary>
        void Gather(double x, double y, double z, double nx, double ny, double nz, double r1, double r2, float[] to, int o)
        {
            double ax, ay, az, l; if (Math.Abs(ny) < .9) { ax = nz; ay = 0; az = -nx; } else { ax = 0; ay = -nz; az = ny; } l = 1 / Math.Sqrt(ax * ax + ay * ay + az * az); ax *= l; ay *= l; az *= l; double ex = ny * az - nz * ay, ey = nz * ax - nx * az, ez = nx * ay - ny * ax;
            double r = 0, g = 0, b = 0; x += nx * .012; y += ny * .012; z += nz * .012;
            for (int i = 0; i < Rays; i++)
            {
                double u = (i + r1) / Rays, v = i * .6180339887 + r2; v = (v - Math.Floor(v)) * 6.283185307; double q = Math.Sqrt(u), c = Math.Cos(v) * q, s = Math.Sin(v) * q, w = Math.Sqrt(1 - u), dx = ax * c + ex * s + nx * w, dy = ay * c + ey * s + ny * w, dz = az * c + ez * s + nz * w;
                double t = March(x, y, z, dx, dy, dz, .01, p.Far, .008, .008, 40); if (t < 0) { double k = SkyAt(dx, dy, dz); r += skyC[0] * k; g += skyC[1] * k; b += skyC[2] * k; continue; }
                double hx = x + dx * t, hy = y + dy * t, hz = z + dz * t, mx, my, mz; Normal(hx, hy, hz, .006, out mx, out my, out mz); int skin = p.Skin(hx, hy, hz, my); double sun = (mx * sx + my * sy + mz * sz) * sunPart;
                if (sun > 0 && (!Lit(hx + mx * .02, hy + my * .02, hz + mz * .02, sx, sy, sz))) sun = 0; if (sun < 0) sun = 0; if (lamp > 0) sun += Lamps(hx, hy, hz, mx, my, mz, 0);
                double fill = p.Fill * (.8 + .2 * my); r += skinR[skin] * (sun * sunC[0] + fill * fillC[0]); g += skinG[skin] * (sun * sunC[1] + fill * fillC[1]); b += skinB[skin] * (sun * sunC[2] + fill * fillC[2]);
            }
            to[o] = (float)(r / Rays); to[o + 1] = (float)(g / Rays); to[o + 2] = (float)(b / Rays);
        }
        double[] fillC; double sunPart = 1, lamp = 0;
        /// <summary>A small lamp, hidden in a niche. Its light is counted in parts of the sun.</summary>
        double Lamps(double x, double y, double z, double nx, double ny, double nz, double turn)
        {
            double lx, ly, lz; p.LampAt(x, y, z, out lx, out ly, out lz); lx += Math.Cos(turn) * .05 * (turn == 0 ? 0 : 1); lz += Math.Sin(turn) * .05; double dx = lx - x, dy = ly - y, dz = lz - z, l = Math.Sqrt(dx * dx + dy * dy + dz * dz); if (l > 12) return 0; dx /= l; dy /= l; dz /= l; double c = nx * dx + ny * dy + nz * dz; if (c <= 0 || lamp * c < .003 * l * l) return 0;
            if (March(x + nx * .01, y + ny * .01, z + nz * .01, dx, dy, dz, .004, l - .01, .0015, 0, 40) >= 0) return 0; return lamp * c / (l * l + .08);
        }

        // ------------------------------------------------------------------ the picture

        static readonly int[] order = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        const double S15 = 1 / 32000.0;

        /// <summary>Smooths over neighbours that lie on the same surface.</summary>
        void Even(ref float[] a, int n, int w, int h, float[] P, float[] Q, int step, double tight)
        {
            float[] from = a, to = new float[a.Length]; double[] k = { .25, .25, .125 }; // these weights take a pattern of four by four away completely
            Parallel.For(0, h, delegate(int y)
            {
                double s0, s1, s2; for (int x = 0; x < w; x++)
                {
                    int o = y * w + x; if (P[o * 4 + 3] < 0) { for (int i = 0; i < n; i++) to[o * n + i] = from[o * n + i]; continue; } double sum = 0; s0 = s1 = s2 = 0; double nx = Q[o * 3], ny = Q[o * 3 + 1], nz = Q[o * 3 + 2], pt = tight / P[o * 4 + 3]; 
                    for (int j = -2; j <= 2; j++) { int yy = y + j * step; if (yy < 0 || yy >= h) continue; for (int i = -2; i <= 2; i++) { int xx = x + i * step; if (xx < 0 || xx >= w) continue; int q = yy * w + xx; if (P[q * 4 + 3] < 0) continue; double c = nx * Q[q * 3] + ny * Q[q * 3 + 1] + nz * Q[q * 3 + 2]; if (c < .5) continue; double d = ((P[q * 4] - P[o * 4]) * nx + (P[q * 4 + 1] - P[o * 4 + 1]) * ny + (P[q * 4 + 2] - P[o * 4 + 2]) * nz) * pt; c *= c; c *= c; c = c * c / (1 + d * d) * k[Math.Abs(i)] * k[Math.Abs(j)]; sum += c; s0 += from[q * n] * c; if (n > 1) { s1 += from[q * n + 1] * c; s2 += from[q * n + 2] * c; } } }
                    sum = 1 / sum; to[o * n] = (float)(s0 * sum); if (n > 1) { to[o * n + 1] = (float)(s1 * sum); to[o * n + 2] = (float)(s2 * sum); }
                }
            }); a = to;
        }

        public BitmapSource Paint()
        {
            Skins(); fillC = new double[3]; for (int i = 0; i < 3; i++) fillC[i] = p.Lamp > 0 ? skyC[i] * (1 - .5 * dark) : skyC[i] * .5 + sunC[i] / p.Sun * .5 * p.Sky; if (p.Lamp > 0 && dark > 0) { sunPart = 1 - dark; lamp = p.Lamp * dark; }
            T = new float[W * H]; first = new float[GW * GH]; N = new short[W * H * 3]; K = new byte[W * H];
            // 1. what is seen. Small squares go ahead together, then each dot by itself
            Parallel.For(0, GH, delegate(int gy)
            {
                double dx, dy, dz, t, nx, ny, nz; byte kind; for (int gx = 0; gx < GW; gx++)
                {
                    Ray(gx * 8 + 4, gy * 8 + 4, out dx, out dy, out dz); double wide = 6.2 / p.Focus; t = 0; for (int i = 0; i < 90 && t < p.Far; i++) { double d = p.Map(p.Ex + dx * t, p.Ey + dy * t, p.Ez + dz * t) - wide * t; if (d < .003 * t + .001) break; t += d * .98; } double from = Math.Max(0, t * .995 - .001); first[gy * GW + gx] = (float)from;
                    for (int y = gy * 8; y < gy * 8 + 8; y++) for (int x = gx * 8; x < gx * 8 + 8; x++)
                        {
                            int o = y * W + x; bool bend = (x & 3) == 0 || K[o - 1] != 0; Look(x + .5, y + .5, from, bend, out t, out nx, out ny, out nz, out kind);
                            if (!bend && kind == 0) // on the same plane as the dot before it: the same direction
                            {
                                double X, Y, Z, X1, Y1, Z1; Spot(x + .5, y + .5, t, 0, out X, out Y, out Z); Spot(x - .5, y + .5, T[o - 1], 0, out X1, out Y1, out Z1); nx = N[o * 3 - 3] * S15; ny = N[o * 3 - 2] * S15; nz = N[o * 3 - 1] * S15;
                                if (Math.Abs((X - X1) * nx + (Y - Y1) * ny + (Z - Z1) * nz) > .0001 + .00001 * t) Normal(X, Y, Z, Math.Max(.0012, t * .5 / p.Focus), out nx, out ny, out nz);
                            }
                            T[o] = (float)t; K[o] = kind; N[o * 3] = (short)(nx * 32000); N[o * 3 + 1] = (short)(ny * 32000); N[o * 3 + 2] = (short)(nz * 32000);
                        }
                }
            });
            // 2. light from all sides, on a coarse net
            float[] P = new float[GW * GH * 4], Q = new float[GW * GH * 3], G = new float[GW * GH * 3];
            Parallel.For(0, GH, delegate(int gy)
            {
                double X, Y, Z; for (int gx = 0; gx < GW; gx++)
                {
                    int o = gy * GW + gx, f = (gy * 8 + 4) * W + gx * 8 + 4; if ((K[f] & 1) == 1) { P[o * 4 + 3] = -1; continue; } Spot(gx * 8 + 4.5, gy * 8 + 4.5, T[f], K[f], out X, out Y, out Z); double nx = N[f * 3] * S15, ny = N[f * 3 + 1] * S15, nz = N[f * 3 + 2] * S15;
                    P[o * 4] = (float)X; P[o * 4 + 1] = (float)Y; P[o * 4 + 2] = (float)Z; P[o * 4 + 3] = T[f] + (K[f] == 2 ? 1000 : 0); Q[o * 3] = (float)nx; Q[o * 3 + 1] = (float)ny; Q[o * 3 + 2] = (float)nz; int c = order[(gy & 3) * 4 + (gx & 3)]; Gather(X, Y, Z, nx, ny, nz, (c + .5) / 16, (c * 7 % 16 + .5) / 16, G, o * 3);
                }
            });
            for (int i = 0; i < GW * GH; i++) if (P[i * 4 + 3] > 999) P[i * 4 + 3] -= 1000; Even(ref G, 3, GW, GH, P, Q, 1, 40); Even(ref G, 3, GW, GH, P, Q, 2, 40); if (p.Calm) Even(ref G, 3, GW, GH, P, Q, 3, 40);
            // 3. the sun, in half size: first the coarse net, then the edges of the shadows with many rays
            byte[] net = new byte[GW * GH]; Parallel.For(0, GH, delegate(int gy) { for (int gx = 0; gx < GW; gx++) { int o = gy * GW + gx; net[o] = P[o * 4 + 3] < 0 ? (byte)3 : Sunny(P[o * 4], P[o * 4 + 1], P[o * 4 + 2], Q[o * 3], Q[o * 3 + 1], Q[o * 3 + 2]); } });
            byte[] calm = new byte[GW * GH]; for (int y = 0; y < GH; y++) for (int x = 0; x < GW; x++) { int o = y * GW + x; byte v = net[o]; for (int j = -1; j <= 1 && v < 2; j++) for (int i = -1; i <= 1; i++) { int xx = x + i, yy = y + j; if (xx < 0 || yy < 0 || xx >= GW || yy >= GH) continue; int n = net[yy * GW + xx]; if (n < 3 && n != v) { v = 2; break; } } calm[o] = v; } net = calm; // close to an edge nothing is taken for granted
            V = new float[HW * HH]; float[] P2 = new float[HW * HH * 4], Q2 = new float[HW * HH * 3];
            Parallel.For(0, HH, delegate(int y)
            {
                double X, Y, Z; for (int x = 0; x < HW; x++)
                {
                    int o = y * HW + x, f = y * 2 * W + x * 2; if ((K[f] & 1) == 1) { P2[o * 4 + 3] = -1; continue; } Spot(x * 2 + .5, y * 2 + .5, T[f], K[f], out X, out Y, out Z); double nx = N[f * 3] * S15, ny = N[f * 3 + 1] * S15, nz = N[f * 3 + 2] * S15; P2[o * 4] = (float)X; P2[o * 4 + 1] = (float)Y; P2[o * 4 + 2] = (float)Z; P2[o * 4 + 3] = T[f] + (K[f] == 2 ? .001f : 0); Q2[o * 3] = (float)nx; Q2[o * 3 + 1] = (float)ny; Q2[o * 3 + 2] = (float)nz;
                    double c = nx * sx + ny * sy + nz * sz; if (sunPart > 0 && c > 0)
                    {
                        int gx = Math.Min(GW - 2, Math.Max(0, (x * 2 - 4) >> 3)), gy = Math.Min(GH - 2, Math.Max(0, (y * 2 - 4) >> 3)), a = gy * GW + gx, all = net[a]; bool same = all < 2 && net[a + 1] == all && net[a + GW] == all && net[a + GW + 1] == all && Near(P, Q, a, X, Y, Z, nx, ny, nz) && Near(P, Q, a + 1, X, Y, Z, nx, ny, nz) && Near(P, Q, a + GW, X, Y, Z, nx, ny, nz) && Near(P, Q, a + GW + 1, X, Y, Z, nx, ny, nz);
                        if (same) V[o] = all; else
                        {
                            const int many = 7; int lit = 0, one = order[(y & 3) * 4 + (x & 3)]; double turn = one * .3926990817, part = (one * 7 % 16 + .5) / 16, off = .012 + .0006 * T[f]; X += nx * .006; Y += ny * .006; Z += nz * .006; 
                            for (int i = 0; i < many; i++) { double r = Math.Sqrt((i + part) / many) * p.Size, w = i * 2.399963 + turn, u = Math.Cos(w) * r, v = Math.Sin(w) * r; if (Lit(X, Y, Z, sx + tx * u + bx * v, sy + ty * u + by * v, sz + tz * u + bz * v)) lit++; if (i == 4 && (lit == 0 || lit == 5) && all < 2) { if (lit > 0) lit = many; break; } }
                            V[o] = lit / (float)many;
                        }
                    }
                }
            });
            Even(ref V, 1, HW, HH, P2, Q2, 1, 90);
            // 4. both together in half size
            E = new float[HW * HH * 3]; I = new float[HW * HH * 3];
            Parallel.For(0, HH, delegate(int y)
            {
                double[] wx = new double[4], wy = new double[4]; double gv = (y * 2 - 4) / 8.0, fv = Math.Floor(gv); int j0 = (int)fv - 1; Curve(gv - fv, wy);
                for (int x = 0; x < HW; x++)
                {
                    int o = y * HW + x; if (P2[o * 4 + 3] < 0) continue; double gu = (x * 2 - 4) / 8.0, fu = Math.Floor(gu); int i0 = (int)fu - 1; Curve(gu - fu, wx); double X = P2[o * 4], Y = P2[o * 4 + 1], Z = P2[o * 4 + 2], nx = Q2[o * 3], ny = Q2[o * 3 + 1], nz = Q2[o * 3 + 2], sum = 1e-7, r = 0, g = 0, b = 0, tight = 30 / P2[o * 4 + 3];
                    for (int j = 0; j < 4; j++) { int yy = Math.Max(0, Math.Min(GH - 1, j0 + j)); for (int i = 0; i < 4; i++) { int xx = Math.Max(0, Math.Min(GW - 1, i0 + i)), q = yy * GW + xx; if (P[q * 4 + 3] < 0) continue; double c = nx * Q[q * 3] + ny * Q[q * 3 + 1] + nz * Q[q * 3 + 2]; if (c < .1) c = .1; c *= c; c *= c; c *= c; double d = ((P[q * 4] - X) * nx + (P[q * 4 + 1] - Y) * ny + (P[q * 4 + 2] - Z) * nz) * tight; c = (c + 1e-5) / (1 + d * d) * wx[i] * wy[j]; sum += c; r += G[q * 3] * c; g += G[q * 3 + 1] * c; b += G[q * 3 + 2] * c; } }
                    // corners a little darker, finer than the net can see
                    double ao = 0; for (int i = 1; i <= 3; i++) { double h = i * .055; ao += Math.Max(0, h - p.Map(X + nx * h, Y + ny * h, Z + nz * h)) / h; } ao = 1 - .06 * ao; sum = ao / sum; 
                    double sun = Math.Max(0, nx * sx + ny * sy + nz * sz) * V[o] * sunPart; if (lamp > 0) for (int i = 0; i < 3; i++) sun += Lamps(X, Y, Z, nx, ny, nz, 1 + (order[(y & 3) * 4 + (x & 3)] / 16.0 + i) * 2.0944) / 3; 
                    I[o * 3] = (float)(r * sum); I[o * 3 + 1] = (float)(g * sum); I[o * 3 + 2] = (float)(b * sum);
                    E[o * 3] = (float)(r * sum + sun * sunC[0]); E[o * 3 + 1] = (float)(g * sum + sun * sunC[1]); E[o * 3 + 2] = (float)(b * sum + sun * sunC[2]);
                }
            });
            if (lamp > 0) Even(ref E, 3, HW, HH, P2, Q2, 1, 90);
            if (p.Gloss > 0) Shining(P2, Q2); if (p.Air > 0 && sunPart > 0) Haze(P);
            return Colour(P2, Q2);
        }
        static void Curve(double t, double[] w) { double u = 1 - t; w[0] = u * u * u / 6; w[1] = (3 * t * t * t - 6 * t * t + 4) / 6; w[2] = (3 * u * u * u - 6 * u * u + 4) / 6; w[3] = t * t * t / 6; }
        static bool Near(float[] P, float[] Q, int q, double X, double Y, double Z, double nx, double ny, double nz) { return P[q * 4 + 3] > 0 && nx * Q[q * 3] + ny * Q[q * 3 + 1] + nz * Q[q * 3 + 2] > .97 && Math.Abs((P[q * 4] - X) * nx + (P[q * 4 + 1] - Y) * ny + (P[q * 4 + 2] - Z) * nz) < .012 * P[q * 4 + 3]; }
        /// <summary>0 in the shade, 1 in the sun, 2 at an edge.</summary>
        byte Sunny(double x, double y, double z, double nx, double ny, double nz)
        {
            if (nx * sx + ny * sy + nz * sz <= 0 || sunPart <= 0) return 0; x += nx * .008; y += ny * .008; z += nz * .008; int n = 0; double s = p.Size * 1.25;
            for (int i = 0; i < 4; i++) { double u = i == 0 ? s : i == 1 ? -s : 0, v = i == 2 ? s : i == 3 ? -s : 0; if (Lit(x, y, z, sx + tx * u + bx * v, sy + ty * u + by * v, sz + tz * u + bz * v)) n++; if (n != 0 && n != i + 1) return 2; } return n == 0 ? (byte)0 : (byte)1;
        }

        /// <summary>What a floor with a little shine mirrors, softly.</summary>
        void Shining(float[] P2, float[] Q2)
        {
            const int w = 480, h = 270; double[] usual = new double[3]; int count = 1; for (int i = 0; i < HW * HH; i += 97) if (P2[i * 4 + 3] > 0) { usual[0] += I[i * 3]; usual[1] += I[i * 3 + 1]; usual[2] += I[i * 3 + 2]; count++; } for (int i = 0; i < 3; i++) usual[i] /= count;
            float[] R = new float[w * h * 3], P = new float[w * h * 4], Q = new float[w * h * 3];
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0; x < w; x++)
                {
                    int o = y * w + x, f = y * 2 * HW + x * 2; for (int i = 0; i < 4; i++) P[o * 4 + i] = P2[f * 4 + i]; for (int i = 0; i < 3; i++) Q[o * 3 + i] = Q2[f * 3 + i]; if (P[o * 4 + 3] < 0 || Q[o * 3 + 1] < .9 || P[o * 4 + 1] > .02) { P[o * 4 + 3] = -1; continue; }
                    double dx = P[o * 4] - p.Ex, dy = P[o * 4 + 1] - p.Ey, dz = P[o * 4 + 2] - p.Ez, l = 1 / Math.Sqrt(dx * dx + dy * dy + dz * dz), r0 = 0, g0 = 0, b0 = 0; dx *= l; dy *= -l; dz *= l; const int many = 3;
                    for (int i = 0; i < many; i++)
                    {
                        double a = (order[(y & 3) * 4 + (x & 3)] / 16.0 + i) * 2.0944, q = p.Rough * Math.Sqrt((i + .5) / many), ex = dx + Math.Cos(a) * q, ey = Math.Max(.01, dy + Math.Sin(a) * q), ez = dz, k = 1 / Math.Sqrt(ex * ex + ey * ey + ez * ez); ex *= k; ey *= k; ez *= k; double X = P[o * 4], Y = P[o * 4 + 1] + .01, Z = P[o * 4 + 2], t = March(X, Y, Z, ex, ey, ez, .01, p.Far, .003, .002, 60);
                        if (t < 0) { k = SkyAt(ex, ey, ez); r0 += skyC[0] * k; g0 += skyC[1] * k; b0 += skyC[2] * k; continue; } X += ex * t; Y += ey * t; Z += ez * t; double nx, ny, nz; Normal(X, Y, Z, .005, out nx, out ny, out nz); int skin = p.Skin(X, Y, Z, ny);
                        // the light there is known already when we can see the place itself
                        double vx = X - p.Ex, vy = Y - p.Ey, vz = Z - p.Ez, cx = vx * cy - vz * sn, cz = vx * sn + vz * cy; int e = -1; if (cz > .1) { int hx = (int)((cx / cz * p.Focus + p.Cx) / 2), hy = (int)((p.Cy - vy / cz * p.Focus) / 2); if (hx >= 0 && hy >= 0 && hx < HW && hy < HH) { e = hy * HW + hx; double qx = P2[e * 4] - X, qy = P2[e * 4 + 1] - Y, qz = P2[e * 4 + 2] - Z; if (P2[e * 4 + 3] < 0 || qx * qx + qy * qy + qz * qz > .05) e = -1; } }
                        if (e >= 0) { r0 += E[e * 3] * skinR[skin]; g0 += E[e * 3 + 1] * skinG[skin]; b0 += E[e * 3 + 2] * skinB[skin]; } else { double sun = Math.Max(0, nx * sx + ny * sy + nz * sz) * sunPart; if (sun > 0 && !Lit(X + nx * .01, Y + ny * .01, Z + nz * .01, sx, sy, sz)) sun = 0; r0 += skinR[skin] * (sun * sunC[0] + usual[0]); g0 += skinG[skin] * (sun * sunC[1] + usual[1]); b0 += skinB[skin] * (sun * sunC[2] + usual[2]); }
                    }
                    double fr = 1 - dy; fr *= fr * fr * fr * fr; fr = (.035 + .55 * fr) * p.Gloss / many; R[o * 3] = (float)(r0 * fr); R[o * 3 + 1] = (float)(g0 * fr); R[o * 3 + 2] = (float)(b0 * fr);
                }
            });
            Even(ref R, 3, w, h, P, Q, 1, 90); Even(ref R, 3, w, h, P, Q, 2, 90); shine = R;
        }

        /// <summary>The sun shows in the air of a room.</summary>
        void Haze(float[] P)
        {
            float[] a = new float[GW * GH]; const int many = 14; Parallel.For(0, GH, delegate(int gy)
            {
                double dx, dy, dz; for (int gx = 0; gx < GW; gx++) { int o = gy * GW + gx; Ray(gx * 8 + 4.5, gy * 8 + 4.5, out dx, out dy, out dz); double far = P[o * 4 + 3] < 0 ? 16 : Math.Min(16, P[o * 4 + 3]), step = far / many, off = (order[(gy & 3) * 4 + (gx & 3)] + .5) / 16, n = 0; for (int i = 0; i < many; i++) { double t = (i + off) * step, X = p.Ex + dx * t, Y = p.Ey + dy * t, Z = p.Ez + dz * t; if (p.Map(X, Y, Z) > .005 && Lit(X, Y, Z, sx, sy, sz)) n++; } a[o] = (float)(n * step * p.Air); }
            }); float[] to = new float[a.Length], D = deep = new float[a.Length]; for (int i = 0; i < D.Length; i++) D[i] = P[i * 4 + 3] < 0 ? 40 : Math.Min(40, P[i * 4 + 3]);
            for (int go = 1; go < 4; go++) { int step = go; Parallel.For(0, GH, delegate(int y) { for (int x = 0; x < GW; x++) { int o = y * GW + x; double sum = 0, v = 0; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { int xx = x + i * step, yy = y + j * step; if (xx < 0 || yy < 0 || xx >= GW || yy >= GH) continue; int q = yy * GW + xx; double d = (D[q] - D[o]) / Math.Min(D[o], D[q]), k = 1 / (1 + 60 * d * d); sum += k; v += a[q] * k; } to[o] = (float)(v / sum); } }); float[] was = a; a = to; to = was; }
            air = a;
        }

        double p50, p95, power, scale; double[] cast = { 1, 1, 1 }, own; double shadeTo, lightFrom;
        /// <summary>The eye gets used to the light: the walls become as bright as the colour that was chosen for them, and the sun stays below white.</summary>
        void Grade(float[] P2, float[] Q2)
        {
            double wb = .85 - .75 * deepness, er = 0, eg = 0, eb = 0; for (int i = 0; i < E.Length; i += 27) { double m = 1 / (.05 + E[i] + E[i + 1] + E[i + 2]); er += E[i] * m; eg += E[i + 1] * m; eb += E[i + 2] * m; } double el = Lum(er, eg, eb); cast = new[] { Math.Pow(el / er, wb), Math.Pow(el / eg, wb), Math.Pow(el / eb, wb) };
            List<double> l = new List<double>(); for (int y = 4; y < HH; y += 9) for (int x = 4; x < HW; x += 9) { int o = y * HW + x; if (P2[o * 4 + 3] < 0) continue; int k = p.Skin(P2[o * 4], P2[o * 4 + 1], P2[o * 4 + 2], Q2[o * 3 + 1]); if (k == 3) continue; l.Add(Lum(E[o * 3] * wallC[0], E[o * 3 + 1] * wallC[1], E[o * 3 + 2] * wallC[2])); } l.Sort(); if (l.Count == 0) l.Add(.3);
            p50 = Math.Max(1e-4, l[(int)(l.Count * .5)]); p95 = Math.Max(p50 * 1.25, l[(int)(l.Count * .95)]); double g = Lum(Lin(ground.R), Lin(ground.G), Lin(ground.B)), a = Math.Max(.006, g * (.98 - .30 * g)), b = .86 * (1 - Math.Exp(-(.40 + 3.65 * g))); b = Math.Max(b, a * 1.5); b = Math.Min(b, .84);
            power = Math.Max(.5, Math.Min(1.25, Math.Log(b / a) / Math.Log(p95 / p50))); double mid = Math.Sqrt(p50 * p95), at = Math.Sqrt(a * b); scale = at / Math.Pow(mid, power); own = Tint(Lin(ground), 1, .9); shadeTo = a; lightFrom = b;
        }

        BitmapSource Colour(float[] P2, float[] Q2)
        {
            Grade(P2, Q2); for (int i = 0; i <= 4096; i++) { double v = i / 4096.0; screen[i] = (float)(Srgb(v * v) * 255); v *= v; double l = Math.Max(1e-6, v * v * 256), to = scale * Math.Pow(l, power); if (to > .58) to = .58 + .32 * (1 - Math.Exp(-(to - .58) / .32)); film[i] = (float)to; } byte[] px = new byte[W * H * 4]; double[] sk = Lin(sky), li = Lin(light); double skyL = Lum(sk[0], sk[1], sk[2]);
            Parallel.For(0, H, delegate(int y)
            {
                double[] c = new double[3], sum = new double[3]; double t, nx, ny, nz; byte kind;
                for (int x = 0; x < W; x++)
                {
                    int o = y * W + x; bool edge = Differs(o, x + 1 < W ? o + 1 : o) || Differs(o, y + 1 < H ? o + W : o) || (x > 0 && Differs(o, o - 1)) || (y > 0 && Differs(o, o - W));
                    if (!edge) Dot(x + .5, y + .5, T[o], N[o * 3] * S15, N[o * 3 + 1] * S15, N[o * 3 + 2] * S15, K[o], P2, Q2, sk, li, sum);
                    else
                    {
                        sum[0] = sum[1] = sum[2] = 0; for (int i = 0; i < 4; i++) { double ax = x + (i == 0 ? .125 : i == 1 ? .625 : i == 2 ? .375 : .875), ay = y + (i == 0 ? .375 : i == 1 ? .125 : i == 2 ? .875 : .625); Look(ax, ay, first[(y >> 3) * GW + (x >> 3)], true, out t, out nx, out ny, out nz, out kind); Dot(ax, ay, t, nx, ny, nz, kind, P2, Q2, sk, li, c); sum[0] += c[0] * .25; sum[1] += c[1] * .25; sum[2] += c[2] * .25; }
                    }
                    int q = (y * W + (flip ? W - 1 - x : x)) * 4; double z = Scene.Hash(x, y, 3) - .5; px[q] = Scene.B(Show(sum[2]) + z); px[q + 1] = Scene.B(Show(sum[1]) + z); px[q + 2] = Scene.B(Show(sum[0]) + z); px[q + 3] = 255;
                }
            });
            return Scene.Done(px, W, H);
        }
        readonly float[] screen = new float[4097], film = new float[4097];
        double Show(double v) { if (v <= 0) return 0; if (v >= 1) return 255; v = Math.Sqrt(v) * 4096; int i = (int)v; return i > 4095 ? 255 : screen[i] + (screen[i + 1] - screen[i]) * (v - i); }
        double Film(double l) { l = Math.Sqrt(Math.Sqrt(l / 256)) * 4096; int i = (int)l; return i > 4095 ? film[4096] : film[i] + (film[i + 1] - film[i]) * (l - i); }
        bool Differs(int a, int b)
        {
            if (K[a] != K[b]) return true; if (K[a] == 1 || K[a] == 3) return false; double c = (N[a * 3] * (double)N[b * 3] + N[a * 3 + 1] * (double)N[b * 3 + 1] + N[a * 3 + 2] * (double)N[b * 3 + 2]) * S15 * S15; if (c < .93) return true; double d = T[a] - T[b]; if (d < 0) d = -d; return d > .05 * T[a] + .02;
        }

        /// <summary>The sky as it is seen, or the sea below it.</summary>
        void Air(double dx, double dy, double dz, double[] sk, double[] li, double[] c)
        {
            double s = Math.Max(0, dx * sx + dy * sy + dz * sz), glow = Math.Pow(s, 6) * .22, up = Math.Max(0, dy), fade = 1 / (1 + 3.2 * up), l = Lum(sk[0], sk[1], sk[2]);
            double cloud = 0; if (dy > 0) { double k = 1 / (dy + .16); cloud = Wear(dx * k * .055 + seed * .13, dz * k * .16 + .4); cloud = Scene.Step(.02, .38, cloud) * .26; }
            for (int i = 0; i < 3; i++) { double v = sk[i] * (.70 + .42 * fade); v += (li[i] * (.25 + .75 * Math.Min(1, l * 2.4)) - v) * (glow * .8 + .30 * Math.Pow(1 - Math.Min(1, up), 9) + cloud * .6); c[i] = v; }
            if (p.Sea && dy < 0)
            {
                double k = 34 / Math.Max(.0016, -dy), wx = dx * k, wz = dz * k, far = Math.Min(1, 1 / (1 + k * .0011)), a = Wear(wx * .0052, wz * .021) + Wear(wx * .021 + .3, wz * .09) * .6 * far, deep = Scene.Step(0, .22, -dy), g = Math.Pow(Math.Max(0, 1 - Math.Abs(dx / dz - sx / Math.Max(.05, sz)) * 1.1), 2) * .35;
                for (int i = 0; i < 3; i++) { double sea = sk[i] * (i == 0 ? .36 : i == 1 ? .52 : .60); double v = c[i] * .82 + (sea - c[i] * .82) * (.42 + .5 * deep); v *= 1 + a * (.32 + .3 * deep); v += (li[i] - v) * Math.Max(0, a - .06) * g * 2.2; c[i] = v + (sk[i] - v) * .45 * Math.Exp(dy * 90); }
            }
        }

        void Dot(double x, double y, double t, double nx, double ny, double nz, byte kind, float[] P2, float[] Q2, double[] sk, double[] li, double[] c)
        {
            double dx, dy, dz; Ray(x, y, out dx, out dy, out dz); double water = 0;
            if (kind >= 2) { double tw = (p.Water - p.Ey) / dy, down = -dy; water = 1 - down; water *= water * water * water * water; water = .30 + .68 * water; if (kind == 3) { Mirror(p.Ex + dx * tw, p.Ez + dz * tw, tw, ref dx, ref dy, ref dz); } }
            double r, g, b; if ((kind & 1) == 1) { Air(dx, dy, dz, sk, li, c); if (kind == 1) return; r = c[0]; g = c[1]; b = c[2]; }
            else
            {
                double X, Y, Z; Spot(x, y, t, kind, out X, out Y, out Z); double hx = (x - .5) / 2, hy = (y - .5) / 2, fx = Math.Floor(hx), fy = Math.Floor(hy); int x0 = (int)fx, y0 = (int)fy; if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0; hx -= fx; hy -= fy; double sum = 0, best = -1, face = (nx * sx + ny * sy + nz * sz) * sunPart, sunK = 0, sun = 0; r = g = b = 0; float[] L = lamp > 0 ? E : I; double tight = 60 / t;
                for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
                    {
                        int xx = x0 + i, yy = y0 + j; if (xx >= HW) xx = HW - 1; if (yy >= HH) yy = HH - 1; int q = yy * HW + xx; if (P2[q * 4 + 3] < 0) continue; double k = nx * Q2[q * 3] + ny * Q2[q * 3 + 1] + nz * Q2[q * 3 + 2]; if (k < 0) k = 0; k *= k; k *= k; k *= k; double d = ((P2[q * 4] - X) * nx + (P2[q * 4 + 1] - Y) * ny + (P2[q * 4 + 2] - Z) * nz) * tight; k = k / (1 + d * d * 4) + 1e-6; if (k > best) best = k; k *= (i == 0 ? 1 - hx : hx) * (j == 0 ? 1 - hy : hy) + .0001; sum += k; r += L[q * 3] * k; g += L[q * 3 + 1] * k; b += L[q * 3 + 2] * k; if (Q2[q * 3] * sx + Q2[q * 3 + 1] * sy + Q2[q * 3 + 2] * sz > .02) { sunK += k; sun += V[q] * k; }
                    }
                if (best < .05) // nothing beside it lies on this surface: look a little further
                    for (int j = -2; j <= 3; j++) for (int i = -2; i <= 3; i++) { int xx = x0 + i, yy = y0 + j; if (xx < 0 || yy < 0 || xx >= HW || yy >= HH) continue; int q = yy * HW + xx; if (P2[q * 4 + 3] < 0) continue; double k = nx * Q2[q * 3] + ny * Q2[q * 3 + 1] + nz * Q2[q * 3 + 2]; if (k <= 0) continue; k *= k; k *= k; k *= k; double d = ((P2[q * 4] - X) * nx + (P2[q * 4 + 1] - Y) * ny + (P2[q * 4 + 2] - Z) * nz) * tight; k = k / (1 + d * d * 4); sum += k; r += L[q * 3] * k; g += L[q * 3 + 1] * k; b += L[q * 3 + 2] * k; }
                if (sum > 0) { r /= sum; g /= sum; b /= sum; } else { r = fillC[0] * p.Fill; g = fillC[1] * p.Fill; b = fillC[2] * p.Fill; }
                if (face > 0) { if (best > .3 && sunK > .1) sun /= sunK; else sun = Lit(X + nx * .008, Y + ny * .008, Z + nz * .008, sx, sy, sz) ? 1 : 0; sun *= face; r += sun * sunC[0]; g += sun * sunC[1]; b += sun * sunC[2]; }
                int skin = p.Skin(X, Y, Z, ny); double tone = Touch(skin, X, Y, Z, nx, ny, nz, kind == 2 ? t + 8 : t); r *= skinR[skin] * tone; g *= skinG[skin] * tone; b *= skinB[skin] * tone;
                if (shine != null && kind == 0 && ny > .9 && Y < .02) { double u = Math.Max(0, Math.Min(479, (x - .5) / 4)), v = Math.Max(0, Math.Min(269, (y - .5) / 4)); int a = Math.Min(478, (int)u), e = Math.Min(268, (int)v), q = (e * 480 + a) * 3; u -= a; v -= e; double k0 = (1 - u) * (1 - v), k1 = u * (1 - v), k2 = (1 - u) * v, k3 = u * v; r += shine[q] * k0 + shine[q + 3] * k1 + shine[q + 1440] * k2 + shine[q + 1443] * k3; g += shine[q + 1] * k0 + shine[q + 4] * k1 + shine[q + 1441] * k2 + shine[q + 1444] * k3; b += shine[q + 2] * k0 + shine[q + 5] * k1 + shine[q + 1442] * k2 + shine[q + 1445] * k3; }
                if (air != null) { double u = Math.Max(0, Math.Min(GW - 1.001, (x - 4.5) / 8)), v = Math.Max(0, Math.Min(GH - 1.001, (y - 4.5) / 8)); int a = (int)u, e = (int)v, q = e * GW + a; u -= a; v -= e; double all = 0, h = 0, far = Math.Min(40, t); for (int i = 0; i < 4; i++) { int e2 = q + (i & 1) + (i >> 1) * GW; double d = (deep[e2] - far) / Math.Min(deep[e2], far), k = ((i & 1) == 0 ? 1 - u : u) * (i < 2 ? 1 - v : v) / (1 + 60 * d * d) + 1e-5; all += k; h += air[e2] * k; } h /= all; r += h * sunC[0]; g += h * sunC[1]; b += h * sunC[2]; }
                r *= cast[0]; g *= cast[1]; b *= cast[2]; double l = Math.Max(1e-6, Lum(r, g, b)), to = Film(l); l = to / l; r *= l; g *= l; b *= l; if (deepness > 0) { double k = deepness * .7 * (1 - Scene.Step(shadeTo, shadeTo + (lightFrom - shadeTo) * .30, to)); r += (own[0] * to - r) * k; g += (own[1] * to - g) * k; b += (own[2] * to - b) * k; } double m = Math.Max(r, Math.Max(g, b)); if (m > 1) { double k = (1 - to) / (m - to); r = to + (r - to) * k; g = to + (g - to) * k; b = to + (b - to) * k; }
            }
            if (kind >= 2) { double body = .30; r = r * water + (1 - water) * sk[0] * body * .55; g = g * water + (1 - water) * sk[1] * body * .85; b = b * water + (1 - water) * sk[2] * body; }
            c[0] = r; c[1] = g; c[2] = b;
        }

        /// <summary>What one could feel with the hand: the trowel in the plaster, joints between stones, the grain of wood.</summary>
        double Touch(int skin, double x, double y, double z, double nx, double ny, double nz, double t)
        {
            double fine = 1 / (1 + t * t * .012), v = 0, o = (seed % 7) * .37; if (skin == 3) return 1;
            if (skin == 1)
            {
                double a = x / 1.15, b = z / 1.15; double row = Math.Floor(b); a += (((int)row) & 1) * .5; double ia = Math.Floor(a), fa = Math.Abs(a - ia - .5), fb = Math.Abs(b - row - .5), foot = t / p.Focus / 1.15, thin = .0032; double wide = foot * t / 1.7; // seen flat, a dot is long
                double ja = Math.Max(0, 1 - Math.Max(0, .5 - fa - thin) / Math.Max(.002, foot)) * Math.Min(1, thin / foot + .2), jb = Math.Max(0, 1 - Math.Max(0, .5 - fb - thin) / Math.Max(.002, wide)) * Math.Min(1, thin / wide + .1); double tone = (Scene.Hash((int)ia, (int)row, seed + 5) - .5) * .09;
                return 1 + tone + Wear(x * .31 + ia * .23, z * .31 + row * .31) * .22 + Wear(x * 1.7, z * 1.7) * .13 * fine - .42 * Math.Max(ja, jb);
            }
            if (skin == 2)
            {
                bool flat = ny > .7; double u = flat ? x : y, w = flat ? z : Math.Abs(nz) > .7 ? x : z; double row = Math.Floor(u / .19), f = Math.Abs(u / .19 - row - .5), foot = t / p.Focus / .19, off = Scene.Hash((int)row, 3, 11); double end = w / 2.6 + off, ie = Math.Floor(end), fe = Math.Abs(end - ie - .5), wide = foot * t / 1.7 * .19 / 2.6;
                double joint = Math.Max(0, 1 - Math.Max(0, .5 - f - .010) / Math.Max(.004, foot)) * Math.Min(1, .02 / foot + .15); joint = Math.Max(joint, Math.Max(0, 1 - Math.Max(0, .5 - fe - .001) / Math.Max(.0008, wide)) * Math.Min(1, .002 / wide));
                return 1 + (Scene.Hash((int)row, (int)ie, 21) - .5) * .30 + Wear(u * 1.9 + off, w * .11 + ie * .3) * .75 * (.4 + .6 * fine) + Wear(u * .7 + off, w * .06) * .30 - .55 * joint;
            }
            if (skin == 4) { double q = Wear(x * .055 + o, z * .055), wave = Math.Sin((z * 1.0 + x * .22 + q * 9) * 13) * .035 * fine * fine; return 1 + q * .22 + Wear(x * 1.9, z * 1.9) * .16 * fine + wave; }
            double ax = nx * nx, ay = ny * ny, az = nz * nz; ax *= ax; ay *= ay; az *= az; double sum = ax + ay + az; const double cut = .04; double all = 0;
            for (int i = 0; i < 3; i++)
            {
                double k = (i == 0 ? ax : i == 1 ? ay : az) / sum; if (k < cut) continue; double u = i == 0 ? z : x, w = i == 1 ? z : y, su = i == 0 ? sz : sx, sw = i == 1 ? sz : sy; double h = Wear(u * .30 + o, w * .21) * .13 + Wear(u * .085 + o + .4, w * .07) * .07;
                if (skin == 0) h += (Wear(u * .62 + w * .2, w * .80 - u * .12) - Wear((u + su * .02) * .62 + (w + sw * .02) * .2, (w + sw * .02) * .80 - (u + su * .02) * .12)) * .55 * fine; v += h * k; all += k;
            }
            return 1 + v / Math.Max(.01, all) * p.Grain;
        }
    }
}
