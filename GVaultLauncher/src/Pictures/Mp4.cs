using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GVault
{
    /// <summary>
    /// Turns pieces of a streamed video, or of its sound, into an ordinary MP4. Windows plays the pieces as they are, but
    /// cannot tell their length or go back to the start. The pictures are copied, not compressed again.
    /// </summary>
    public static class Mp4
    {
        class Sample { public uint Length, Size, Shift; public bool Key; }

        class Track
        {
            public byte[] Header;                                   // the "moov" of the stream
            public uint Length, Size, Flags;                        // defaults for pictures that do not say
            public readonly List<Sample> Samples = new List<Sample>();
            public readonly List<int> Chunks = new List<int>();     // pictures in each run
            public readonly List<ArraySegment<byte>> Data = new List<ArraySegment<byte>>();
        }

        static uint U32(byte[] b, int i) { return (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]); }

        static void Put(byte[] b, int i, uint v) { b[i] = (byte)(v >> 24); b[i + 1] = (byte)(v >> 16); b[i + 2] = (byte)(v >> 8); b[i + 3] = (byte)v; }

        static byte[] Ints(params uint[] v)
        {
            byte[] b = new byte[v.Length * 4];
            for (int i = 0; i < v.Length; i++) Put(b, i * 4, v[i]);
            return b;
        }

        static byte[] Box(string kind, params byte[][] parts)
        {
            byte[] b = new byte[8 + parts.Sum(p => p.Length)];
            Put(b, 0, (uint)b.Length);
            Encoding.ASCII.GetBytes(kind, 0, 4, b, 4);
            int at = 8;
            foreach (byte[] p in parts) { p.CopyTo(b, at); at += p.Length; }
            return b;
        }

        /// <summary>The boxes between two places: kind, start and end, header included.</summary>
        static IEnumerable<Tuple<string, int, int>> Boxes(byte[] b, int from, int to)
        {
            for (int i = from; i + 8 <= to; )
            {
                uint size = U32(b, i);
                if (size < 8 || size > to - i) throw new InvalidDataException("unexpected video data");
                yield return Tuple.Create(Encoding.ASCII.GetString(b, i + 4, 4), i, i + (int)size);
                i += (int)size;
            }
        }

        static byte[] Copy(byte[] b, int from, int to)
        {
            byte[] r = new byte[to - from];
            Buffer.BlockCopy(b, from, r, 0, r.Length);
            return r;
        }

        /// <summary>The first piece is the stream's header.</summary>
        public static void Join(IEnumerable<byte[]> pieces, Stream to)
        {
            Track t = new Track();
            foreach (byte[] b in pieces)
                foreach (Tuple<string, int, int> x in Boxes(b, 0, b.Length))
                {
                    if (x.Item1 == "moov") ReadHeader(t, Copy(b, x.Item2, x.Item3));
                    else if (x.Item1 == "moof") ReadFragment(t, b, x.Item2, x.Item3);
                }
            if (t.Header == null || t.Samples.Count == 0) throw new InvalidDataException("no pictures in the video");

            byte[] kind = Box("ftyp", Encoding.ASCII.GetBytes("isom"), Ints(512), Encoding.ASCII.GetBytes("isomiso2avc1mp41"));
            int start = kind.Length + Header(t, 0).Length + 8;      // the header is as long whatever the places in it
            byte[] head = Header(t, (uint)start);
            to.Write(kind, 0, kind.Length);
            to.Write(head, 0, head.Length);
            to.Write(Ints((uint)(8 + t.Data.Sum(d => (long)d.Count))), 0, 4);
            to.Write(Encoding.ASCII.GetBytes("mdat"), 0, 4);
            foreach (ArraySegment<byte> d in t.Data) to.Write(d.Array, d.Offset, d.Count);
        }

        // ---- Reading ----

        static void ReadHeader(Track t, byte[] moov)
        {
            if (Boxes(moov, 8, moov.Length).Count(x => x.Item1 == "trak") != 1) throw new InvalidDataException("expected one track");
            t.Header = moov;
            foreach (Tuple<string, int, int> x in Boxes(moov, 8, moov.Length).Where(x => x.Item1 == "mvex"))
                foreach (Tuple<string, int, int> y in Boxes(moov, x.Item2 + 8, x.Item3).Where(y => y.Item1 == "trex"))
                {
                    t.Length = U32(moov, y.Item2 + 20);
                    t.Size = U32(moov, y.Item2 + 24);
                    t.Flags = U32(moov, y.Item2 + 28);
                }
        }

        static void ReadFragment(Track t, byte[] b, int moof, int end)
        {
            foreach (Tuple<string, int, int> traf in Boxes(b, moof + 8, end).Where(x => x.Item1 == "traf"))
            {
                uint length = t.Length, size = t.Size, flags = t.Flags;
                foreach (Tuple<string, int, int> x in Boxes(b, traf.Item2 + 8, traf.Item3))
                {
                    uint has = U32(b, x.Item2 + 8) & 0xFFFFFF;
                    int i = x.Item2 + 12;
                    if (x.Item1 == "tfhd")
                    {
                        if ((has & 1) != 0) throw new InvalidDataException("unsupported video layout");
                        i += 4;
                        if ((has & 2) != 0) i += 4;
                        if ((has & 8) != 0) { length = U32(b, i); i += 4; }
                        if ((has & 16) != 0) { size = U32(b, i); i += 4; }
                        if ((has & 32) != 0) flags = U32(b, i);
                    }
                    else if (x.Item1 == "trun")
                    {
                        if ((has & 1) == 0) throw new InvalidDataException("unsupported video layout");
                        int count = (int)U32(b, i), data = moof + (int)U32(b, i + 4);
                        i += 8;
                        uint first = flags;
                        if ((has & 4) != 0) { first = U32(b, i); i += 4; }
                        long bytes = 0;
                        for (int n = 0; n < count; n++)
                        {
                            Sample s = new Sample { Length = length, Size = size };
                            uint f = n == 0 ? first : flags;
                            if ((has & 0x100) != 0) { s.Length = U32(b, i); i += 4; }
                            if ((has & 0x200) != 0) { s.Size = U32(b, i); i += 4; }
                            if ((has & 0x400) != 0) { f = U32(b, i); i += 4; }
                            if ((has & 0x800) != 0) { s.Shift = U32(b, i); i += 4; }
                            s.Key = (f & 0x10000) == 0;
                            bytes += s.Size;
                            t.Samples.Add(s);
                        }
                        if (data < 0 || data + bytes > b.Length) throw new InvalidDataException("video data is cut short");
                        t.Chunks.Add(count);
                        t.Data.Add(new ArraySegment<byte>(b, data, (int)bytes));
                    }
                }
            }
        }

        // ---- Writing ----

        /// <summary>The stream's own header with lengths filled in and an index in place of the empty one.</summary>
        static byte[] Header(Track t, uint start)
        {
            byte[] b = t.Header;
            uint movie = 0, media = 0, total = (uint)t.Samples.Sum(s => (long)s.Length);
            foreach (Tuple<string, int, int> x in All(b, 8, b.Length))
            {
                int skip = b[x.Item2 + 8] == 1 ? 28 : 20; // longer dates in version 1
                if (x.Item1 == "mvhd") movie = U32(b, x.Item2 + skip);
                if (x.Item1 == "mdhd") media = U32(b, x.Item2 + skip);
            }
            if (movie == 0 || media == 0) throw new InvalidDataException("no clock in the video");
            return Rebuild(t, "moov", 0, b.Length, start, (uint)((ulong)total * movie / media), total);
        }

        static readonly string[] Parents = { "moov", "trak", "mdia", "minf", "edts", "stbl" };

        static IEnumerable<Tuple<string, int, int>> All(byte[] b, int from, int to)
        {
            foreach (Tuple<string, int, int> x in Boxes(b, from, to))
            {
                yield return x;
                if (Parents.Contains(x.Item1)) foreach (Tuple<string, int, int> y in All(b, x.Item2 + 8, x.Item3)) yield return y;
            }
        }

        static byte[] Rebuild(Track t, string kind, int from, int to, uint start, uint movieLength, uint mediaLength)
        {
            byte[] b = t.Header;
            if (kind == "stbl")
            {
                Tuple<string, int, int> look = Boxes(b, from + 8, to).First(x => x.Item1 == "stsd");
                return Box("stbl", Copy(b, look.Item2, look.Item3), Index(t, start));
            }
            if (Parents.Contains(kind))
                return Box(kind, Boxes(b, from + 8, to).Where(x => x.Item1 != "mvex" && x.Item1 != "udta").Select(x => Rebuild(t, x.Item1, x.Item2, x.Item3, start, movieLength, mediaLength)).ToArray());

            byte[] r = Copy(b, from, to);
            bool wide = r.Length > 8 && r[8] == 1;
            // Where each box keeps its length. The upper half of a wide one stays zero.
            int at = kind == "mvhd" || kind == "mdhd" ? (wide ? 36 : 24) : kind == "tkhd" ? (wide ? 40 : 28) : kind == "elst" ? (wide ? 20 : 16) : 0;
            if (at > 0) Put(r, at, kind == "mdhd" ? mediaLength : movieLength);
            return r;
        }

        static byte[] Index(Track t, uint start)
        {
            List<uint> places = new List<uint>(), runs = new List<uint>();
            foreach (ArraySegment<byte> d in t.Data) { places.Add(start); start += (uint)d.Count; }
            for (int i = 0; i < t.Chunks.Count; i++) runs.AddRange(new[] { (uint)i + 1, (uint)t.Chunks[i], 1u });
            List<uint> keys = new List<uint>();
            for (int i = 0; i < t.Samples.Count; i++) if (t.Samples[i].Key) keys.Add((uint)i + 1);
            return Pack(
                Table("stts", Pairs(t.Samples.Select(s => s.Length)), 2), Table("ctts", Pairs(t.Samples.Select(s => s.Shift)), 2),
                Table("stss", keys, 1), Table("stsc", runs, 3),
                Box("stsz", Ints(0, 0, (uint)t.Samples.Count), Ints(t.Samples.Select(s => s.Size).ToArray())),
                Table("stco", places, 1));
        }

        static byte[] Pack(params byte[][] parts) { return parts.SelectMany(p => p).ToArray(); }

        static byte[] Table(string kind, List<uint> v, int width) { return Box(kind, Ints(0, (uint)(v.Count / width)), Ints(v.ToArray())); }

        /// <summary>5 5 5 7 becomes 3 5, 1 7.</summary>
        static List<uint> Pairs(IEnumerable<uint> values)
        {
            List<uint> r = new List<uint>();
            foreach (uint v in values)
                if (r.Count > 0 && r[r.Count - 1] == v) r[r.Count - 2]++;
                else { r.Add(1); r.Add(v); }
            return r;
        }
    }
}
