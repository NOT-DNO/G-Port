using System;
using System.Collections.Generic;

namespace GVault
{
    /// <summary>The sounds of the welcome screen and the first setup: glass, silk and a slow piano, all in D so that they fit together.</summary>
    public static partial class Synth
    {
        /// <summary>Two channels to write notes into. A note that runs over the end goes on at the start, which only the loop uses.</summary>
        class Tape
        {
            public readonly float[] L, R;
            public bool Loop;
            public Tape(double seconds) { L = new float[(int)(seconds * Rate)]; R = new float[L.Length]; }

            /// <summary>As loud as asked, with a soft end.</summary>
            public float[] Done(float loud)
            {
                float peak = 0.0001f;
                for (int i = 0; i < L.Length; i++) peak = Math.Max(peak, Math.Max(Math.Abs(L[i]), Math.Abs(R[i])));
                float[] o = new float[L.Length * 2];
                int end = Math.Min(L.Length / 3, Rate / 2);
                for (int i = 0; i < L.Length; i++)
                {
                    float g = loud / peak * Math.Min(1, (L.Length - 1 - i) / (float)end);
                    o[2 * i] = L[i] * g;
                    o[2 * i + 1] = R[i] * g;
                }
                return o;
            }
        }

        /// <summary>A struck note of a few overtones; the higher ones die first.</summary>
        static void Strike(Tape t, double at, double hz, float gain, float pan, double decay, double attack, double[] tones)
        {
            int from = (int)(at * Rate), n = t.L.Length, len = (int)(Math.Min(7, 6.5 / decay) * Rate);
            if (!t.Loop) len = Math.Min(len, n - from);
            for (int k = 0; k < tones.Length; k += 2)
            {
                double step = hz * tones[k] * Sine.Length / Rate, p = 0, fall = Math.Exp(-decay * (1 + 0.8 * k / 2.0) / Rate), e = tones[k + 1] * gain;
                if (hz * tones[k] > 15000) continue;
                for (int i = 0; i < len; i++)
                {
                    float s = Sine[(int)p & 4095] * (float)(e * Math.Min(1, i / (attack * Rate)));
                    e *= fall;
                    p += step;
                    int j = (from + i) % n;
                    t.L[j] += s * (1 - pan);
                    t.R[j] += s * (1 + pan);
                }
            }
        }

        static void Glass(Tape t, double at, double hz, float gain, float pan, double decay) { Strike(t, at, hz, gain, pan, decay, 0.003, new[] { 1, 1.0, 2.0, 0.16, 3.01, 0.07, 5.42, 0.03 }); }
        static void Felt(Tape t, double at, double hz, float gain, float pan) { Strike(t, at, hz, gain, pan, 0.95, 0.014, new[] { 1, 1.0, 2.001, 0.34, 3.003, 0.12, 4.006, 0.05 }); }

        /// <summary>Air that rushes by. where: 0 to 1 along it; gives loudness, pitch in Hz and side.</summary>
        static void Air(Tape t, double at, double seconds, float gain, Func<double, double[]> where)
        {
            Random rnd = new Random(7);
            int from = (int)(at * Rate), len = (int)(seconds * Rate), n = t.L.Length;
            double low = 0, band = 0, low2 = 0, band2 = 0, loud = 0, f = 0, pan = 0;
            for (int i = 0; i < len; i++)
            {
                if (i % 64 == 0) { double[] w = where(i / (double)len); loud = w[0]; f = 2 * Math.Sin(Math.PI * Math.Min(6000, w[1]) / Rate); pan = w[2]; }
                double x = rnd.NextDouble() * 2 - 1;
                low += f * band; band += f * (x - low - 0.9 * band);
                low2 += f * band2; band2 += f * (band - low2 - 1.1 * band2);
                float s = (float)(band2 * loud * gain);
                int j = (from + i) % n;
                t.L[j] += s * (float)(1 - pan);
                t.R[j] += s * (float)(1 + pan);
            }
        }

        /// <summary>A room around it.</summary>
        static void Room(Tape t, float wet)
        {
            int[] taps = { 3511, 5903, 9049, 12653 };
            int n = t.L.Length;
            float[] l = new float[n], r = new float[n];
            float sl = 0, sr = 0;
            for (int i = 0; i < n; i++)
            {
                float a = 0, b = 0;
                for (int k = 0; k < 4; k++) if (i >= taps[k]) { a += (k & 1) == 0 ? r[i - taps[k]] : l[i - taps[k]]; b += (k & 1) == 0 ? l[i - taps[k]] : r[i - taps[k]]; }
                sl += (t.L[i] + a * 0.16f - sl) * 0.42f;
                sr += (t.R[i] + b * 0.16f - sr) * 0.42f;
                l[i] = sl;
                r[i] = sr;
            }
            for (int i = 0; i < n; i++) { t.L[i] = t.L[i] * 0.8f + (l[i] - t.L[i] * 0.42f) * wet; t.R[i] = t.R[i] * 0.8f + (r[i] - t.R[i] * 0.42f) * wet; }
        }

        static double Hump(double x, double top) { return x < top ? Math.Sin(x / top * Math.PI / 2) : Math.Pow(Math.Cos((x - top) / (1 - top) * Math.PI / 2), 2); }

        /// <summary>One step of a volume: a note, higher when it is louder.</summary>
        public static float[] StarterLevel(int level)
        {
            int[] scale = { 62, 66, 69, 71, 74, 76, 78, 81, 83, 86, 88 };
            Tape t = new Tape(0.9);
            Glass(t, 0, Hz(scale[level]), 1, 0, 9);
            Room(t, 0.5f);
            return t.Done(0.085f);
        }

        /// <summary>The starter's own version of an effect, or null if it has none.</summary>
        public static float[] StarterEffect(Sfx s)
        {
            Tape t;
            switch (s)
            {
                case Sfx.Move:
                    t = new Tape(0.35);
                    Glass(t, 0, Hz(81), 1, 0, 34);
                    Room(t, 0.25f);
                    return t.Done(0.055f);
                case Sfx.Select:
                    t = new Tape(1.2);
                    Glass(t, 0, Hz(74), 0.8f, -0.15f, 9);
                    Glass(t, 0.06, Hz(81), 1, 0.15f, 7);
                    Room(t, 0.6f);
                    return t.Done(0.11f);
                case Sfx.Off:
                    t = new Tape(1);
                    Glass(t, 0, Hz(78), 0.8f, 0.1f, 11);
                    Glass(t, 0.06, Hz(71), 1, -0.1f, 9);
                    Room(t, 0.5f);
                    return t.Done(0.09f);
                case Sfx.Back:
                    t = new Tape(0.8);
                    Glass(t, 0, Hz(78), 0.7f, 0, 16);
                    Glass(t, 0.05, Hz(74), 1, 0, 13);
                    Room(t, 0.4f);
                    return t.Done(0.075f);
                case Sfx.Page:
                case Sfx.Return:
                    float to = s == Sfx.Page ? 0.6f : -0.6f;
                    t = new Tape(1.7);
                    Air(t, 0, 0.75, 1, x => new[] { Hump(x, 0.38), 420 + 1500 * Hump(x, 0.45), to * (2 * x - 1) });
                    Room(t, 0.5f);
                    float[] sweep = t.Done(0.095f);
                    t = new Tape(1.7);
                    Glass(t, 0.02, Hz(s == Sfx.Page ? 74 : 78), 0.8f, 0, 6);
                    Glass(t, 0.12, Hz(s == Sfx.Page ? 78 : 74), 1, to * 0.4f, 5);
                    Room(t, 0.7f);
                    float[] notes = t.Done(0.075f);
                    for (int i = 0; i < notes.Length; i++) notes[i] += sweep[i];
                    return notes;
                case Sfx.Open: // from the welcome screen on
                    t = new Tape(3);
                    int[] up = { 62, 69, 74, 78, 81 };
                    for (int i = 0; i < up.Length; i++) Glass(t, i * 0.055, Hz(up[i]), 0.7f, i * 0.2f - 0.4f, 3.2);
                    Room(t, 0.8f);
                    return t.Done(0.15f);
                case Sfx.Done: // the setup is finished
                    t = new Tape(5);
                    int[] home = { 50, 57, 62, 66, 69, 74, 78, 86 };
                    for (int i = 0; i < home.Length; i++) Felt(t, i * 0.085, Hz(home[i]), i == 7 ? 0.35f : 0.6f, i * 0.12f - 0.42f);
                    Room(t, 0.8f);
                    return t.Done(0.24f);
                case Sfx.Launch: // how loud music is
                    t = new Tape(3.6);
                    int[] chord = { 50, 57, 64, 66, 69, 74 };
                    for (int i = 0; i < chord.Length; i++) Felt(t, i * 0.09, Hz(chord[i]), 0.6f, i * 0.16f - 0.4f);
                    Room(t, 0.8f);
                    return t.Done(0.26f);
                case Sfx.Logo: return Logo();
                default: return null;
            }
        }

        /// <summary>Made for the way the logo comes in, see LiveMark: air follows the ball, a small note for each letter, a chord when the ball lands.</summary>
        static float[] Logo()
        {
            const double run = LiveMark.Runs / 1000.0;
            Tape t = new Tape(7);
            Air(t, 0, run, 1, u =>
            {
                double[] w = LiveMark.Heard(u);
                return new[] { w[0] * Math.Min(1, u * 12), 380 + 1250 * w[0], w[1] };
            });
            Room(t, 0.5f);
            float[] air = t.Done(0.10f);

            t = new Tape(7);
            int[] word = { 74, 76, 78, 81, 83, 86 };
            for (int i = 0; i < word.Length; i++) Glass(t, LiveMark.Letters / 1000.0 + 0.10 + i * 0.085, Hz(word[i]), 0.35f, i * 0.16f - 0.4f, 3.4);
            double land = run * 0.79;
            int[] chord = { 38, 50, 57, 62, 66, 69, 76 };
            for (int i = 0; i < chord.Length; i++) Note(t.L, t.R, (int)((land - 0.25) * Rate), 4.4, Hz(chord[i]), i == 0 ? 0.75f : 0.42f, 0.55, 3.6, i * 0.2f - 0.6f, 0.12f);
            Glass(t, land, Hz(74), 0.40f, 0, 1.6);
            Glass(t, land + 0.02, Hz(81), 0.26f, 0.2f, 1.9);
            Room(t, 0.8f);
            float[] all = t.Done(0.26f);
            for (int i = 0; i < all.Length; i++) all[i] += air[i];
            return all;
        }

        /// <summary>A minute of calm that goes around without a seam: warm chords, some slow notes of a soft piano, and air.</summary>
        public static short[] StarterMusic()
        {
            // From D: D9, Bm7, Gmaj9, A, D/F#, Em9, Gmaj7, Asus
            int[][] chords = { new[] { 38, 57, 62, 66, 76 }, new[] { 35, 57, 62, 66, 74 }, new[] { 31, 57, 59, 66, 74 }, new[] { 33, 57, 61, 64, 71 }, new[] { 42, 57, 62, 69, 74 }, new[] { 40, 55, 59, 66, 71 }, new[] { 31, 59, 62, 66, 69 }, new[] { 33, 57, 62, 64, 71 } };
            int[][] tune = { new[] { 74, 81, 78 }, new[] { 78, 74 }, new[] { 71, 78, 81 }, new[] { 76, 73 }, new[] { 74, 81, 86 }, new[] { 79, 78 }, new[] { 74, 71, 78 }, new[] { 76, 74 } };
            const double bar = 7.5;
            Tape t = new Tape(chords.Length * bar) { Loop = true };
            for (int c = 0; c < chords.Length; c++)
            {
                int at = (int)(c * bar * Rate);
                Note(t.L, t.R, at, bar * 1.45, Hz(chords[c][0]), 0.17f, 2.2, 4.6, 0, 0.30f);
                for (int k = 1; k < 5; k++)
                {
                    float pan = (k - 2.5f) * 0.42f;
                    Note(t.L, t.R, at + k * 9000, bar * 1.45, Hz(chords[c][k]) * 1.0014, 0.060f, 3.0, 4.6, pan, 0.20f);
                    Note(t.L, t.R, at + k * 9000, bar * 1.45, Hz(chords[c][k]) * 0.9986, 0.060f, 3.4, 4.6, -pan, 0.20f);
                }
                for (int k = 0; k < tune[c].Length; k++)
                    Felt(t, c * bar + 1.1 + k * (tune[c].Length == 3 ? 1.55 : 2.35) + 0.04 * ((c * 5 + k * 3) % 4), Hz(tune[c][k]), 0.052f - 0.008f * k, ((c + k) % 3 - 1) * 0.35f);
            }
            double whole = chords.Length * bar;
            // Breath of air, still at the seam
            Air(t, 0, whole, 0.016f, x => { double wind = Math.Sin(x * Math.PI * 4); return new[] { wind * wind, 420 + 260 * wind * wind, 0.5 * Math.Sin(x * Math.PI * 6) }; });
            Space(t.L, t.R, 0.42f, new float[t.L.Length], new float[t.L.Length]);
            return Even(t.L, t.R, t.L.Length);
        }
    }
}
