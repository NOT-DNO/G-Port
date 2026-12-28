using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GStudio
{
    /// <summary>Landscapes: nature, the sky, the city from afar. The ground is a real height field seen through a camera,
    /// with sun, shadows and air between; nothing is a drawn picture.</summary>
    static class MoreLands
    {
        public static readonly string[] Names = { "Valley", "Snow peaks", "Dunes", "Mirror lake", "Islands", "Open sea", "Sea of clouds", "Tall grass", "Misty wood", "Old town" };

        /// <summary>A finished picture of 1920 x 1080, or null when it is not one of these.</summary>
        /// <param name="sun">Left, Above or Right: where the light of the theme comes from.</param>
        public static BitmapSource Make(string what, int s, Color sky, Color ground, Color light, string sun)
        {
            if (!Names.Contains(what)) return null; LaView v = new LaView { S = Good(what, s), Sky = La3.Of(sky), Ground = La3.Of(ground), Sun = La3.Of(light), Side = sun == "Left" ? -1 : sun == "Right" ? 1 : .25f };
            switch (what)
            {
                case "Valley": Valley(v); break;
                case "Snow peaks": Snow(v); break;
                case "Dunes": Dunes(v); break;

                case "Mirror lake": Lake(v); break;
                case "Islands": Islands(v); break;
                case "Open sea": OpenSea(v); break;
                case "Sea of clouds": Clouds(v); break;
                case "Tall grass": Grass(v); break;
                case "Misty wood": Wood(v); break;
                case "Old town": Town(v); break;
            }
            return v.Finish();
        }

        /// <summary>Not every number makes a good picture: the bad ones take the place of a good one with a higher number.</summary>
        static int Good(string what, int s)
        {
            int n = s / 101 - 1; int[] other = what == "Dunes" ? new[] { 0, 1, 2, 3, 18, 10, 17, 7, 16, 14 } : what == "Snow peaks" ? new[] { 0, 11, 2, 3, 4, 5, 12, 7, 8, 9 } : what == "Mirror lake" ? new[] { 0, 1, 2, 3, 15, 5, 6, 7, 8, 12 } : what == "Islands" ? new[] { 0, 16, 13, 3, 4, 5, 17, 7, 8, 9 } : null; return other != null && n >= 0 && n < other.Length ? (other[n] + 1) * 101 : s;
        }

        // ------------------------------------------------------------------ the pictures

        /// <summary>Mountains behind mountains, mist in the valleys, a low sun in the haze, firs close by.</summary>
        static void Valley(LaView v)
        {
            int s = v.S; v.Cy = 1.25f; v.F = 1900; v.Yh = 430; v.Near = .5f; v.Far = 46; v.Slices = 1050; v.Big = 5.2f; v.Loose = .30f; v.SunAt(v.Side * .27f, .105f); v.LightFrom(v.Side * .86f, .34f, .30f); v.Fall = .62f; v.TopAt = .27f; v.OwnTop = true; v.Top = new La3(v.Sky.R * .16f, v.Sky.G * .20f, v.Sky.B * .24f);
            v.High = delegate(float x, float z, float deep)
            {
                float way = .35f + (La.N(z * .11f, 3.3f, s) - .5f) * 5f * La.Step(2, 12, z), off = Math.Abs(x - way); float tall = La.Step(.2f, 6.5f, off + z * .035f);
                float h = La.Worn(x * .19f + 7.7f, z * .19f, s, deep); float y = h * (.75f + 2.1f * tall) * (.9f + z * .02f) + tall * .35f - .2f; float front = La.Step(2.7f, 1.5f, z + x * .25f) * (.70f + .34f * La.Step(.1f, 1.1f, Math.Abs(x - .15f)) + La.Fbm(x * 1.3f, z * 1.3f, s + 5, Math.Min(6, deep)) * .30f); return Math.Max(y, front) + (front > 0 ? .02f * La.Fbm(x * 9, z * 9, s + 6, Math.Max(0, deep - 3)) : 0);
            };
            La3 low = v.Sky, warm = v.Sun, near = v.Ground;
            v.Air = delegate(ref La3 c, float x, float y, float z)
            {
                float far = z * .034f, thick = v.Fog(y, z, .10f, 2.3f); float bank = La.Fbm(x * .55f, z * .4f + y * 1.4f, s + 9, 3) * .55f; float pool = La.Step(.80f, .10f, y - bank) * La.Step(2.4f, 6, z);
                float a = 1 - (1 - La.Haze(far)) * (1 - La.Haze(thick)) * (1 - pool * .78f); La3 air = v.AirAt(x / z, (y - v.Cy) / z); c = La3.Mix(c, air, a);
            };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz)
            {
                float lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz); if (lit > 0) lit *= v.Shadow(x, y, z, .26f, 10); float wood = La.Fbm(x * 6, z * 6, s + 3, 3); float rock = La.Step(.78f, .56f, ny + wood * .25f);
                La3 own = La3.Mix(near * (1 + wood * .7f), La3.Mix(near, new La3(.23f, .20f, .17f), .55f), rock); La3 c = own * (low * (.30f + .35f * ny) + warm * (lit * 2.4f)); v.Air(ref c, x, y, z); return c;
            };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float q = dy + .05f, cloud = La.Step(-.02f, .26f, La.Fbm(dx * 3.2f + 5, q * 11 + La.Fbm(dx * 5, q * 9, s + 60, 3) * .8f, s + 40, 5)) * La.Step(.0f, .10f, dy) * La.Step(.34f, .12f, dy); La3 lightUp = La3.Mix(low * 1.12f, warm * 1.1f, v.Near2Sun(dx, dy, 5)); return La3.Mix(c, lightUp, cloud * .42f); };
            v.Render(); v.Firs(4400, .62f, 8f, .052f, delegate(float x, float y, float z) { return La.N(x * 2.2f, z * 2.2f, s + 21) + (z < 2.7f ? .12f : 0) > .50f && y < 1.3f; }, near * .16f, (near + warm * .35f) * .55f); v.Shafts(.42f); v.Bloom(.22f);
        }

        /// <summary>Snow and rock at first light: the tops already in the sun, the valleys still blue.</summary>
        static void Snow(LaView v)
        {
            int s = v.S; v.Cy = 1.5f; v.F = 2100; v.Yh = 640; v.Near = 1.6f; v.Far = 28; v.Slices = 1200; v.Big = 2.7f; v.Loose = .30f; v.SunAt(v.Side * .75f, .20f); v.LightFrom(v.Side * .90f, .26f, -.10f);
            Func<float, float, float, float, float> peak = delegate(float x, float z, float wide, float turn) { float c = .8f - turn * .2f, q = .6f + turn * .1f, u = Math.Abs(x * c + z * q), w = Math.Abs(z * c - x * q), d = (Math.Max(u, w) * .62f + (u + w) * .38f) / wide; if (d >= 1) return 0; d = 1 - d; return d * (.55f + .45f * d); }; v.High = delegate(float x, float z, float deep) { float bx = x + (La.N(x * .6f, z * .6f, s + 90) - .5f) * 2.2f + (La.N(x * 1.9f, z * 1.9f, s + 92) - .5f) * .6f, bz = z + (La.N(x * .6f, z * .6f, s + 91) - .5f) * 2.2f, a = peak(bx - 2.5f, bz - 14, 5.6f, .6f) * 4.3f, b = peak(bx + 1.7f, bz - 18, 5.6f, 2.2f) * 3.9f, c = peak(bx - 7.6f, bz - 20, 7f, 3.4f) * 4.6f, d = peak(bx + 7.6f, bz - 21, 6.6f, 1f) * 4.3f, e = Math.Max(Math.Max(a, b), Math.Max(c, d)); float h = La.Worn(x * .36f + 3.1f, z * .36f + 1.7f, s, Math.Min(9, deep)); return e * (.80f + .30f * h) + h * (.35f + .75f * La.Step(5, 12, z)) - .1f; };
            La3 cold = v.Sky, warm = v.Sun, rockC = v.Ground;
            v.Air = delegate(ref La3 c, float x, float y, float z) { float a = 1 - (1 - La.Haze(z * .020f)) * (1 - La.Haze(v.Fog(y, z, .085f, 1.6f))); float bank = La.Step(.85f, .0f, y - La.Fbm(x * .5f, z * .35f + y, s + 9, 4) * 1.1f) * La.Step(3, 8, z); a = 1 - (1 - a) * (1 - bank * .75f); c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), a); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz)
            {
                float lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz); if (lit > 0) lit *= v.Shadow(x, y, z, .30f, 14); float g = La.Fbm(x * 7, z * 7 + y * 9, s + 3, 4), snow = La.Step(.50f, .66f, ny + g * .22f);
                La3 own = La3.Mix(rockC * (1 + g), new La3(.86f, .89f, .95f), snow); La3 c = own * (cold * (.34f + .30f * ny) + warm * (lit * 1.9f)); v.Air(ref c, x, y, z); return c;
            };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float veil = La.Step(.0f, .3f, La.Fbm(dx * 2.2f + dy * 3, dy * 9, s + 40, 5)) * La.Step(.05f, .2f, dy); return La3.Mix(c, La3.Mix(cold, warm, .55f) * 1.15f, veil * .28f); };
            v.Render(); v.Bloom(.14f);
        }

        /// <summary>Sand to the horizon: sharp crests, wind lines, long shadows.</summary>
        static void Dunes(LaView v)
        {
            int s = v.S; v.Cy = 62; v.F = 1750; v.Yh = 330; v.Near = 22; v.Far = 5200; v.Slices = 1300; v.Big = 400; v.SunAt(v.Side * .52f, .20f); v.LightFrom((v.Side < 0 ? -1 : 1) * .90f, .24f, .22f);
            float side = v.Side < 0 ? -1 : 1;
            Func<float, float, float, float, int, float> row = delegate(float x, float z, float length, float bend, int k)
            {
                float w = (La.N(x / length * .55f, z / length * .42f, s + k) - .5f) * bend + (La.N(x / length * 1.7f, z / length * 1.3f, s + k + 1) - .5f) * bend * .22f; float u = (x * .80f + z * .60f) / length + w, c = (float)Math.Floor(u), t = u - c; // up slowly with the wind, down steeply
                float q = (t - .68f) / .32f, soft = Math.Min(.5f, z * .0105f / length / .32f); if (q > 0) q = q < soft ? q * q / (2 * soft) * (1 - soft * .5f) / (1 - soft * .5f) : q - soft * .5f * (1 - q) / (1 - soft); float p = t < .68f ? La.Step(-.12f, 1.0f, t / .68f) : 1 - La.Step(-.75f, 1.0f, q); float at0 = La.Step(-.12f, 1, 0), at1 = 1 - La.Step(-.75f, 1, 0); if (t >= .68f) p = p / at1; else p = (p - at0) / (1 - at0); return p;
            };
            v.High = delegate(float x, float z, float deep) { x *= side; float tall = La.N(x / 520, z / 430, s + 5), a = row(x, z, 330, 1.7f, 11), b = row(x + 90, z + 40, 92, 1.4f, 31); return a * (16 + 62 * tall) + b * 7f * (1 - a * .75f) * La.Step(.15f, .5f, La.N(x / 260, z / 260, s + 8)) + (La.N(x / 900, z / 900, s + 2) - .5f) * 34; };
            La3 sky = v.Sky, sand = v.Ground, warm = v.Sun;
            v.Air = delegate(ref La3 c, float x, float y, float z) { c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), La.Haze(z * .00036f + v.Fog(y, z, .00030f, .022f))); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz)
            {
                float fine = La.Step(420, 60, z); if (fine > 0) { float w = La.N(x * .05f, z * .05f, s + 71) * 5 + La.N(x * .3f, z * .3f, s + 72) * .7f, q = (float)Math.Cos((x * side * .75f + z * .66f) * 3.3f + w * 2.2f) * .055f * fine * La.Step(.70f, .95f, ny) * (.35f + La.N(x * .03f, z * .03f, s + 75)); nx += q * side; nz += q * .6f; }
                float lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz), sh = lit > 0 ? v.Shadow(x, y, z, 5f, 16) : 0; lit *= sh; float grain = La.Fbm(x * .02f, z * .02f, s + 80, 3) * .22f; La3 c = sand * (1 + grain) * (sky * (.24f + .20f * ny) + warm * (lit * 1.9f)); v.Air(ref c, x, y, z); return c;
            };
            v.Dome = delegate(float dx, float dy) { return v.AirAt(dx, dy); };
            v.Render(); v.Bloom(.16f);
        }

        /// <summary>A lake without wind; mountains and woods stand in it upside down.</summary>
        static void Lake(LaView v)
        {
            int s = v.S; v.Wet = new float[LaView.W * LaView.H]; v.Cy = .032f; v.F = 1500; v.Yh = 560; v.Near = .055f; v.Far = 22; v.Slices = 1400; v.Big = 2.4f; v.Loose = .35f; v.SunAt(v.Side * .55f, .30f); v.LightFrom(v.Side * .80f, .42f, -.12f);
            v.High = delegate(float x, float z, float deep)
            {
                float shore = 3.6f + (La.N(x * .45f, 2.5f, s) - .5f) * 2.4f + (La.N(x * 1.7f, 4.5f, s + 1) - .5f) * .5f, near = .24f + (La.N(x * 3.2f, 8.5f, s + 2) - .5f) * .16f + Math.Max(0, x + .05f) * 3; float back = La.Step(0, 7, z - shore), rise = z - shore; if (rise < -.02f) { return Math.Max(-.01f, 0); }
                float side = La.Step(.2f, 3.6f, Math.Abs(x - .25f) / (.4f + z * .16f)); float h = La.Worn(x * .30f + 2.2f, z * .30f + 5.1f, s, Math.Min(9, deep)); return Math.Max(0, Math.Min(rise * .35f, .02f + h * .25f) + h * back * (1.1f + 3.0f * side));
            };
            La3 sky = v.Sky, near2 = v.Ground, warm = v.Sun;
            v.Air = delegate(ref La3 c, float x, float y, float z) { float bank = La.Step(.42f, .02f, y - La.Fbm(x * .8f, z * .5f + y * 2, s + 9, 4) * .35f) * La.Step(3.4f, 8, z); float a = 1 - (1 - La.Haze(z * .045f + v.Fog(y, z, .05f, 1.5f))) * (1 - bank * .7f); c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), a); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz)
            {
                if (y <= .004f) { La3 edge = near2 * (sky * .55f + warm * .45f); v.Air(ref edge, x, y, z); return edge; } float lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz); if (lit > 0) lit *= v.Shadow(x, y, z, .12f, 14); float g = La.Fbm(x * 7, z * 7 + y * 9, s + 3, 4), rock = La.Step(.74f, .56f, ny + g * .25f - La.Step(1.0f, 2.2f, y) * .3f), snow = La.Step(1.75f, 2.2f, y + g * .8f) * La.Step(.45f, .65f, ny + g * .3f);
                La3 own = La3.Mix(near2 * (1 + g * .9f), new La3(.20f, .19f, .19f) * (1 + g), rock); own = La3.Mix(own, new La3(.8f, .83f, .9f), snow); La3 c = own * (sky * (.32f + .3f * ny) + warm * (lit * 2.0f)); v.Air(ref c, x, y, z); return c;
            };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float cloud = La.Step(.0f, .30f, La.Fbm(dx * 2.4f + La.Fbm(dx * 4, dy * 9, s + 60, 3), dy * 8, s + 40, 5)) * La.Step(.04f, .16f, dy); return La3.Mix(c, La3.Mix(sky, warm, .35f) * 1.2f, cloud * .5f); };
            v.Render(); v.Firs(5200, 2.4f, 9f, .075f, delegate(float x, float y, float z) { return y > .006f && y < .75f && La.N(x * 1.6f, z * 1.6f, s + 21) > .34f; }, near2 * .22f, (near2 + warm * .25f) * .55f); v.Mirror(near2 * .16f + sky * .05f, 1.05f); v.Bloom(.12f);
        }

        /// <summary>Steep islands, one behind the other in the morning haze of a quiet sea.</summary>
        static void Islands(LaView v)
        {
            int s = v.S; v.Cy = .070f; v.F = 1550; v.Yh = 470; v.Near = .16f; v.Far = 26; v.Slices = 1500; v.Big = 1.8f; v.Loose = .2f; v.SunAt(-v.Side * .10f, .20f); v.LightFrom(-v.Side * .62f, .50f, .16f); float side = v.Side < 0 ? -1 : 1;
            La3 sky = v.Sky, green = v.Ground, warm = v.Sun;
            v.High = delegate(float x, float z, float deep)
            {
                if (z < 1.5f) return 0; float right = La.Step(-.06f, .34f, x * side / z - .02f), e = La.N(x * .62f + 1.3f, z * .40f, s + 3) * .75f + La.N(x * 1.7f, z * 1.1f, s + 4) * .25f, far = La.Step(5, 13, z); e = La.Step(.40f, .92f, e + right * .26f * (1 - far * .6f) - .10f * (1 - right) * (1 - far)) * La.Step(1.5f, 2.3f, z); if (e <= 0) return 0;
                return Math.Max(0, e * (.22f + 1.5f * La.Worn(x * .85f + 2.7f, z * .85f, s, Math.Min(9, deep))) * (.80f + far * 1.1f) - .055f);
            };
            v.Air = delegate(ref La3 c, float x, float y, float z) { float bank = La.Step(.20f, .0f, y - La.Fbm(x * 1.1f, z * .5f + y * 3, s + 9, 3) * .16f) * La.Step(2.6f, 6, z) * .55f; c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), 1 - (1 - La.Haze(z * .085f + v.Fog(y, z, .06f, 5f))) * (1 - bank)); };
            La3 deep2 = La3.Mix(new La3(.010f, .040f, .055f), sky * .22f, .5f); v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz)
            {
                if (y <= 0) { La3 w = v.Water(x, z, .022f, .075f, deep2, v.AirAt); v.Air(ref w, x, y, z); return w; }
                float lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz); if (lit > 0) lit *= v.Shadow(x, y, z, .04f, 12); float g = La.Fbm(x * 22, z * 22 + y * 9, s + 3, 5), rock = Math.Max(La.Step(.74f, .55f, ny + g * .28f), La.Step(.028f, .012f, y + g * .012f));
                La3 own = La3.Mix(green * (.9f + g * 1.3f), new La3(.23f, .205f, .18f) * (1 + g * 1.2f), rock); La3 k = own * (sky * (.30f + .3f * ny) + warm * (lit * 1.8f)); v.Air(ref k, x, y, z); return k;
            };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float cloud = La.Step(.02f, .30f, La.Fbm(dx * 1.8f + La.Fbm(dx * 3, dy * 8, s + 60, 3) * .8f, dy * 7, s + 40, 5)) * La.Step(.05f, .16f, dy); return La3.Mix(c, La3.Mix(sky, warm, .4f) * 1.2f, cloud * .5f); };
            v.Render(); v.Bloom(.12f);
        }
        /// <summary>The sea when the sun goes down, with its path of light.</summary>
        static void OpenSea(LaView v)
        {
            int s = v.S; v.Cy = 5; v.F = 1500; v.Yh = 560; v.Near = 13; v.Far = 9000; v.Slices = 1300; v.Big = 900; v.SunAt(v.Side * .30f, .045f); v.LightFrom(v.Side * .5f, .1f, .8f); La3 sky = v.Sky, land = v.Ground, warm = v.Sun; float side = v.Side < 0 ? -1 : 1;
            v.High = delegate(float x, float z, float deep) { if (z < 2600) return 0; float c = x * side - 1500 - (z - 2600) * .22f + (La.N(z / 900, 1.5f, s) - .5f) * 700, d = -x * side - 2900 + (La.N(z / 1100, 3.5f, s) - .5f) * 900; float h = La.Fbm(x / 700, z / 700, s + 3, Math.Min(8, deep)); float up = Math.Max(La.Step(0, 900, c) * 250, z > 5600 ? La.Step(0, 2200, d) * 330 : 0); return Math.Max(0, up * (.75f + h * 1.3f) - 8); };
            v.Air = delegate(ref La3 c, float x, float y, float z) { c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), La.Haze(z * .00011f + v.Fog(y, z, .00012f, .02f))); };
            Func<float, float, La3> dome = delegate(float dx, float dy)
            {
                La3 c = v.AirAt(dx, dy); float q = 1 / (dy + .09f), u = dx * q, n = La.Fbm(u * .75f + La.Fbm(u * 1.3f, q * 1.5f, s + 60, 3) * .7f, q * 1.15f, s + 40, 6), cloud = La.Step(-.03f, .24f, n) * La.Step(.012f, .09f, dy) * La.Step(.62f, .26f, dy), thick = La.Step(.05f, .34f, n);
                float near = v.Near2Sun(dx, dy, 2.6f); La3 edge = La3.Mix(sky * .95f, warm * 1.25f, near), body = La3.Mix(sky * .30f, land * .5f + warm * .16f, near * .7f); return La3.Mix(c, La3.Mix(edge, body, thick * .85f), cloud * .78f);
            };
            v.Dome = dome; La3 deep2 = La3.Mix(land * .22f, sky * .05f, .5f);
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz) { if (y <= 0) { La3 w = v.Water(x, z, 7f, .085f, deep2, dome); v.Air(ref w, x, y, z); return w; } La3 c = land * .35f * (sky * (.5f + .3f * ny)); v.Air(ref c, x, y, z); return c; };
            v.Render(); v.Bloom(.20f);
        }

        /// <summary>Above the clouds; the highest mountains look out.</summary>
        static void Clouds(LaView v)
        {
            int s = v.S; v.Cy = 1.25f; v.F = 1500; v.Yh = 380; v.Near = 1.2f; v.Far = 42; v.Slices = 1100; v.Big = 2.6f; v.SunAt(v.Side * .40f, .10f); v.LightFrom(v.Side * .84f, .30f, .30f); La3 sky = v.Sky, rock = v.Ground, warm = v.Sun; float side = v.Side < 0 ? -1 : 1;
            v.High = delegate(float x, float z, float deep) { float e = La.Step(.50f, .80f, La.N(x * .17f + 3.5f, z * .15f, s + 60)) * La.Step(5, 9, z); if (e <= 0) return -.3f; return e * (.30f + 1.75f * La.Worn(x * .36f, z * .36f, s, Math.Min(9, deep))) * 1.35f; };
            v.Air = delegate(ref La3 c, float x, float y, float z) { c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), La.Haze(z * .034f + v.Fog(y, z, .05f, 2.6f))); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz) { if (y < -.1f) return sky * .5f; float g = La.Fbm(x * 8, z * 8, s + 3, 4), lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz), snow = La.Step(.62f, .78f, ny + g * .3f) * La.Step(.5f, 1.0f, y); if (lit > 0) lit *= v.Shadow(x, y, z, .06f, 12); La3 c = La3.Mix(rock * (1 + g), new La3(.8f, .82f, .88f), snow * .8f) * (sky * (.28f + .25f * ny) + warm * (lit * 2.1f)); v.Air(ref c, x, y, z); return c; };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float veil = La.Step(.0f, .30f, La.Fbm(dx * 1.8f + dy * 3, dy * 10, s + 40, 5)) * La.Step(.08f, .2f, dy); return La3.Mix(c, La3.Mix(sky, warm, .5f) * 1.2f, veil * .35f); };
            v.Render(); v.Puffs(delegate(float x, float z) { float a = La.N(x * .30f, z * .24f, s + 70), b = La.N(x * .9f, z * .8f, s + 71); return -.05f + a * a * .78f + b * .20f; }, .95f); v.Bloom(.16f);
        }
        /// <summary>Tall grass in the wind, low sun behind it, hills and trees far off.</summary>
        static void Grass(LaView v)
        {
            int s = v.S; v.Cy = 2.5f; v.F = 1500; v.Yh = 400; v.Near = 3.2f; v.Far = 6000; v.Slices = 1200; v.Big = 500; v.SunAt(v.Side * .33f, .13f); v.LightFrom(v.Side * .72f, .34f, .42f); La3 sky = v.Sky, green = v.Ground, warm = v.Sun; float side = v.Side < 0 ? -1 : 1;
            Func<float, float, float> field = delegate(float x, float z) { return (La.N(x / 30, z / 24, s + 1) - .5f) * 1.8f * La.Step(5, 40, z) - 13 * La.Step(16, 130, z) + (La.N(x / 190, z / 170, s + 2) - .30f) * 34 * La.Step(90, 420, z); };
            v.High = delegate(float x, float z, float deep) { float h = field(x, z); if (z > 700) h += La.Step(700, 3800, z) * (La.Worn(x / 1500 + 3.3f, z / 1500, s, Math.Min(7, deep)) * 520 - 20); return h; };
            v.Air = delegate(ref La3 c, float x, float y, float z) { c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), La.Haze(z * .00060f + v.Fog(y, z, .0011f, .03f))); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz)
            {
                float lit = Math.Max(0, nx * v.Lx + ny * v.Ly + nz * v.Lz), fz = Math.Max(.05f, z * z / (v.F * v.Cy)), a = La.N(x / z * v.F * .30f, z / fz * .9f, s + 9) - .5f, wave = La.N(x / 14 + z / 40, z / 22, s + 12), far = La.Step(900, 2200, z); if (lit > 0 && z > 60) lit *= v.Shadow(x, y, z, 6, 10); La3 own = La3.Mix(green, green * .6f + warm * .12f, wave * .7f) * (1 + a * .9f * (1 - far)); own = La3.Mix(own, green * .5f, far);
                La3 c = own * (sky * .34f + warm * (.12f + lit * 1.9f)) * (.35f + .65f * La.Step(4, 30, z)); v.Air(ref c, x, y, z); return c;
            };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float cloud = La.Step(.0f, .30f, La.Fbm(dx * 1.9f + La.Fbm(dx * 3, dy * 8, s + 60, 3) * .8f, dy * 8, s + 40, 5)) * La.Step(.05f, .16f, dy); return La3.Mix(c, La3.Mix(sky, warm, .5f) * 1.2f, cloud * .5f); };
            v.Render(); v.Firs(1500, 150, 900, 14, delegate(float x, float y, float z) { return La.N(x / 55, z / 55, s + 21) > .60f; }, green * .14f, (green + warm * .4f) * .35f);
            const int n = 30000; LaView.Stroke[] all = new LaView.Stroke[n * 2]; Parallel.For(0, n, delegate(int i)
            {
                float t = i / (float)n, z = 3.4f + 34 * (float)Math.Pow(1 - t, 1.9), x = ((float)Scene.Hash(i, 2, s) * 2 - 1) * z * .70f, gust = La.N(x * .30f + z * .12f, z * .20f, s + 90), r = (float)Scene.Hash(i, 3, s), q = (float)Scene.Hash(i, 4, s), w = (float)Scene.Hash(i, 5, s), clump = La.N(x * .9f, z * .7f, s + 91), tall = (.55f + .60f * r) * (.55f + .75f * clump), y = field(x, z), k = v.F / z;
                float lean = tall * (-.10f + gust * .62f + (q - .5f) * .62f) * side, px = LaView.W / 2 + x * k, py = v.Yh - (y - v.Cy) * k, glow = v.Near2Sun(x / z, -.06f, 2.4f), shine = w * (.35f + .9f * La.N(x * .4f + 7, z * .25f, s + 92)); La3 own = La3.Mix(green, La3.Mix(green, new La3(.55f, .40f, .20f), .55f), q), root = own * (sky * .10f + warm * .03f), tip = own * (sky * .34f + warm * (.25f + 2.2f * glow * shine + .5f * shine)); v.Air(ref root, x, y, z); v.Air(ref tip, x, y + tall, z);
                float tx = px + lean * k, ty = py - tall * k * .95f; all[i * 2] = new LaView.Stroke { X0 = px, Y0 = py, X1 = px + lean * k * .12f, Y1 = py - tall * k * .66f, X2 = tx, Y2 = ty, Thick = Math.Max(.6f, .010f * k), End = .35f, A = root, B = tip, Z = z };
                if (r > .60f) { float l = tall * k * (.13f + .08f * q); La3 ear = La3.Mix(tip, warm * (.30f + .9f * glow), .35f); all[i * 2 + 1] = new LaView.Stroke { X0 = tx - lean * k * .10f, Y0 = ty + l * .3f, X1 = tx + lean * k * .10f, Y1 = ty - l * .5f, X2 = tx + lean * k * .34f + side * l * .25f, Y2 = ty - l * .5f, Thick = Math.Max(.8f, .020f * k), End = .5f, A = tip * .8f, B = ear, Z = z }; }
            });
            v.Paint(all); v.Bloom(.18f);
        }
        /// <summary>Tall trunks in the fog, light that falls between them.</summary>
        static void Wood(LaView v)
        {
            int s = v.S; v.Cy = 1.9f; v.F = 1500; v.Yh = 690; v.Near = 4.2f; v.Far = 130; v.Slices = 1000; v.Big = 6; v.SunAt(v.Side * .26f, .42f); v.LightFrom(v.Side * .5f, .7f, .5f); v.GlowSize = 1.25f; La3 sky = v.Sky, moss = v.Ground, warm = v.Sun; float side = v.Side < 0 ? -1 : 1;
            v.High = delegate(float x, float z, float deep) { return (La.N(x / 11, z / 9, s + 1) - .5f) * 1.5f + La.Fbm(x / 2.2f, z / 2.2f, s + 2, Math.Min(7, deep)) * .42f + La.Step(2, 14, Math.Abs(x - 1.5f)) * .7f; };
            v.Air = delegate(ref La3 c, float x, float y, float z) { La3 a = v.AirAt(x / z, (y - v.Cy) / z); c = La3.Mix(c, a, La.Haze(Math.Max(0, z - 3) * .026f + v.Fog(y, z, .012f, .35f))); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz) { float g = La.Fbm(x * 5, z * 5, s + 3, 5), patch = La.Step(.50f, .78f, La.N(x * .28f - z * .1f, z * .16f, s + 4)); La3 c = La3.Mix(moss, new La3(.12f, .075f, .04f), La.Step(-.05f, .2f, La.Fbm(x * .7f, z * .7f, s + 5, 3))) * (1 + g * 1.5f) * (sky * (.22f + .2f * ny) + warm * (patch * .85f * Math.Max(0, ny + nx * side * .7f))); v.Air(ref c, x, y, z); return c; };
            v.Dome = v.AirAt; v.Render(); List<LaView.Stroke> all = new List<LaView.Stroke>(); const int n = 210; Random r = new Random(s);
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), z = 8 + 100 * (float)Math.Pow(1 - t, 1.7), x = ((float)r.NextDouble() * 2 - 1) * z * .72f; if (z < 16 && x * side > -z * .22f && x * side < z * .42f) continue; float k = v.F / z, foot = v.High(x, z, 5) - .15f, fat = (.24f + .24f * (float)r.NextDouble()), tall = 26, lean = ((float)r.NextDouble() - .5f) * 1.3f, px = LaView.W / 2 + x * k, py = v.Yh - (foot - v.Cy) * k; int cuts = Math.Max(3, Math.Min(26, (int)(fat * k / 2.2f)));
                float seed = i * 3.7f; for (int j = 0; j < cuts; j++) // the bark: strokes beside each other, light on the side of the sun
                {
                    float u = (j + .5f) / cuts * 2 - 1, round = (float)Math.Sqrt(1 - u * u * .96f), bark = .55f + .9f * La.N(seed + u * 9, i, s + 6), w = fat * k / cuts * 1.5f, off = u * fat * k * .5f; float lit = Math.Max(0, u * side * .85f + round * .1f); La3 own = La3.Mix(new La3(.085f, .06f, .045f), moss, .25f) * bark, a = own * (sky * (.25f + .2f * round) + warm * (lit * lit * 1.1f)), b = a; v.Air(ref a, x, .5f, z); v.Air(ref b, x, 16, z);
                    float flare = 1 + .5f * Math.Abs(u); all.Add(new LaView.Stroke { X0 = px + off * flare, Y0 = py + 2, X1 = px + off * .92f + lean * k * .3f, Y1 = py - tall * k * .4f, X2 = px + off * .55f + lean * k, Y2 = py - tall * k, Thick = w * 1.25f, End = w * .7f, Z = z, Solid = true, A = a, B = b });
                }
                if (z < 34) for (int j = 0; j < 420; j++) // cracks in the bark
                {
                    float u = (float)r.NextDouble() * 1.9f - .95f, h = (float)r.NextDouble() * Math.Min(tall, v.Yh / k + 3), l = (.10f + .35f * (float)r.NextDouble()), at = h / tall, round = (float)Math.Sqrt(1 - u * u), ax = px + u * fat * k * .5f * (1 - .35f * at) + lean * k * at, ay = py - h * k; bool bright = r.NextDouble() < .42; float lit = Math.Max(0, u * side * .85f + round * .1f); La3 own = La3.Mix(new La3(.085f, .06f, .045f), moss, .35f) * (bright ? 1.7f : .30f), a = own * (sky * (.25f + .2f * round) + warm * (lit * lit * 1.3f)); v.Air(ref a, x, .5f + h * .6f, z);
                    all.Add(new LaView.Stroke { X0 = ax, Y0 = ay, X1 = ax + ((float)r.NextDouble() - .5f) * .05f * k, Y1 = ay - l * k * .5f, X2 = ax + ((float)r.NextDouble() - .5f) * .04f * k, Y2 = ay - l * k, Thick = (.008f + .014f * (float)r.NextDouble()) * k * round, End = .3f, Z = z, A = a, B = a });
                }
                int arms = z < 60 ? 26 : 12; for (int j = 0; j < arms; j++) // branches that hang, with their needles
                {
                    float h = 4.5f + (float)r.NextDouble() * 19, way = r.NextDouble() < .5 ? -1 : 1, len = (1.2f + 2.6f * (float)r.NextDouble()) * La.Step(26, 12, h) + .5f, ax = px + lean * k * h / tall, ay = py - h * k, ex = ax + way * len * k, ey = ay + len * k * (.25f + .3f * (float)r.NextDouble()); if (ey < -60 || ex < -80 || ex > 2000) continue; La3 c = La3.Mix(moss * .5f, new La3(.03f, .035f, .03f), .5f) * (sky * .3f + warm * (way * side > 0 ? .22f : .05f)); v.Air(ref c, x, h, z);
                    all.Add(new LaView.Stroke { X0 = ax, Y0 = ay, X1 = (ax + ex) / 2, Y1 = ay, X2 = ex, Y2 = ey, Thick = .05f * k, End = .012f * k, Z = z, A = c, B = c }); int fine = h > 7 ? Math.Min(34, (int)(len * k / 4)) : 0; for (int m = 0; m < fine; m++) { float q = (m + (float)r.NextDouble()) / fine, bx = ax + (ex - ax) * q, by = ay + (ey - ay) * q * q, d = (.18f + .42f * (float)r.NextDouble()) * k; all.Add(new LaView.Stroke { X0 = bx, Y0 = by, X1 = bx + way * d * .3f, Y1 = by + d * .4f, X2 = bx + way * d * .4f, Y2 = by + d, Thick = .045f * k, End = .3f, Z = z, A = c, B = c }); }
                }
            }
            v.Paint(all.ToArray()); LaView.Stroke[] low = new LaView.Stroke[26000]; Parallel.For(0, low.Length, delegate(int i) // ferns and small grass
            {
                float t = i / (float)low.Length, z = 5 + 40 * (float)Math.Pow(1 - t, 1.6), x = ((float)Scene.Hash(i, 2, s) * 2 - 1) * z * .68f, k = v.F / z, q = (float)Scene.Hash(i, 3, s), w = (float)Scene.Hash(i, 4, s) - .5f; if (La.N(x * .5f, z * .4f, s + 31) < .30f + .3f * q) return; float y = v.High(x, z, 6), tall = .10f + .26f * q * La.N(x * .8f, z * .6f, s + 32) * 1.6f, patch = La.Step(.45f, .75f, La.N(x * .28f - z * .1f, z * .16f, s + 4)), px = LaView.W / 2 + x * k, py = v.Yh - (y - v.Cy) * k; La3 a = moss * (sky * .10f), b = moss * (.7f + .8f * q) * (sky * .38f + warm * (.05f + .85f * patch)); v.Air(ref a, x, y, z); v.Air(ref b, x, y, z);
                low[i] = new LaView.Stroke { X0 = px, Y0 = py, X1 = px + w * tall * k * .3f, Y1 = py - tall * k, X2 = px + w * tall * k * 1.8f, Y2 = py - tall * k * (.75f + .2f * q), Thick = Math.Max(.6f, .012f * k), End = .4f, Z = z, A = a, B = b };
            });
            v.Paint(low); v.Rays(.9f, .24f); v.Bloom(.16f);
        }

        /// <summary>A small old town on a slope by the water, after sunset: warm windows, some of them again in the bay.</summary>
        static void Town(LaView v)
        {
            int s = v.S; float side = v.Side < 0 ? -1 : 1; v.Wet = new float[LaView.W * LaView.H]; v.Cy = .075f; v.F = 1900; v.Yh = 440; v.Near = .20f; v.Far = 30; v.Slices = 1500; v.Big = 1.6f; v.Loose = .12f; v.SunAt(-side * .20f, .015f); v.LightFrom(-side * .55f, .45f, .35f); v.Bare = 0; v.Warm = .34f; v.GlowSize = .8f; v.Fall = .45f; v.Punch = .42f; v.Held = .06f;
            La3 sky = v.Sky, land = v.Ground, warm = v.Sun; v.OwnTop = true; v.TopAt = .34f; v.Top = new La3(sky.R * .16f, sky.G * .20f, sky.B * .30f);
            Func<float, float> shore = delegate(float x) { x *= side; return 1.12f + (La.N(x * 2.4f, 1.5f, s) - .5f) * .22f + (La.N(x * 9f, 4.5f, s) - .5f) * .03f; }; Func<float, float, float> point = delegate(float x, float z) { return (x * side + .17f + (La.N(z * 1.6f, 6.5f, s + 1) - .5f) * .26f + (La.N(z * 6f, 6.5f, s + 1) - .5f) * .05f) * .75f; }; Func<float, float, float> inland = delegate(float x, float z) { float a = z - shore(x), b = point(x, z); return Math.Max(Math.Min(a, b), z - 6.4f - La.N(x * .6f, 3.5f, s + 1) * 1.6f); };
            v.High = delegate(float x, float z, float deep)
            {
                float d = inland(x, z); if (d <= 0) return 0; float up = La.Step(-.35f, .75f, x * side + (La.N(z * 1.1f, 2.5f, s + 2) - .5f) * .4f), h = .006f * La.Step(0, .012f, d) * (z > 5 ? 1 : La.Step(-.01f, .11f, point(x, z))) + d * .20f * La.Step(0, .4f, d) * La.Step(2.4f, .5f, d) + La.Step(.05f, 1.5f, d) * (.10f + .25f * up); if (d > .1f) h += La.Fbm(x * 2.6f, z * 2.6f, s + 5, Math.Min(7, deep)) * .20f * La.Step(.15f, 1.2f, d); if (z > 5) h += La.Step(5, 12, z) * (.1f + 1.7f * La.Worn(x * .30f + 4.4f, z * .30f, s, Math.Min(8, deep))); return Math.Max(.0008f, h);
            };
            Func<float, float, float> dense = delegate(float x, float z) { float d = inland(x, z), a = x * side - .30f; if (d < .012f || z > 2.6f) return 0; return La.Step(.66f, .16f, Math.Abs(a) * .85f + d * .62f + (La.N(x * 5, z * 5, s + 6) - .5f) * .34f); };
            v.Air = delegate(ref La3 c, float x, float y, float z) { c = La3.Mix(c, v.AirAt(x / z, (y - v.Cy) / z), La.Haze(z * .10f + v.Fog(y, z, .10f, 9f))); };
            v.Shade = delegate(float x, float y, float z, float nx, float ny, float nz) { float g = La.Fbm(x * 30, z * 30, s + 3, 5), d = y < .3f && z < 3 ? dense(x, z) : 0; La3 c = land * (.8f + g * 1.1f) * (sky * (.30f + .5f * ny + .35f * Math.Max(0, nx * v.Lx + nz * v.Lz))) + warm * land * (d * .42f); v.Air(ref c, x, y, z); return c; };
            v.Dome = delegate(float dx, float dy) { La3 c = v.AirAt(dx, dy); float n = La.Fbm(dx * 2.2f + La.Fbm(dx * 3, dy * 8, s + 60, 3) * .8f, dy * 9, s + 40, 5), cloud = La.Step(.02f, .30f, n) * La.Step(.02f, .10f, dy); return La3.Mix(c, La3.Mix(sky * .55f, warm * .5f, v.Near2Sun(dx, dy, 3.2f) * .55f), cloud * .45f); };
            v.Render(); v.Firs(2600, 1.1f, 4.2f, .017f, delegate(float x, float y, float z) { return y > .012f && dense(x, z) < .25f + .3f * La.N(x * 40, z * 40, s + 22) && La.N(x * 5f, z * 5f, s + 21) > .46f; }, land * sky * .10f, land * sky * .9f); v.Houses(dense, shore); v.Mirror(land * sky * .35f, 1.5f, .07f); v.Bloom(.55f);
        }
    }

    delegate void LaAir(ref La3 c, float x, float y, float z);
    delegate La3 LaShade(float x, float y, float z, float nx, float ny, float nz);

    /// <summary>A colour in real light: twice the number is twice the light.</summary>
    struct La3
    {
        public float R, G, B; public La3(float r, float g, float b) { R = r; G = g; B = b; }
        public static La3 Of(Color c) { return new La3((float)Math.Pow(c.R / 255.0, 2.2), (float)Math.Pow(c.G / 255.0, 2.2), (float)Math.Pow(c.B / 255.0, 2.2)); }
        public static La3 operator +(La3 a, La3 b) { return new La3(a.R + b.R, a.G + b.G, a.B + b.B); }
        public static La3 operator *(La3 a, La3 b) { return new La3(a.R * b.R, a.G * b.G, a.B * b.B); }
        public static La3 operator *(La3 a, float k) { return new La3(a.R * k, a.G * k, a.B * k); }
        public static La3 Mix(La3 a, La3 b, float t) { return new La3(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t); }
        public float Lum { get { return R * .3f + G * .59f + B * .11f; } }
    }

    /// <summary>Quick noise out of a table, and small sums.</summary>
    static class La
    {
        static readonly float[] tab = Fill(); static float[] Fill() { float[] t = new float[65536]; for (int i = 0; i < t.Length; i++) t[i] = (float)Scene.Hash(i & 255, i >> 8, 4711); return t; }
        public static float Step(float a, float b, float v) { v = (v - a) / (b - a); if (v <= 0) return 0; if (v >= 1) return 1; return v * v * (3 - 2 * v); }
        public static float Haze(float d) { return 1 - (float)Math.Exp(-d); }
        public static float N(float x, float y, int s)
        {
            int a = (int)x, b = (int)y; if (x < a) a--; if (y < b) b--; float u = x - a, v = y - b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); a += s * 37; b += s * 91; int x0 = a & 255, x1 = (a + 1) & 255, y0 = (b & 255) << 8, y1 = ((b + 1) & 255) << 8;
            float p = tab[y0 + x0], q = tab[y0 + x1], r = tab[y1 + x0], t = tab[y1 + x1]; p += (q - p) * u; r += (t - r) * u; return p + (r - p) * v;
        }
        /// <summary>The same in a room: also up and down.</summary>
        public static float N3(float x, float y, float z, int s)
        {
            int a = (int)x, b = (int)z, c = (int)y; if (x < a) a--; if (z < b) b--; if (y < c) c--; float u = x - a, v = z - b, w = y - c; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); a += s * 37 + c * 59; b += s * 91 + c * 83; int x0 = a & 255, x1 = (a + 1) & 255, y0 = (b & 255) << 8, y1 = ((b + 1) & 255) << 8, X0 = (a + 59) & 255, X1 = (a + 60) & 255, Y0 = ((b + 83) & 255) << 8, Y1 = ((b + 84) & 255) << 8;
            float p = tab[y0 + x0], q = tab[y0 + x1], r = tab[y1 + x0], t = tab[y1 + x1]; p += (q - p) * u; r += (t - r) * u; p += (r - p) * v; float P = tab[Y0 + X0], Q = tab[Y0 + X1], R = tab[Y1 + X0], T = tab[Y1 + X1]; P += (Q - P) * u; R += (T - R) * u; P += (R - P) * v; return p + (P - p) * w;
        }
        /// <summary>The same, and how steep it is there.</summary>
        static float Nd(float x, float y, int s, out float dx, out float dy)
        {
            int a = (int)x, b = (int)y; if (x < a) a--; if (y < b) b--; float fu = x - a, fv = y - b, u = fu * fu * fu * (fu * (fu * 6 - 15) + 10), v = fv * fv * fv * (fv * (fv * 6 - 15) + 10), du = 30 * fu * fu * (fu * (fu - 2) + 1), dv = 30 * fv * fv * (fv * (fv - 2) + 1); a += s * 37; b += s * 91; int x0 = a & 255, x1 = (a + 1) & 255, y0 = (b & 255) << 8, y1 = ((b + 1) & 255) << 8;
            float p = tab[y0 + x0], q = tab[y0 + x1], r = tab[y1 + x0], t = tab[y1 + x1], k1 = q - p, k2 = r - p, k3 = p - q - r + t; dx = du * (k1 + k3 * v); dy = dv * (k2 + k3 * u); return p + k1 * u + k2 * v + k3 * u * v;
        }
        /// <summary>Rough at every size, around 0.</summary>
        public static float Fbm(float x, float y, int s, float deep) { float sum = 0, k = .5f; for (int i = 0; i < deep; i++) { sum += (N(x, y, s + i) - .5f) * (deep - i < 1 ? k * (deep - i) : k); float t = x * 1.62f + y * 1.21f + 3.7f; y = y * 1.62f - x * 1.21f + 1.3f; x = t; k *= .5f; } return sum; }
        /// <summary>Mountains worn by water: the steep places stay smooth, the ridges sharp. 0 to about 1.</summary>
        public static float Worn(float x, float y, int s, float deep)
        {
            float sum = 0, k = .5f, gx = 0, gy = 0, dx, dy; for (int i = 0; i < deep; i++) { float n = Nd(x, y, s, out dx, out dy); gx += dx; gy += dy; sum += (deep - i < 1 ? k * (deep - i) : k) * n / (1 + gx * gx + gy * gy); float t = x * 1.6f + y * 1.2f; y = y * 1.6f - x * 1.2f; x = t; k *= .5f; } return sum;
        }
    }

    /// <summary>The camera, the sun, the air, and the picture that is being worked out.</summary>
    class LaView
    {
        public const int W = 1920, H = 1080;
        public int S, Slices; public La3 Sky, Ground, Sun, Top; public bool OwnTop; public float Side, Cy, F, Yh, Near, Far, Big, Gx, Gy, Lx, Ly, Lz, GlowSize = 1, Loose = 1e9f, Warm = 1, Bare = 1, Fall = .38f, TopAt = .42f;
        public Func<float, float, float, float> High; public LaShade Shade; public LaAir Air; public Func<float, float, La3> Dome;
        public float[] Wet; public float[] C = new float[W * H * 3], A = new float[W * H], Z = new float[W * H];

        /// <summary>Where the sun stands in the picture: to the side and up, as steps for one step ahead.</summary>
        public void SunAt(float x, float y) { Gx = x; Gy = y; }
        public void LightFrom(float x, float y, float z) { float l = (float)Math.Sqrt(x * x + y * y + z * z); Lx = x / l; Ly = y / l; Lz = z / l; }

        /// <summary>1 in the sun, 0 far from it.</summary>
        public float Near2Sun(float dx, float dy, float tight) { float x = dx - Gx, y = (dy - Gy) * 1.25f, d = x * x + y * y; return 1 / (1 + d * tight * tight); }
        /// <summary>The colour of the air in that direction: deep above, pale at the horizon, warm round the sun.</summary>
        public La3 AirAt(float dx, float dy)
        {
            La3 top = OwnTop ? Top : new La3(Sky.R * .30f, Sky.G * .40f, Sky.B * .56f); float up = La.Step(-.04f, TopAt, dy); La3 c = La3.Mix(Sky, top, up); float g = Near2Sun(dx, dy, 2.6f / GlowSize), h = Near2Sun(dx, dy, 9f / GlowSize), k = Near2Sun(dx, dy, 42f); c = La3.Mix(c, Sun, g * .60f * Warm) * (1 - Fall + Fall * Near2Sun(dx, dy, 1.1f / GlowSize)); return c + Sun * ((h * h * .42f + k * k * 1.1f) * Bare);
        }
        /// <summary>How much mist lies between here and there, when it gets thinner with the height.</summary>
        public float Fog(float y, float z, float thick, float thin) { float d = (y - Cy) * thin, k = Math.Abs(d) < .001f ? 1 : (1 - (float)Math.Exp(-d)) / d; return thick * (float)Math.Exp(-Cy * thin) * z * Math.Min(60, k); }

        /// <summary>0 when something high stands between here and the sun.</summary>
        public float Shadow(float x, float y, float z, float first, int steps)
        {
            float t = first, free = 1; for (int i = 0; i < steps; i++) { float h = High(x + Lx * t, z + Lz * t, 4.5f), over = y + Ly * t - h + first * .12f; float f = over / (t * .10f); if (f < free) { free = f; if (free <= -1) return 0; } t *= 1.36f; } free = (free + 1) * .5f; return free * free * (3 - 2 * free);
        }

        float Deep(float z) { return Math.Max(2, Math.Min(12, (float)Math.Log(Big * F / z / 1.6f, 1.95))); }

        /// <summary>From the feet to the horizon, column by column; only what is seen gets its light.</summary>
        public void Render()
        {
            int n = Slices; float[] zs = new float[n], deep = new float[n], hs = new float[W * n]; for (int i = 0; i < n; i++) { zs[i] = Near * (float)Math.Pow(Far / Near, i / (n - 1.0)); deep[i] = Deep(zs[i]); }
            Parallel.For(0, W, delegate(int x) { float dx = (x + .5f - W / 2) / F; int o = x * n; float top = H, rough; bool hidden = false; for (int i = 0; i < n; i++) // what lies far behind a ridge is not worked out finely
            {
                float z = zs[i]; if (hidden && deep[i] > 4.5f) { rough = High(dx * z, z, 3.5f); if (Yh - F * (rough + Loose - Cy) / z > top) { hs[o + i] = rough; continue; } }
                hs[o + i] = High(dx * z, z, deep[i]); float y = Yh - F * (hs[o + i] - Cy) / z; hidden = Yh - F * (hs[o + i] + Loose - Cy) / z > top; if (y < top) top = y;
            } });
            Parallel.For(0, W, delegate(int x)
            {
                int o = x * n, l = Math.Max(0, x - 1) * n, r = Math.Min(W - 1, x + 1) * n; float dx = (x + .5f - W / 2) / F, top = H, was = H; La3 cw = new La3(); int have = -9; La3[] fine = new La3[62];
                for (int i = 0; i < n; i++)
                {
                    float z = zs[i], y = Yh - F * (hs[o + i] - Cy) / z; if (i == 0) was = y > H ? y : H + 1; if (y < top)
                    {
                        if (have != i - 1) cw = Lit(hs, zs, Math.Max(0, i - 1), n, o, l, r, dx); La3 c = i == 0 ? cw : Lit(hs, zs, i, n, o, l, r, dx); have = i; int cuts = i == 0 || was - y < 7 ? 0 : (int)Math.Min(60, (Math.Min(top, was) - Math.Max(0, y)) / 2.8f); La3 far = c; float uFrom = 0;
                        if (cuts > 1) { float a0 = Math.Max(0, (was - Math.Min(top, was)) / (was - y)), a1 = Math.Min(1, (was - Math.Max(0, y)) / (was - y)); for (int m = 0; m <= cuts; m++) { float t = a0 + (a1 - a0) * m / cuts; fine[m] = Between(hs, zs, i, t, n, o, l, r, dx); } uFrom = a0; far = fine[cuts]; }
                        float from = Math.Min(top, was), len = Math.Max(.0001f, was - y); int p1 = Math.Min(H - 1, (int)from), p0 = Math.Max(0, (int)Math.Floor(y));
                        for (int p = p1; p >= p0; p--) { float a = Math.Min(p + 1, from) - Math.Max(p, y); if (a <= 0) continue; float u = Math.Max(0, Math.Min(1, (was - (p + .5f)) / len)); if (cuts > 1) { float a0 = uFrom, a1 = Math.Min(1, (was - Math.Max(0, y)) / (was - y)), m = Math.Max(0, Math.Min(cuts - .001f, (u - a0) / Math.Max(.0001f, a1 - a0) * cuts)); int mi = (int)m; cw = fine[mi]; c = fine[mi + 1]; u = m - mi; } int q = p * W + x, q3 = q * 3; C[q3] += (cw.R + (c.R - cw.R) * u) * a; C[q3 + 1] += (cw.G + (c.G - cw.G) * u) * a; C[q3 + 2] += (cw.B + (c.B - cw.B) * u) * a; A[q] += a; if (a > .4f || Z[q] == 0) Z[q] = z; if (Wet != null && hs[o + i] <= 0 && (i == 0 || hs[o + i - 1] <= 0)) Wet[q] += a; }
                        cw = far; top = y; if (top <= 0) break;
                    }
                    was = y;
                }
                for (int p = 0; p < H; p++) { int q = p * W + x; if (A[q] < .999f) { La3 k = Dome(dx, (Yh - p - .5f) / F) * (1 - A[q]); C[q * 3] += k.R; C[q * 3 + 1] += k.G; C[q * 3 + 2] += k.B; if (A[q] < .5f) Z[q] = 1e9f; } }
            });
        }
        void Lean(float[] hs, float[] zs, int i, int n, int o, int l, int r, float dx, out float sx, out float sz) { float z = zs[i]; int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1); sx = (hs[r + i] - hs[l + i]) / (2 * z / F); sz = (hs[o + b] - hs[o + a]) / (zs[b] - zs[a]) - sx * dx; }
        /// <summary>A place on a steep wall between two rows of the ground: so rock has its layers.</summary>
        La3 Between(float[] hs, float[] zs, int i, float t, int n, int o, int l, int r, float dx)
        {
            float ax, az, bx, bz; Lean(hs, zs, i - 1, n, o, l, r, dx, out ax, out az); Lean(hs, zs, i, n, o, l, r, dx, out bx, out bz); ax += (bx - ax) * t; az += (bz - az) * t; float z = zs[i - 1] + (zs[i] - zs[i - 1]) * t, k = 1 / (float)Math.Sqrt(1 + ax * ax + az * az); return Shade(dx * z, hs[o + i - 1] + (hs[o + i] - hs[o + i - 1]) * t, z, -ax * k, k, -az * k);
        }
        La3 Lit(float[] hs, float[] zs, int i, int n, int o, int l, int r, float dx)
        {
            float z = zs[i]; int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1); float sx = (hs[r + i] - hs[l + i]) / (2 * z / F), sz = (hs[o + b] - hs[o + a]) / (zs[b] - zs[a]) - sx * dx; float k = 1 / (float)Math.Sqrt(1 + sx * sx + sz * sz); return Shade(dx * z, hs[o + i], z, -sx * k, k, -sz * k);
        }

        // ------------------------------------------------------------------ water

        /// <summary>Open water with waves: each small slope shows another place of the sky.</summary>
        public La3 Water(float x, float z, float size, float steep, La3 deep, Func<float, float, La3> sky)
        {
            float dx = x / z, dy = -Cy / z, fz = z * z / (F * Cy), fx = z / F, sx = 0, sz = 0, left = 0, l = size, k = steep; for (int i = 0; i < 6; i++)
            {
                float seen = La.Step(.6f, 2.6f, l / fz); if (seen > 0) { float u = x / (l * 2.1f) + z / (l * 7f) + i * 5.3f, w = z / l + i * 3.1f, n = La.N(u, w, S + 100 + i); sz += (La.N(u, w + .22f, S + 100 + i) - n) * 4.5f * k * seen; sx += (La.N(u + .22f, w, S + 100 + i) - n) * 2.2f * k * seen; } left += k * (1 - seen); l *= .52f; k *= .90f;
            }
            left = Math.Min(left, steep * 3) * .62f; sz += (La.N(x / fx * .22f, z / fz * .85f, S + 110) - .5f) * left; sx += (La.N(x / fx * .22f + 9, z / fz * .85f, S + 111) - .5f) * left * .8f;
            float dn = -dx * sx + dy - sz, nn = 1 + sx * sx + sz * sz; if (dn > -.004f) dn = -.004f; float rx = dx + 2 * dn * sx / nn, ry = dy - 2 * dn / nn, rz = 1 + 2 * dn * sz / nn; if (ry < .004f) ry = .004f; if (rz < .2f) rz = .2f;
            float c = 1 + dn / (float)Math.Sqrt((dx * dx + dy * dy + 1) * nn), f = c * c; f = .03f + .97f * f * f * c; float ex = rx / rz, ey = ry / rz; La3 up = sky(ex, ey); float g = Near2Sun(ex, ey, 11); return La3.Mix(deep, up, f) + Sun * (g * g * g * 2.2f * f);
        }
        /// <summary>Quiet water shows the shore upside down.</summary>
        public void Mirror(La3 deep, float restless, float streak = .012f)
        {
            float[] from = (float[])C.Clone(); Parallel.For(0, W, delegate(int x)
            {
                int shore = -1; for (int y = 1; y < H; y++)
                {
                    int q = y * W + x; if (Wet[q] < .5f) { if (Wet[q] > 0) { C[q * 3] = C[q * 3 - W * 3]; C[q * 3 + 1] = C[q * 3 + 1 - W * 3]; C[q * 3 + 2] = C[q * 3 + 2 - W * 3]; } shore = -1; continue; } if (shore < 0) shore = y; bool far = streak > .02f; float down = far ? Math.Max(.5f, y - Yh - 20) : y - shore + .5f, z = Z[q], wx = (x - W / 2) * z / F, fz = z * z / (F * Cy);
                    float n = 0, l = .045f, k = 1; for (int i = 0; i < 4; i++) { n += (La.N(wx / (l * 3.4f), z / l, S + 120 + i) - .5f) * k * La.Step(.7f, 2.4f, l / fz); l *= .5f; k *= .7f; }
                    float axis = shore; if (far) { float zt = Z[Math.Max(0, shore - 2) * W + x]; for (int i = 0; i < 26; i++) { axis = Math.Min(shore, Yh + F * Cy / zt); int yy = Math.Max(0, Math.Min(shore - 1, (int)(2 * axis - y))); float next = Z[yy * W + x]; if (next < zt * 1.05f) break; zt = zt > 30 ? next : Math.Min(next, zt * 1.10f); } } float turned = far ? 2 * axis - y - .5f : shore - down; float push = n * restless * (6 + down * .22f), a = 0, b = 0, c = 0; int many = streak > .02f ? 12 : 4; for (int i = 0; i < many; i++) { float at = turned - push * (1 + (i & 3) * .16f) - (i - (many - 1) * .5f) * (.6f + down * streak * 4 / many); int yy = Math.Max(0, Math.Min(shore - 1, (int)at)), xx = Math.Max(0, Math.Min(W - 1, x + (int)(push * .16f))), o = (yy * W + xx) * 3; a += from[o]; b += from[o + 1]; c += from[o + 2]; }
                    float dy = Cy / z, f = .42f + .50f * La.Step(.34f, .02f, dy), wind = La.Step(.56f, .74f, La.N(wx * .22f, z * 1.1f, S + 130)) * La.Step(1.2f, 4, z) * .30f; La3 m = La3.Mix(deep, new La3(a / many, b / many, c / many), f); m = La3.Mix(m, AirAt(wx / z, .10f), wind); if (!far && down < 2.5f) m = La3.Mix(m, Sky, .10f * (1 - down / 2.5f));
                    float w = Math.Min(1, Wet[q]); int p = q * 3; C[p] += (m.R - C[p]) * w; C[p + 1] += (m.G - C[p + 1]) * w; C[p + 2] += (m.B - C[p + 2]) * w;
                }
            });
        }

        // ------------------------------------------------------------------ clouds with a body

        /// <summary>Clouds below: the sight goes into them step by step, each step asks how much sun comes there.</summary>
        public void Puffs(Func<float, float, float> top, float strong)
        {
            const int k = 2, w = W / k, h = H / k; float[] r = new float[w * h], g = new float[w * h], b = new float[w * h], o = new float[w * h]; int s = S;
            Func<float, float, float, bool, float> body = delegate(float x, float y, float z, bool fine)
            {
                float d = (top(x, z) - y) * 3.2f; if (d < -1.0f) return d; d += (La.N3(x * 2.1f, y * 2.6f, z * 2.1f, s + 7) - .5f) * 1.10f; if (d < -.55f) return d; d += (La.N3(x * 4.7f, y * 5.4f, z * 4.7f, s + 8) - .5f) * .62f; if (fine) { d += (La.N3(x * 10.3f, y * 11, z * 10.3f, s + 9) - .5f) * .34f + (La.N3(x * 23f, y * 24, z * 23f, s + 10) - .5f) * .17f; } return d;
            };
            Parallel.For(0, h, delegate(int py)
            {
                for (int px = 0; px < w; px++)
                {
                    float dx = ((px + .5f) * k - W / 2) / F, dy = (Yh - (py + .5f) * k) / F, through = 1, ar = 0, ag = 0, ab = 0, end = Z[Math.Min(H - 1, py * k + 1) * W + px * k + 1]; if (dy > .02f) continue; float t = dy < -.002f ? Math.Max(Near, (Cy - 1.25f) / -dy) : Near; if (end > 40) end = 40; t *= 1 + (float)Scene.Hash(px, py, 21) * .012f;
                    for (int i = 0; i < 110 && t < end; i++)
                    {
                        float x = dx * t, y = Cy + dy * t, d = body(x, y, t, t < 14), least = .011f + t * .012f; if (d <= 0) { t += Math.Max(least, -d * .22f); continue; }
                        float thick = Math.Min(1, d * 2.2f) * 13f, a = 1 - (float)Math.Exp(-thick * least), q = .07f + t * .006f, over = Math.Max(0, body(x + Lx * q, y + Ly * q, t + Lz * q, false)) + 1.8f * Math.Max(0, body(x + Lx * q * 3.2f, y + Ly * q * 3.2f, t + Lz * q * 3.2f, false)), sun = (float)Math.Exp(-over * 1.55f), open = La.Step(-.05f, .85f, y);
                        La3 c = Sky * (.15f + .50f * open) + Sun * (sun * .92f + .03f); Air(ref c, x, y, t); a *= through; ar += c.R * a; ag += c.G * a; ab += c.B * a; through -= a; if (through < .02f) { through = 0; break; } t += least;
                    }
                    int p = py * w + px; float full = 1 - through; if (full > .001f) { ar /= full; ag /= full; ab /= full; } r[p] = ar * full; g[p] = ag * full; b[p] = ab * full; o[p] = full * strong + (1 - strong) * full;
                }
            });
            Parallel.For(0, H, delegate(int y)
            {
                float v = Math.Max(0, Math.Min(h - 1.001f, (y + .5f) / k - .5f)); int j = (int)v; v -= j; for (int x = 0; x < W; x++)
                {
                    float u = Math.Max(0, Math.Min(w - 1.001f, (x + .5f) / k - .5f)); int i = (int)u, q = j * w + i, p = (y * W + x) * 3; u -= i; float p0 = (1 - u) * (1 - v), p1 = u * (1 - v), p2 = (1 - u) * v, p3 = u * v, a = 1 - (o[q] * p0 + o[q + 1] * p1 + o[q + w] * p2 + o[q + w + 1] * p3);
                    C[p] = C[p] * a + r[q] * p0 + r[q + 1] * p1 + r[q + w] * p2 + r[q + w + 1] * p3; C[p + 1] = C[p + 1] * a + g[q] * p0 + g[q + 1] * p1 + g[q + w] * p2 + g[q + w + 1] * p3; C[p + 2] = C[p + 2] * a + b[q] * p0 + b[q + 1] * p1 + b[q + w] * p2 + b[q + w + 1] * p3;
                }
            });
        }

        // ------------------------------------------------------------------ strokes

        public struct Stroke { public float X0, Y0, X1, Y1, X2, Y2, Thick, End, Z; public bool Solid; public La3 A, B; }
        /// <summary>Bent strokes, the first ones farthest away. Thick at the foot, End at the tip.</summary>
        public void Paint(Stroke[] all)
        {
            const int cuts = 24; Parallel.For(0, cuts, delegate(int cut)
            {
                int left = W * cut / cuts, right = W * (cut + 1) / cuts; foreach (Stroke q in all)
                {
                    float t0 = Math.Max(q.Thick, q.End) + 2; if (Math.Max(q.X0, Math.Max(q.X1, q.X2)) + t0 < left || Math.Min(q.X0, Math.Min(q.X1, q.X2)) - t0 > right) continue; float lo = Math.Min(q.Y0, Math.Min(q.Y1, q.Y2)), hi = Math.Max(q.Y0, Math.Max(q.Y1, q.Y2)); if (lo > H + 4 || hi < -4) continue;
                    bool up = hi - lo > Math.Max(q.X0, Math.Max(q.X1, q.X2)) - Math.Min(q.X0, Math.Min(q.X1, q.X2)); float len = Math.Max(Math.Abs(q.X1 - q.X0) + Math.Abs(q.X2 - q.X1), Math.Abs(q.Y1 - q.Y0) + Math.Abs(q.Y2 - q.Y1)); int n = (int)(len * 1.05f) + 1; int was = int.MinValue;
                    for (int i = 0; i <= n; i++)
                    {
                        float t = i / (float)n, a = (1 - t) * (1 - t), b = 2 * t * (1 - t), c = t * t, x = q.X0 * a + q.X1 * b + q.X2 * c, y = q.Y0 * a + q.Y1 * b + q.Y2 * c, r = Math.Max(.35f, (q.Thick + (q.End - q.Thick) * t) * .5f), full = Math.Min(1, (q.Thick + (q.End - q.Thick) * t)); int line = (int)Math.Floor(up ? y : x); if (line == was) continue; was = line;
                        float mid = up ? x : y; int from = (int)Math.Floor(mid - r - .5f), to = (int)Math.Ceiling(mid + r + .5f); for (int j = from; j <= to; j++)
                        {
                            int px = up ? j : line, py = up ? line : j; if (px < left || px >= right || py < 0 || py >= H) continue; float cov = Math.Min(1, r + .5f - Math.Abs(j + .5f - mid)) * full; if (cov <= 0) continue; int p = py * W + px; if (Z[p] < q.Z * .97f) continue; if (q.Solid && cov > .5f) Z[p] = q.Z; p *= 3; C[p] += (q.A.R + (q.B.R - q.A.R) * t - C[p]) * cov; C[p + 1] += (q.A.G + (q.B.G - q.A.G) * t - C[p + 1]) * cov; C[p + 2] += (q.A.B + (q.B.B - q.A.B) * t - C[p + 2]) * cov;
                        }
                    }
                }
            });
        }

        // ------------------------------------------------------------------ firs

        class Fir { public int W, H; public float[] A, L; public Fir Half; }
        static Fir Grow(int seed)
        {
            const int w = 260, h = 560; Fir f = new Fir { W = w, H = h, A = new float[w * h], L = new float[w * h] }; Random r = new Random(seed); double cx = w / 2.0, full = .30 + r.NextDouble() * .08;
            Action<double, double, double, double, double, double> line = delegate(double x0, double y0, double x1, double y1, double thick, double light)
            {
                int n = (int)(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) * 1.4) + 1; for (int i = 0; i <= n; i++) { double t = i / (double)n, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t, q = thick * (1 - t * .6); int px = (int)Math.Floor(x), py = (int)Math.Floor(y); for (int b = py - 1; b <= py + 1; b++) for (int a = px - 1; a <= px + 1; a++) if (a >= 0 && b >= 0 && a < w && b < h) { double c = Math.Max(0, Math.Min(1, q + .5 - Math.Sqrt((a + .5 - x) * (a + .5 - x) + (b + .5 - y) * (b + .5 - y)))); int o = b * w + a; if (c > 0) { f.L[o] = (float)(f.L[o] * (1 - c) + light * c); f.A[o] = (float)Math.Min(1, f.A[o] + c * (1 - f.A[o]) + 0); } } }
            };
            line(cx, 4, cx, h - 1, 3.2, .1); double y2 = 10; while (y2 < h * .95)
            {
                double t = y2 / h; for (int side = -1; side <= 1; side += 2)
                {
                    double len = h * full * Math.Pow(t, .82) * (.55 + r.NextDouble() * .6) + 5, drop = len * (.10 + t * .38) * (.7 + r.NextDouble() * .6), x0 = cx, y0 = y2, back = r.NextDouble(); int n = (int)(len / 2.6) + 2; double px = x0, py = y0;
                    for (int i = 1; i <= n; i++) { double u = i / (double)n, nx = x0 + side * len * u, ny = y0 + drop * u * u * (1.5 - u * .7) - Math.Sin(u * 3.1) * 2; double light = (side > 0 ? .75 : .30) * (.45 + .55 * u) * (.6 + .4 * back) * (.75 + r.NextDouble() * .5); line(px, py, nx, ny, 1.0, light); double tw = (7 + 13 * (1 - u)) * (.5 + r.NextDouble() * .8) * (.35 + t); line(nx, ny, nx + side * tw * .35 + (r.NextDouble() - .5) * 5, ny + tw, .9, light * .8); if (i % 2 == 0) line(nx, ny, nx + side * tw * .5, ny - tw * .22, .7, light * 1.15); px = nx; py = ny; }
                }
                y2 += 3.2 + t * 7 + r.NextDouble() * 4;
            }
            Fir at = f; while (at.H > 8) { Fir k = new Fir { W = at.W / 2, H = at.H / 2 }; k.A = new float[k.W * k.H]; k.L = new float[k.W * k.H]; for (int y = 0; y < k.H; y++) for (int x = 0; x < k.W; x++) { int o = (y * at.W + x) * 2; float a0 = at.A[o], a1 = at.A[o + 1], a2 = at.A[o + at.W], a3 = at.A[o + at.W + 1], sum = a0 + a1 + a2 + a3; k.A[y * k.W + x] = sum / 4; k.L[y * k.W + x] = sum > 0 ? (at.L[o] * a0 + at.L[o + 1] * a1 + at.L[o + at.W] * a2 + at.L[o + at.W + 1] * a3) / sum : 0; } at.Half = k; at = k; }
            return f;
        }
        static Fir[] firs; static Fir[] Forest() { if (firs == null) { Fir[] f = new Fir[5]; Parallel.For(0, 5, delegate(int i) { f[i] = Grow(i * 7 + 3); }); firs = f; } return firs; }
        struct Stand { public float X, Y, Z, Tall; public int Kind; public La3 Dark, Light; }

        /// <summary>Firs that stand on the ground, as many as were asked for, with the air before them.</summary>
        public void Firs(int count, float near, float far, float tall, Func<float, float, float, bool> grows, La3 dark, La3 light)
        {
            Fir[] kinds = Forest(); Stand[] all = new Stand[count]; bool[] good = new bool[count]; float wide = W / 2 / F * 1.08f;
            Parallel.For(0, count, delegate(int i)
            {
                float z = near * (float)Math.Pow(far / near, Math.Pow(Scene.Hash(i, 1, S), .55)), x = ((float)Scene.Hash(i, 2, S) * 2 - 1) * wide * z, y = High(x, z, 9); if (!grows(x, y, z)) return; La3 a = dark, b = light; Air(ref a, x, y + tall * .5f, z); Air(ref b, x, y + tall * .5f, z);
                all[i] = new Stand { X = x, Y = y - tall * .06f, Z = z, Tall = tall * (.55f + .8f * (float)Scene.Hash(i, 3, S)), Kind = i % kinds.Length, Dark = a, Light = b }; good[i] = true;
            });
            Put(all.Where((q, i) => good[i]).OrderByDescending(q => q.Z).ToArray(), kinds);
        }
        void Put(Stand[] all, Fir[] kinds)
        {
            const int cuts = 24; Parallel.For(0, cuts, delegate(int cut)
            {
                int left = W * cut / cuts, right = W * (cut + 1) / cuts; foreach (Stand q in all)
                {
                    float hp = q.Tall * F / q.Z, foot = Yh - F * (q.Y - Cy) / q.Z, mid = W / 2 + F * q.X / q.Z; Fir f = kinds[q.Kind]; if (hp < 2) continue; while (f.Half != null && f.H > hp * 1.5f) f = f.Half; float k = f.H / hp, half = f.W / k / 2; if (mid + half < left || mid - half > right) continue;
                    int x0 = Math.Max(left, (int)(mid - half)), x1 = Math.Min(right - 1, (int)(mid + half)), y0 = Math.Max(0, (int)(foot - hp)), y1 = Math.Min(H - 1, (int)foot); bool turn = Side < 0;
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                        {
                            float u = (x + .5f - mid + half) * k - .5f, w = (y + .5f - foot + hp) * k - .5f; if (turn) u = f.W - 1 - u; int a = (int)u, b = (int)w; if (u < 0 || w < 0 || a >= f.W - 1 || b >= f.H - 1) continue; int o = b * f.W + a, p = y * W + x; if (Z[p] < q.Z * .985f) continue; u -= a; w -= b;
                            float al = (f.A[o] * (1 - u) + f.A[o + 1] * u) * (1 - w) + (f.A[o + f.W] * (1 - u) + f.A[o + f.W + 1] * u) * w; if (al < .004f) continue; float li = (f.L[o] * (1 - u) + f.L[o + 1] * u) * (1 - w) + (f.L[o + f.W] * (1 - u) + f.L[o + f.W + 1] * u) * w; li *= li; al = Math.Min(1, al * 1.15f); p *= 3;
                            C[p] += (q.Dark.R + (q.Light.R - q.Dark.R) * li - C[p]) * al; C[p + 1] += (q.Dark.G + (q.Light.G - q.Dark.G) * li - C[p + 1]) * al; C[p + 2] += (q.Dark.B + (q.Light.B - q.Dark.B) * li - C[p + 2]) * al;
                        }
                }
            });
        }

        // ------------------------------------------------------------------ light in the lens and in the air

        /// <summary>Beams from the sun past the things that stand before it.</summary>
        public void Shafts(float strong)
        {
            const int k = 6, w = W / k, h = H / k; float[] m = new float[w * h], b = new float[w * h]; float sx = (W / 2 + Gx * F) / k, sy = (Yh - Gy * F) / k;
            Parallel.For(0, h, delegate(int y) { for (int x = 0; x < w; x++) { float dx = (x - sx) / w, dy = (y - sy) / w; int p = (y * k + k / 2) * W + x * k + k / 2; m[y * w + x] = Math.Min(1, Z[p] / (Far * .8f)) * (float)Math.Exp(-(dx * dx + dy * dy) * 7); } });
            Parallel.For(0, h, delegate(int y) { for (int x = 0; x < w; x++) { float sum = 0; for (int i = 0; i < 44; i++) { float t = i / 44f * .92f; int px = (int)(x + (sx - x) * t), py = (int)(y + (sy - y) * t); if (px >= 0 && py >= 0 && px < w && py < h) sum += m[py * w + px]; } b[y * w + x] = sum / 44; } }); Scene.Soften(b, w, h, 1); Over(b, null, null, w, h, k, Sun * strong);
        }
        /// <summary>Broad beams that fall from the sun through the crowns.</summary>
        public void Rays(float wide, float strong)
        {
            float sx = Gx, sy = Gy; Parallel.For(0, H, delegate(int y) { for (int x = 0; x < W; x++) { float dx = (x - W / 2) / F - sx, dy = (Yh - y) / F - sy - .22f, d = (float)Math.Sqrt(dx * dx + dy * dy), way = dx / (Math.Abs(dy) + .08f); float ray = La.Step(.38f, .80f, La.N(way * 9 * wide + 40, 1.5f, S + 200) * .62f + La.N(way * 23 * wide + 40, 3.5f, S + 201) * .38f), far = La.Step(6, 45, Math.Min(60, Z[y * W + x])) * .6f + .4f, a = ray * strong * far * La.Step(1.05f, .12f, d) * La.Step(.0f, .10f, -dy) * (.8f + .5f * La.N(x / 160f, y / 110f, S + 202)); int p = (y * W + x) * 3; C[p] += Sun.R * a; C[p + 1] += Sun.G * a; C[p + 2] += Sun.B * a; } });
        }
        /// <summary>Small old houses in rows up the slope, with gables, chimneys and warm windows, and a few lamps in the lanes.</summary>
        public void Houses(Func<float, float, float> dense, Func<float, float> shore)
        {
            Random r = new Random(S + 5); List<float[]> all = new List<float[]>(), lamps = new List<float[]>(); int id = 0;
            for (int row = 0; row < 34; row++)
            {
                float x = -.9f; while (x < 1.15f)
                {
                    float big = .0095f + .0075f * (float)r.NextDouble(), at = x + big, z = shore(at) + .022f + row * .029f + ((float)r.NextDouble() - .5f) * .018f; x += big * 2 * (.96f + (float)(r.NextDouble() * r.NextDouble()) * .8f); id++; float d = dense(at, z), luck = (float)r.NextDouble(); if (d < .15f + .42f * luck) continue;
                    all.Add(new[] { at, z, big * (.62f + .30f * (float)r.NextDouble()), .0062f + .0050f * (float)r.NextDouble() + (row < 2 ? .0025f : 0), id, (float)r.NextDouble() }); if (r.NextDouble() < .20) lamps.Add(new[] { at + big * .9f, z - .010f });
                }
            }
            float[][] order = all.OrderByDescending(a => a[1]).ToArray(); const int cuts = 24; Parallel.For(0, cuts, delegate(int cut)
            {
                int left = W * cut / cuts, right = W * (cut + 1) / cuts; foreach (float[] h in order)
                {
                    float k = F / h[1], mid = W / 2 + h[0] * k, half = h[2] * k, tall = h[3] * k; if (mid + half * 1.2f < left || mid - half * 1.2f > right) continue; int n = (int)h[4]; float ground = High(h[0], h[1] - .006f, 7), foot = Yh - (ground - Cy) * k + tall * .25f, eaves = foot - tall * 1.25f; bool gable = h[5] < .45f; float roof = gable ? half * (.85f + .25f * h[5]) : tall * .85f;
                    float hue = (float)Scene.Hash(n, 1, S), chim = mid + half * ((float)Scene.Hash(n, 5, S) * 1.1f - .55f); La3 paint = hue < .4f ? new La3(.62f, .58f, .50f) : hue < .7f ? new La3(.55f, .40f, .27f) : hue < .85f ? new La3(.42f, .24f, .18f) : new La3(.40f, .46f, .48f), wall = paint * (Sky * .62f + Sun * .035f), tile = new La3(.30f, .185f, .15f) * (Sky * (.80f + .4f * hue) + Sun * .03f), lamp = Sun * (1.1f + .8f * hue); Air(ref wall, h[0], ground, h[1]); Air(ref tile, h[0], ground, h[1]); Air(ref lamp, h[0], ground, h[1]);
                    int cols = Math.Max(2, (int)(half * 2 / Math.Max(6.2f, .0042f * k))), rows = tall > 12.5f ? 2 : 1; float cw = half * 2 / cols, rh = tall / rows; bool awake = Scene.Hash(n, 6, S) < .66; int y0 = Math.Max(0, (int)(eaves - roof - tall * .25f)), y1 = Math.Min(H - 1, (int)foot), x0 = Math.Max(left, (int)(mid - half * 1.15f)), x1 = Math.Min(right - 1, (int)(mid + half * 1.15f));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                        {
                            int p = y * W + x; if (Z[p] < h[1] * .985f) continue; float al = 0, cr = 0, cg = 0, cb = 0; for (int q = 0; q < 9; q++)
                            {
                                float fx = x + (q % 3 + .5f) / 3 - mid, fy = y + (q / 3 + .5f) / 3, up = (eaves - fy) / roof; La3 c; if (fy >= eaves)
                                {
                                    if (Math.Abs(fx) > half) continue; float u = (fx + half) / cw, w = (fy - eaves) / rh; int i = (int)u, j = (int)w; u -= i; w -= j; bool glass = j < rows && u > .28f && u < .72f && w > .24f && w < .76f; bool lit = awake && Scene.Hash(n * 9 + i, j, S + 9) < .46; c = glass ? (lit ? lamp * (.55f + .6f * (float)Scene.Hash(n * 9 + i, j, S + 10)) : wall * .35f) : wall * (1.05f - .25f * Math.Min(1, (fy - eaves) / (tall * 1.2f))); if (fy < eaves + tall * .10f) c = c * .6f;
                                }
                                else if (gable ? Math.Abs(fx) < half * 1.13f * (1 - up) : Math.Abs(fx) < half * (1.10f - .16f * up) && up < 1) { bool face = gable && Math.Abs(fx) < half * 1.13f * (1 - up) - Math.Max(1.1f, half * .15f); c = face ? wall * .95f : tile * (gable ? 1.15f : 1.25f - .4f * up); if (face && awake && Math.Abs(fx) < half * .13f && up > .22f && up < .50f) c = lamp * .7f; }
                                else if (Math.Abs(chim + .5f - mid - fx) < Math.Max(.8f, half * .08f) && up > 0 && up < 1 + tall * .22f / roof) c = tile * .8f; else continue;
                                al += 1 / 9f; cr += c.R / 9; cg += c.G / 9; cb += c.B / 9;
                            }
                            if (al <= 0) continue; if (al > .6f) Z[p] = h[1]; p *= 3; C[p] = C[p] * (1 - al) + cr; C[p + 1] = C[p + 1] * (1 - al) + cg; C[p + 2] = C[p + 2] * (1 - al) + cb;
                        }
                }
            });
            foreach (float[] q in lamps) // a lamp, and its light on what is near
            {
                float z = q[1], k = F / z, y = High(q[0], z, 7) + .0042f, px = W / 2 + q[0] * k, py = Yh - (y - Cy) * k; if (px < 24 || px > W - 25 || py < 24 || py > H - 25 || Z[(int)py * W + (int)px] < z * .985f) continue; La3 c = Sun; Air(ref c, q[0], y, z);
                for (int b = -20; b <= 20; b++) for (int a = -20; a <= 20; a++) { float dx = (int)px + a + .5f - px, dy = (int)py + b + .5f - py, d = dx * dx + dy * dy, e = (float)Math.Exp(-d * .9f) * 1.6f + (float)Math.Exp(-d / 42) * .10f; if (e < .002f) continue; int p = (((int)py + b) * W + (int)px + a) * 3; C[p] += c.R * e; C[p + 1] += c.G * e; C[p + 2] += c.B * e; }
            }
        }
        /// <summary>What is very bright shines a little over its edges.</summary>
        public void Bloom(float strong)
        {
            const int k = 6, w = W / k, h = H / k; float[] r = new float[w * h], g = new float[w * h], b = new float[w * h];
            Parallel.For(0, h, delegate(int y) { for (int x = 0; x < w; x++) { float a = 0, c = 0, d = 0; for (int j = 1; j < k; j += 2) for (int i = 1; i < k; i += 2) { int p = ((y * k + j) * W + x * k + i) * 3; a += C[p]; c += C[p + 1]; d += C[p + 2]; } int o = y * w + x; r[o] = Math.Max(0, a / 9 - Held); g[o] = Math.Max(0, c / 9 - Held); b[o] = Math.Max(0, d / 9 - Held); } });
            Parallel.Invoke(delegate { Scene.Soften(r, w, h, 10); }, delegate { Scene.Soften(g, w, h, 10); }, delegate { Scene.Soften(b, w, h, 10); }); Over(r, g, b, w, h, k, new La3(strong, strong, strong));
        }
        void Over(float[] r, float[] g, float[] b, int w, int h, int k, La3 ink)
        {
            Parallel.For(0, H, delegate(int y)
            {
                float v = Math.Max(0, Math.Min(h - 1.001f, (y + .5f) / k - .5f)); int j = (int)v; v -= j; for (int x = 0; x < W; x++)
                {
                    float u = Math.Max(0, Math.Min(w - 1.001f, (x + .5f) / k - .5f)); int i = (int)u, o = j * w + i, p = (y * W + x) * 3; u -= i; float p0 = (1 - u) * (1 - v), p1 = u * (1 - v), p2 = (1 - u) * v, p3 = u * v; float a = r[o] * p0 + r[o + 1] * p1 + r[o + w] * p2 + r[o + w + 1] * p3, c = g == null ? a : g[o] * p0 + g[o + 1] * p1 + g[o + w] * p2 + g[o + w + 1] * p3, d = b == null ? a : b[o] * p0 + b[o + 1] * p1 + b[o + w] * p2 + b[o + w + 1] * p3;
                    C[p] += a * ink.R; C[p + 1] += c * ink.G; C[p + 2] += d * ink.B;
                }
            });
        }

        public float Punch = .62f, Held = .32f; float[] eye; float[] Eye() { float[] e = new float[4097]; for (int i = 0; i < e.Length; i++) { double v = i / 1024.0; if (v > 1) v = 1; v = Math.Pow(v, 1 / 2.2); v += (v * v * (3 - 2 * v) - v) * Punch; e[i] = (float)(v * 255); } return e; }
        float See(float v) { v = v < 0 ? 0 : v > 3.99f ? 4095.9f : v * 1024; int i = (int)v; return eye[i] + (eye[i + 1] - eye[i]) * (v - i); }
        /// <summary>From light to the numbers of the screen, very bright places softly held back.</summary>
        public BitmapSource Finish()
        {
            eye = Eye(); byte[] px = new byte[W * H * 4]; Parallel.For(0, H, delegate(int y) { for (int x = 0, o = y * W * 4, p = y * W * 3; x < W; x++, o += 4, p += 3) { float z = (float)Scene.Hash(x, y, 3) * 1.6f - .3f, r = C[p], g = C[p + 1], b = C[p + 2], m = Math.Max(r, Math.Max(g, b)); if (m > .5f) { float k = (.5f + .5f * (1 - (float)Math.Exp(-(m - .5f) / .5f))) / m, pale = La.Step(.6f, 3.2f, m) * .55f; r = (r + (m - r) * pale) * k; g = (g + (m - g) * pale) * k; b = (b + (m - b) * pale) * k; } px[o] = (byte)Math.Max(0, Math.Min(255, See(b) + z)); px[o + 1] = (byte)Math.Max(0, Math.Min(255, See(g) + z)); px[o + 2] = (byte)Math.Max(0, Math.Min(255, See(r) + z)); px[o + 3] = 255; } }); return Scene.Done(px, W, H);
        }
    }
}
