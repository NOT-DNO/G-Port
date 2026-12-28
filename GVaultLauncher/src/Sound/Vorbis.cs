using System;
using System.Collections.Generic;
using System.IO;

namespace GVault
{
    /// <summary>
    /// Decodes Ogg Vorbis, the format most games keep their music in and Windows cannot always play.
    /// Written after the public Vorbis I specification; floor type 0, which no encoder of the last twenty years makes, is left out.
    /// </summary>
    public class Vorbis
    {
        class Bits
        {
            readonly byte[] b;
            int at;
            readonly int end;
            public Bits(byte[] data, int from, int length) { b = data; at = from * 8; end = Math.Min(data.Length, from + length) * 8; }
            public bool Over { get; private set; }
            public int ByteAt { get { return (at + 7) / 8; } }
            public int Bit() { if (at >= end) { Over = true; return 0; } int v = (b[at >> 3] >> (at & 7)) & 1; at++; return v; }
            public int Read(int n)
            {
                if (at + n > end) { Over = true; at = end; return 0; }
                uint v = 0;
                for (int got = 0; got < n; )
                {
                    int take = Math.Min(8 - (at & 7), n - got);
                    v |= (uint)((b[at >> 3] >> (at & 7)) & ((1 << take) - 1)) << got;
                    at += take;
                    got += take;
                }
                return (int)v;
            }
        }

        static int Log(int v) { int n = 0; while (v > 0) { n++; v >>= 1; } return n; }
        static void Need(bool ok) { if (!ok) throw new InvalidDataException("Not valid Vorbis"); }

        class Book
        {
            public int Dims, Entries;
            public float[] Vectors; // null: only numbers
            readonly List<int> zero = new List<int> { -1 }, one = new List<int> { -1 }; // a tree: another node, or -2 - entry

            public Book(Bits r)
            {
                Need(r.Read(24) == 0x564342);
                Dims = r.Read(16);
                Entries = r.Read(24);
                Need(Dims > 0 && Entries > 0 && Entries < 200000 && !r.Over);
                int[] length = new int[Entries];
                if (r.Bit() == 0)
                {
                    bool sparse = r.Bit() == 1;
                    for (int i = 0; i < Entries; i++) if (!sparse || r.Bit() == 1) length[i] = r.Read(5) + 1;
                }
                else
                {
                    int now = r.Read(5) + 1;
                    for (int i = 0; i < Entries; now++)
                    {
                        int n = r.Read(Log(Entries - i));
                        Need(i + n <= Entries && now < 33 && !r.Over);
                        while (n-- > 0) length[i++] = now;
                    }
                }
                Plant(length);

                int kind = r.Read(4);
                Need(kind < 3 && !r.Over);
                if (kind == 0) return;
                double min = Float(r.Read(32)), step = Float(r.Read(32));
                int bits = r.Read(4) + 1;
                bool adding = r.Bit() == 1;
                int count = Entries * Dims;
                if (kind == 1)
                {
                    count = (int)Math.Floor(Math.Pow(Entries, 1.0 / Dims)) + 1;
                    while (Power(count, Dims) > Entries) count--;
                }
                int[] steps = new int[count];
                for (int i = 0; i < count; i++) steps[i] = r.Read(bits);
                Need(!r.Over);
                Vectors = new float[Entries * Dims];
                for (int e = 0; e < Entries; e++)
                {
                    double last = 0;
                    long by = 1;
                    for (int d = 0; d < Dims; d++)
                    {
                        double v = steps[kind == 1 ? (int)(e / by % count) : e * Dims + d] * step + min + last;
                        if (adding) last = v;
                        Vectors[e * Dims + d] = (float)v;
                        by *= count;
                    }
                }
            }

            static long Power(long a, int n) { long v = 1; while (n-- > 0) { v *= a; if (v > int.MaxValue) break; } return v; }
            static double Float(int x) { double m = x & 0x1FFFFF; return (x < 0 ? -m : m) * Math.Pow(2, ((x >> 21) & 0x3FF) - 788); }

            void Plant(int[] length)
            {
                uint[] next = new uint[33];
                int used = 0, only = 0;
                for (int i = 0; i < length.Length; i++)
                {
                    int l = length[i];
                    if (l == 0) continue;
                    used++;
                    only = i;
                    uint code = next[l];
                    Need(l == 32 || code >> l == 0);
                    int at = 0;
                    for (int b = l - 1; b >= 0; b--)
                    {
                        List<int> side = ((code >> b) & 1) == 0 ? zero : one;
                        if (b == 0) { side[at] = -2 - i; break; }
                        if (side[at] < 0) { Need(side[at] == -1); side[at] = zero.Count; zero.Add(-1); one.Add(-1); }
                        at = side[at];
                    }
                    for (int j = l; j > 0; j--)
                    {
                        if ((next[j] & 1) != 0) { if (j == 1) next[1]++; else next[j] = next[j - 1] << 1; break; }
                        next[j]++;
                    }
                    for (int j = l + 1; j < 33; j++)
                    {
                        if (next[j] >> 1 != code) break;
                        code = next[j];
                        next[j] = next[j - 1] << 1;
                    }
                }
                if (used == 1) zero[0] = one[0] = -2 - only;
                left = zero.ToArray();
                right = one.ToArray();
            }
            int[] left, right;

            public int Next(Bits r)
            {
                int at = 0;
                while (true)
                {
                    at = r.Bit() == 0 ? left[at] : right[at];
                    if (r.Over || at == -1) return -1;
                    if (at < -1) return -2 - at;
                }
            }
        }

        class Floor
        {
            readonly int[] parts, dims, subs, master, x, order, low, high;
            readonly int[][] books;
            readonly int times;
            static readonly int[] Ranges = { 256, 128, 86, 64 };
            static readonly float[] Loud = MakeLoud();
            static float[] MakeLoud() { float[] f = new float[256]; for (int i = 0; i < 256; i++) f[i] = (float)Math.Exp((i - 255) * 0.0629613); return f; }

            public Floor(Bits r)
            {
                Need(r.Read(16) == 1);
                parts = new int[r.Read(5)];
                int most = -1;
                for (int i = 0; i < parts.Length; i++) most = Math.Max(most, parts[i] = r.Read(4));
                dims = new int[most + 1]; subs = new int[most + 1]; master = new int[most + 1]; books = new int[most + 1][];
                for (int i = 0; i <= most; i++)
                {
                    dims[i] = r.Read(3) + 1;
                    subs[i] = r.Read(2);
                    if (subs[i] > 0) master[i] = r.Read(8);
                    books[i] = new int[1 << subs[i]];
                    for (int j = 0; j < books[i].Length; j++) books[i][j] = r.Read(8) - 1;
                }
                times = r.Read(2) + 1;
                int bits = r.Read(4);
                List<int> l = new List<int> { 0, 1 << bits };
                foreach (int p in parts) for (int i = 0; i < dims[p]; i++) l.Add(r.Read(bits));
                Need(!r.Over);
                x = l.ToArray();
                order = new int[x.Length];
                for (int i = 0; i < x.Length; i++) order[i] = i;
                Array.Sort((int[])x.Clone(), order);
                low = new int[x.Length]; high = new int[x.Length];
                for (int i = 2; i < x.Length; i++)
                {
                    high[i] = 1;
                    for (int j = 0; j < i; j++)
                    {
                        if (x[j] < x[i] && x[j] > x[low[i]]) low[i] = j;
                        if (x[j] > x[i] && x[j] < x[high[i]]) high[i] = j;
                    }
                }
            }

            /// <summary>Null when this channel is silent.</summary>
            public int[] Read(Bits r, Book[] all)
            {
                if (r.Bit() == 0) return null;
                int range = Ranges[times - 1], n = 2;
                int[] y = new int[x.Length];
                y[0] = r.Read(Log(range - 1));
                y[1] = r.Read(Log(range - 1));
                foreach (int p in parts)
                {
                    int v = subs[p] > 0 ? all[master[p]].Next(r) : 0;
                    for (int i = 0; i < dims[p]; i++)
                    {
                        int b = books[p][v & ((1 << subs[p]) - 1)];
                        v >>= subs[p];
                        y[n++] = b >= 0 ? all[b].Next(r) : 0;
                    }
                }
                return r.Over ? null : y;
            }

            public void Apply(int[] y, float[] to, int n)
            {
                int range = Ranges[times - 1];
                bool[] used = new bool[y.Length];
                used[0] = used[1] = true;
                for (int i = 2; i < y.Length; i++)
                {
                    int a = low[i], b = high[i], dy = y[b] - y[a], off = Math.Abs(dy) * (x[i] - x[a]) / (x[b] - x[a]);
                    int guess = dy < 0 ? y[a] - off : y[a] + off, v = y[i], above = range - guess, room = 2 * Math.Min(above, guess);
                    if (v == 0) { y[i] = guess; continue; }
                    used[a] = used[b] = used[i] = true;
                    y[i] = v >= room ? (above > guess ? v - guess + guess : guess - v + above - 1) : (v & 1) == 1 ? guess - (v + 1) / 2 : guess + v / 2;
                }
                int x0 = 0, y0 = y[0] * times;
                for (int k = 1; k < order.Length; k++)
                {
                    int i = order[k];
                    if (!used[i]) continue;
                    int x1 = x[i], y1 = y[i] * times;
                    Line(x0, y0, x1, y1, to, n);
                    x0 = x1;
                    y0 = y1;
                }
                for (int i = x0; i < n; i++) to[i] *= Loud[Math.Max(0, Math.Min(255, y0))];
            }

            static void Line(int x0, int y0, int x1, int y1, float[] to, int n)
            {
                int dy = y1 - y0, dx = x1 - x0;
                if (dx <= 0) return;
                int b = dy / dx, way = dy < 0 ? b - 1 : b + 1, rest = Math.Abs(dy) - Math.Abs(b) * dx, err = 0, y = y0;
                for (int i = x0; i < Math.Min(x1, n); i++)
                {
                    to[i] *= Loud[Math.Max(0, Math.Min(255, y))];
                    err += rest;
                    if (err >= dx) { err -= dx; y += way; } else y += b;
                }
            }
        }

        class Residue
        {
            readonly int kind, begin, end, size, classes, book;
            readonly int[][] books;

            public Residue(Bits r)
            {
                kind = r.Read(16);
                Need(kind < 3);
                begin = r.Read(24); end = r.Read(24); size = r.Read(24) + 1; classes = r.Read(6) + 1; book = r.Read(8);
                int[] has = new int[classes];
                for (int i = 0; i < classes; i++) { int a = r.Read(3); has[i] = r.Bit() == 1 ? r.Read(5) << 3 | a : a; }
                books = new int[classes][];
                for (int i = 0; i < classes; i++)
                {
                    books[i] = new int[8];
                    for (int j = 0; j < 8; j++) books[i][j] = (has[i] >> j & 1) == 1 ? r.Read(8) : -1;
                }
                Need(!r.Over);
            }

            public void Read(Bits r, Book[] all, float[][] to, bool[] skip, int n)
            {
                if (kind != 2) { Read(r, all, to, skip, n, kind); return; }
                if (Array.TrueForAll(skip, s => s)) return;
                float[] one = new float[n * to.Length];
                Read(r, all, new[] { one }, new[] { false }, one.Length, 1);
                for (int c = 0; c < to.Length; c++) for (int i = 0, j = c; i < n; i++, j += to.Length) to[c][i] = one[j];
            }

            void Read(Bits r, Book[] all, float[][] to, bool[] skip, int n, int how)
            {
                int from = Math.Min(begin, n), parts = (Math.Min(end, n) - from) / size, words = all[book].Dims;
                if (parts <= 0) return;
                int[][] kinds = new int[to.Length][];
                for (int c = 0; c < to.Length; c++) kinds[c] = new int[parts + words];
                for (int pass = 0; pass < 8; pass++)
                    for (int p = 0; p < parts; )
                    {
                        if (pass == 0)
                            for (int c = 0; c < to.Length; c++)
                            {
                                if (skip[c]) continue;
                                int v = all[book].Next(r);
                                if (v < 0) return;
                                for (int i = words - 1; i >= 0; i--) { kinds[c][p + i] = v % classes; v /= classes; }
                            }
                        for (int i = 0; i < words && p < parts; i++, p++)
                            for (int c = 0; c < to.Length; c++)
                            {
                                if (skip[c]) continue;
                                int b = books[kinds[c][p]][pass];
                                if (b >= 0 && !Part(r, all[b], to[c], from + p * size, how)) return;
                            }
                    }
            }

            bool Part(Bits r, Book b, float[] to, int at, int how)
            {
                Need(b.Vectors != null);
                int d = b.Dims, steps = size / d;
                for (int i = 0; i < steps; i++)
                {
                    int e = b.Next(r);
                    if (e < 0) return false;
                    e *= d;
                    if (how == 0) for (int j = 0; j < d; j++) to[at + i + j * steps] += b.Vectors[e + j];
                    else for (int j = 0; j < d; j++) to[at + i * d + j] += b.Vectors[e + j];
                }
                return true;
            }
        }

        class Mapping
        {
            public int[] Loud, Turn, Part, Floors, Residues;
            public Mapping(Bits r, int channels)
            {
                Need(r.Read(16) == 0);
                int parts = r.Bit() == 1 ? r.Read(4) + 1 : 1, pairs = r.Bit() == 1 ? r.Read(8) + 1 : 0;
                Loud = new int[pairs]; Turn = new int[pairs];
                for (int i = 0; i < pairs; i++) { Loud[i] = r.Read(Log(channels - 1)); Turn[i] = r.Read(Log(channels - 1)); Need(Loud[i] < channels && Turn[i] < channels); }
                Need(r.Read(2) == 0);
                Part = new int[channels];
                if (parts > 1) for (int i = 0; i < channels; i++) Part[i] = r.Read(4);
                Floors = new int[parts]; Residues = new int[parts];
                for (int i = 0; i < parts; i++) { r.Read(8); Floors[i] = r.Read(8); Residues[i] = r.Read(8); }
                Need(!r.Over);
            }
        }

        /// <summary>From frequencies to sound, by a Fourier transform of a quarter of the size.</summary>
        class Turner
        {
            readonly int n, half, m;
            readonly double[] tr, ti, wr, wi, re, im, c;
            readonly int[] swap;
            public readonly float[] Window;

            public Turner(int size)
            {
                n = size; half = n / 2; m = n / 4;
                tr = new double[m]; ti = new double[m]; wr = new double[m]; wi = new double[m]; re = new double[m]; im = new double[m]; c = new double[half];
                swap = new int[m];
                int bits = Log(m) - 1;
                for (int i = 0; i < m; i++)
                {
                    double a = -Math.PI * (4 * i + 1) / (4.0 * half), w = -2 * Math.PI * i / m;
                    tr[i] = Math.Cos(a); ti[i] = Math.Sin(a); wr[i] = Math.Cos(w); wi[i] = Math.Sin(w);
                    for (int b = 0; b < bits; b++) if ((i >> b & 1) == 1) swap[i] |= 1 << (bits - 1 - b);
                }
                Window = new float[half];
                for (int i = 0; i < half; i++) { double s = Math.Sin((i + 0.5) / half * Math.PI / 2); Window[i] = (float)Math.Sin(Math.PI / 2 * s * s); }
            }

            public void Turn(float[] x, float[] to)
            {
                for (int i = 0; i < m; i++)
                {
                    double a = x[2 * i], b = x[half - 1 - 2 * i];
                    int j = swap[i];
                    re[j] = a * tr[i] - b * ti[i];
                    im[j] = a * ti[i] + b * tr[i];
                }
                for (int len = 2; len <= m; len <<= 1)
                {
                    int h = len / 2, step = m / len;
                    for (int s = 0; s < m; s += len)
                        for (int k = 0, w = 0; k < h; k++, w += step)
                        {
                            int p = s + k, q = p + h;
                            double r = re[q] * wr[w] - im[q] * wi[w], i = re[q] * wi[w] + im[q] * wr[w];
                            re[q] = re[p] - r; im[q] = im[p] - i;
                            re[p] += r; im[p] += i;
                        }
                }
                for (int i = 0; i < m; i++)
                {
                    c[2 * i] = re[i] * tr[i] - im[i] * ti[i];
                    c[half - 1 - 2 * i] = -(re[i] * ti[i] + im[i] * tr[i]);
                }
                for (int i = 0; i < n; i++)
                {
                    int k = i + half / 2;
                    to[i] = (float)(k < half ? c[k] : k < n ? -c[n - 1 - k] : -c[k - n]);
                }
            }
        }

        public readonly int Channels, Rate;
        readonly int[] sizes = new int[2];
        readonly Turner[] turners = new Turner[2];
        Book[] books;
        Floor[] floors;
        Residue[] residues;
        Mapping[] mappings;
        int[] modeBig, modeMap;
        /// <summary>How many bytes the setup took, for finding where one ends inside another file.</summary>
        public int SetupLength { get; private set; }

        public Vorbis(int channels, int rate, int small, int big, byte[] setup, int at)
        {
            Channels = channels;
            Rate = rate;
            Need(channels > 0 && channels < 9 && small >= 64 && big >= small && big <= 8192);
            sizes[0] = small; sizes[1] = big;
            Setup(setup, at);
            for (int i = 0; i < 2; i++) turners[i] = new Turner(sizes[i]);
        }

        void Setup(byte[] data, int at)
        {
            Need(at + 7 < data.Length && data[at] == 5 && data[at + 1] == 'v');
            Bits r = new Bits(data, at + 7, data.Length);
            books = new Book[r.Read(8) + 1];
            for (int i = 0; i < books.Length; i++) books[i] = new Book(r);
            for (int i = r.Read(6) + 1; i > 0; i--) Need(r.Read(16) == 0);
            floors = new Floor[r.Read(6) + 1];
            for (int i = 0; i < floors.Length; i++) floors[i] = new Floor(r);
            residues = new Residue[r.Read(6) + 1];
            for (int i = 0; i < residues.Length; i++) residues[i] = new Residue(r);
            mappings = new Mapping[r.Read(6) + 1];
            for (int i = 0; i < mappings.Length; i++) mappings[i] = new Mapping(r, Channels);
            modeBig = new int[r.Read(6) + 1];
            modeMap = new int[modeBig.Length];
            for (int i = 0; i < modeBig.Length; i++) { modeBig[i] = r.Bit(); Need(r.Read(32) == 0); modeMap[i] = r.Read(8); Need(modeMap[i] < mappings.Length); }
            Need(r.Bit() == 1 && !r.Over);
            SetupLength = r.ByteAt - at;
        }

        /// <summary>All sound up to so many seconds, channel after channel within each moment.</summary>
        public float[] Decode(IEnumerable<byte[]> packets, double seconds)
        {
            List<float[]> done = new List<float[]>();
            long total = 0, most = (long)(seconds * Rate) * Channels;
            float[][] last = null;
            int lastSize = 0;
            foreach (byte[] p in packets)
            {
                if (p.Length == 0) continue;
                Bits r = new Bits(p, 0, p.Length);
                if (r.Bit() != 0) continue; // not sound
                int mode = r.Read(Log(modeBig.Length - 1));
                if (mode >= modeBig.Length || r.Over) continue;
                int big = modeBig[mode], n = sizes[big], half = n / 2;
                int before = n, after = n; // how long the crossings with the neighbours are
                if (big == 1) { before = sizes[r.Bit()]; after = sizes[r.Bit()]; }
                Mapping map = mappings[modeMap[mode]];

                int[][] curve = new int[Channels][];
                bool[] silent = new bool[Channels];
                float[][] x = new float[Channels][];
                for (int c = 0; c < Channels; c++)
                {
                    curve[c] = floors[map.Floors[map.Part[c]]].Read(r, books);
                    silent[c] = curve[c] == null;
                    x[c] = new float[half];
                }
                for (int i = 0; i < map.Loud.Length; i++) if (!silent[map.Loud[i]] || !silent[map.Turn[i]]) silent[map.Loud[i]] = silent[map.Turn[i]] = false;
                for (int part = 0; part < map.Floors.Length; part++)
                {
                    List<float[]> mine = new List<float[]>();
                    List<bool> skip = new List<bool>();
                    for (int c = 0; c < Channels; c++) if (map.Part[c] == part) { mine.Add(x[c]); skip.Add(silent[c]); }
                    if (mine.Count > 0) residues[map.Residues[part]].Read(r, books, mine.ToArray(), skip.ToArray(), half);
                }
                for (int i = map.Loud.Length - 1; i >= 0; i--)
                {
                    float[] a = x[map.Loud[i]], b = x[map.Turn[i]];
                    for (int k = 0; k < half; k++)
                    {
                        float m = a[k], g = b[k];
                        if (m > 0) { if (g > 0) b[k] = m - g; else { b[k] = m; a[k] = m + g; } }
                        else if (g > 0) b[k] = m + g; else { b[k] = m; a[k] = m - g; }
                    }
                }
                float[][] y = new float[Channels][];
                for (int c = 0; c < Channels; c++)
                {
                    y[c] = new float[n];
                    if (curve[c] == null) continue;
                    floors[map.Floors[map.Part[c]]].Apply(curve[c], x[c], half);
                    turners[big].Turn(x[c], y[c]);
                    Shape(y[c], n, before, after);
                }
                if (last != null)
                {
                    // From the middle of the last block to the middle of this one
                    int len = lastSize / 4 + n / 4;
                    float[] o = new float[len * Channels];
                    for (int c = 0; c < Channels; c++)
                        for (int i = 0; i < len; i++)
                        {
                            int a = lastSize / 2 + i, b = i - lastSize / 4 + n / 4;
                            o[i * Channels + c] = (a < lastSize ? last[c][a] : 0) + (b >= 0 ? y[c][b] : 0);
                        }
                    done.Add(o);
                    total += o.Length;
                    if (total >= most) break;
                }
                last = y;
                lastSize = n;
            }
            float[] all = new float[Math.Min(total, most)];
            int at = 0;
            foreach (float[] f in done) { int k = Math.Min(f.Length, all.Length - at); Array.Copy(f, 0, all, at, k); at += k; }
            return all;
        }

        void Shape(float[] y, int n, int before, int after)
        {
            float[] w = turners[before == sizes[1] ? 1 : 0].Window;
            int from = n / 4 - before / 4, len = before / 2;
            for (int i = 0; i < from; i++) y[i] = 0;
            for (int i = 0; i < len; i++) y[from + i] *= w[i];
            w = turners[after == sizes[1] ? 1 : 0].Window;
            from = n * 3 / 4 - after / 4;
            len = after / 2;
            for (int i = 0; i < len; i++) y[from + i] *= w[len - 1 - i];
            for (int i = from + len; i < n; i++) y[i] = 0;
        }

        // ---- Ogg ----

        /// <summary>The packets of the first stream in it. What lies between the pages is passed over, as games cut streams into pieces.</summary>
        public static IEnumerable<byte[]> Packets(byte[] b, int from)
        {
            int serial = 0;
            bool any = false;
            MemoryStream open = new MemoryStream();
            for (int p = from; p + 27 < b.Length; )
            {
                if (b[p] != 'O' || b[p + 1] != 'g' || b[p + 2] != 'g' || b[p + 3] != 'S' || b[p + 4] != 0) { p++; continue; }
                int id = BitConverter.ToInt32(b, p + 14), segments = b[p + 26], at = p + 27 + segments;
                if (at > b.Length) yield break;
                if (!any) { serial = id; any = true; }
                else if (id != serial) yield break;
                if ((b[p + 5] & 1) == 0) open.SetLength(0);
                for (int i = 0; i < segments; i++)
                {
                    int len = b[p + 27 + i];
                    if (at + len > b.Length) yield break;
                    open.Write(b, at, len);
                    at += len;
                    if (len == 255) continue;
                    yield return open.ToArray();
                    open.SetLength(0);
                }
                p = at;
            }
        }

        public static float[] Ogg(byte[] b, int from, double seconds, out int channels, out int rate)
        {
            using (IEnumerator<byte[]> p = Packets(b, from).GetEnumerator())
            {
                Need(p.MoveNext());
                byte[] id = p.Current;
                Need(id.Length >= 30 && id[0] == 1 && id[1] == 'v');
                channels = id[11];
                rate = BitConverter.ToInt32(id, 12);
                Need(p.MoveNext() && p.MoveNext());
                return new Vorbis(channels, rate, 1 << (id[28] & 15), 1 << (id[28] >> 4), p.Current, 0).Decode(Rest(p), seconds);
            }
        }

        static IEnumerable<byte[]> Rest(IEnumerator<byte[]> p) { while (p.MoveNext()) yield return p.Current; }
    }
}
