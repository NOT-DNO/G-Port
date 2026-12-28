using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GVault
{
    /// <summary>A Unity file with other files packed in it (UnityFS), read as if it were unpacked, one block at a time.</summary>
    public class UnityBundle : Stream
    {
        public class Node { public string Name; public long At, Size; }
        public readonly List<Node> Nodes = new List<Node>();

        readonly Stream file;
        readonly long[] from, to; // where each block starts, packed and unpacked
        readonly int[] how;
        readonly long length;
        byte[] block;
        int have = -1;

        public static bool Is(Stream s)
        {
            byte[] b = new byte[8];
            s.Position = 0;
            int n = s.Read(b, 0, 8);
            s.Position = 0;
            return n == 8 && Encoding.ASCII.GetString(b, 0, 7) == "UnityFS" && b[7] == 0;
        }

        static long Big(byte[] b, ref int at, int n) { long v = 0; while (n-- > 0) v = v << 8 | b[at++]; return v; }
        static string Text(byte[] b, ref int at) { int s = at; while (b[at] != 0) at++; return Encoding.UTF8.GetString(b, s, at++ - s); }

        public UnityBundle(Stream s)
        {
            file = s;
            byte[] h = Get(0, (int)Math.Min(256, s.Length));
            int at = 8, version = (int)Big(h, ref at, 4);
            Text(h, ref at);
            Text(h, ref at);
            Big(h, ref at, 8);
            int packed = (int)Big(h, ref at, 4), full = (int)Big(h, ref at, 4), flags = (int)Big(h, ref at, 4);
            long next = version >= 7 ? (at + 15) / 16 * 16 : at;
            bool last = (flags & 0x80) != 0;
            byte[] b = Unpack(Get(last ? s.Length - packed : next, packed), full, flags & 63);
            if (!last) next += packed;
            if ((flags & 0x200) != 0) next = (next + 15) / 16 * 16;
            at = 16;
            int n = (int)Big(b, ref at, 4);
            from = new long[n + 1]; to = new long[n + 1]; how = new int[n];
            from[0] = next;
            for (int i = 0; i < n; i++)
            {
                to[i + 1] = to[i] + Big(b, ref at, 4);
                from[i + 1] = from[i] + Big(b, ref at, 4);
                how[i] = (int)Big(b, ref at, 2) & 63;
            }
            length = to[n];
            for (n = (int)Big(b, ref at, 4); n > 0; n--)
            {
                Node x = new Node { At = Big(b, ref at, 8), Size = Big(b, ref at, 8) };
                at += 4;
                x.Name = Text(b, ref at);
                Nodes.Add(x);
            }
        }

        byte[] Get(long at, int n)
        {
            if (n < 0 || n > 64 << 20) throw new InvalidDataException("Unity block of " + n);
            byte[] b = new byte[n];
            file.Position = at;
            for (int got = 0; got < n; ) { int k = file.Read(b, got, n - got); if (k <= 0) throw new EndOfStreamException(); got += k; }
            return b;
        }

        static byte[] Unpack(byte[] b, int full, int how)
        {
            if (how == 0) return b;
            if ((how != 2 && how != 3) || full < 0 || full > 64 << 20) throw new NotSupportedException("Unity packing " + how);
            byte[] o = new byte[full];
            int i = 0, n = 0;
            while (i < b.Length)
            {
                int token = b[i++], len = token >> 4, v;
                if (len == 15) do { v = b[i++]; len += v; } while (v == 255);
                Buffer.BlockCopy(b, i, o, n, len);
                i += len;
                n += len;
                if (i >= b.Length) break;
                int back = b[i] | b[i + 1] << 8;
                i += 2;
                len = token & 15;
                if (len == 15) do { v = b[i++]; len += v; } while (v == 255);
                len += 4;
                if (back == 0 || back > n || n + len > full) throw new InvalidDataException("Damaged Unity block");
                if (back >= len) { Buffer.BlockCopy(o, n - back, o, n, len); n += len; }
                else while (len-- > 0) { o[n] = o[n - back]; n++; }
            }
            return o;
        }

        public override int Read(byte[] b, int offset, int count)
        {
            if (Position >= length || count <= 0) return 0;
            if (have < 0 || Position < to[have] || Position >= to[have + 1])
            {
                int i = Array.BinarySearch(to, Position);
                if (i < 0) i = ~i - 1;
                while (to[i + 1] == to[i]) i++;
                block = Unpack(Get(from[i], (int)(from[i + 1] - from[i])), (int)(to[i + 1] - to[i]), how[i]);
                have = i;
            }
            int n = (int)Math.Min(count, to[have + 1] - Position);
            Buffer.BlockCopy(block, (int)(Position - to[have]), b, offset, n);
            Position += n;
            return n;
        }

        public override long Position { get; set; }
        public override long Length { get { return length; } }
        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin w) { return Position = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? Position + o : length + o; }
        public override void SetLength(long v) { throw new NotSupportedException(); }
        public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
    }
}