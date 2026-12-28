using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace GVault
{
    public class DiscInfo
    {
        public string Platform;
        public string Serial;
        public string Title;
        public byte[] Icon;
        public byte[] Background;
    }

    /// <summary>
    /// Works out which console a disc image belongs to by reading the disc itself, because
    /// .iso and .bin say nothing about the system. Also pulls out the artwork that
    /// PS3 and PSP discs carry.
    /// </summary>
    public class DiscImage : IDisposable
    {
        const int Sector = 2048;
        readonly FileStream file;
        int stride = Sector;
        int skip;

        // Compressed (CSO) images
        uint[] index;
        int blockSize;
        int align;
        int cachedBlock = -1;
        byte[] cached;

        DiscImage(string path)
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536);
        }

        public void Dispose() { file.Dispose(); }

        public static DiscInfo Probe(string path, bool withArt)
        {
            try
            {
                using (DiscImage d = new DiscImage(path)) return d.Identify(withArt);
            }
            catch (Exception e)
            {
                Log.Error("Reading disc " + path, e);
                return null;
            }
        }

        DiscInfo Identify(bool withArt)
        {
            byte[] head = Raw(0, 64);
            if (head.Length < 64) return null;
            if (Encoding.ASCII.GetString(head, 0, 4) == "CISO") OpenCompressed(head);

            byte[] start = Read(0, 64);
            if (start.Length == 64)
            {
                if (start[0x18] == 0x5D && start[0x19] == 0x1C && start[0x1A] == 0x9E && start[0x1B] == 0xA3)
                    return Nintendo("Wii", start);
                if (start[0x1C] == 0xC2 && start[0x1D] == 0x33 && start[0x1E] == 0x9F && start[0x1F] == 0x3D)
                    return Nintendo("GameCube", start);
            }

            // Original Xbox and 360 discs keep their own volume header at one of these places.
            foreach (long at in new long[] { 0x10000, 0x18310000, 0x2090000 + 0x10000, 0xFD90000 + 0x10000 })
            {
                byte[] m = Read(at, 20);
                if (m.Length == 20 && Encoding.ASCII.GetString(m) == "MICROSOFT*XBOX*MEDIA")
                    return new DiscInfo { Platform = at == 0x10000 || at == 0x18310000 ? "Xbox" : "Xbox 360" };
            }

            if (!FindIso9660()) return Sega();
            if (Find("PS3_GAME") != null)
                return Sony("PlayStation 3", "PS3_GAME/PARAM.SFO", "PS3_GAME/ICON0.PNG", "PS3_GAME/PIC1.PNG", withArt);
            if (Find("PSP_GAME") != null)
                return Sony("PSP", "PSP_GAME/PARAM.SFO", "PSP_GAME/ICON0.PNG", "PSP_GAME/PIC1.PNG", withArt);

            byte[] cnf = ReadFile("SYSTEM.CNF", 4096);
            if (cnf != null)
            {
                string text = Encoding.ASCII.GetString(cnf);
                DiscInfo info = new DiscInfo();
                info.Platform = text.IndexOf("BOOT2", StringComparison.OrdinalIgnoreCase) >= 0 ? "PlayStation 2" : "PlayStation";
                Match s = Regex.Match(text, @"([A-Z]{4})[_-](\d{3})\.?(\d{2})", RegexOptions.IgnoreCase);
                if (s.Success) info.Serial = s.Groups[1].Value.ToUpperInvariant() + "-" + s.Groups[2].Value + s.Groups[3].Value;
                return info;
            }
            return Sega();
        }

        DiscInfo Nintendo(string platform, byte[] start)
        {
            DiscInfo i = new DiscInfo();
            i.Platform = platform;
            i.Serial = Encoding.ASCII.GetString(start, 0, 6);
            return i;
        }

        DiscInfo Sega()
        {
            foreach (int offset in new[] { 0, 16 })
            {
                byte[] b = Raw(offset, 16);
                if (b.Length < 16) return null;
                string s = Encoding.ASCII.GetString(b);
                if (s.StartsWith("SEGA SEGAKATANA")) return new DiscInfo { Platform = "Dreamcast" };
                if (s.StartsWith("SEGA SEGASATURN")) return new DiscInfo { Platform = "Saturn" };
            }
            return null;
        }

        DiscInfo Sony(string platform, string sfo, string icon, string background, bool withArt)
        {
            DiscInfo i = new DiscInfo();
            i.Platform = platform;
            byte[] p = ReadFile(sfo, 65536);
            if (p != null)
            {
                Dictionary<string, string> v = Sfo.Parse(p);
                v.TryGetValue("TITLE", out i.Title);
                string id;
                if (v.TryGetValue("TITLE_ID", out id) || v.TryGetValue("DISC_ID", out id)) i.Serial = id;
            }
            if (withArt)
            {
                i.Icon = Png(ReadFile(icon, 8000000));
                i.Background = Png(ReadFile(background, 16000000));
            }
            return i;
        }

        static byte[] Png(byte[] b)
        {
            return b != null && b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 ? b : null;
        }

        // ---- ISO 9660 ----

        struct Entry { public long Lba; public int Size; public bool Dir; }

        bool FindIso9660()
        {
            int[][] layouts = index != null
                ? new[] { new[] { 2048, 0 } }
                : new[] { new[] { 2048, 0 }, new[] { 2352, 24 }, new[] { 2352, 16 }, new[] { 2336, 8 } };
            foreach (int[] l in layouts)
            {
                stride = l[0];
                skip = l[1];
                byte[] b = Sectors(16, 6);
                if (b.Length == 6 && Encoding.ASCII.GetString(b, 1, 5) == "CD001") return true;
            }
            stride = Sector;
            skip = 0;
            return false;
        }

        Entry? Find(string path)
        {
            byte[] pvd = Sectors(16, Sector);
            if (pvd.Length < Sector) return null;
            Entry at = new Entry { Lba = BitConverter.ToUInt32(pvd, 158), Size = BitConverter.ToInt32(pvd, 166), Dir = true };
            foreach (string part in path.Split('/'))
            {
                if (!at.Dir) return null;
                Entry? next = Child(at, part);
                if (next == null) return null;
                at = next.Value;
            }
            return at;
        }

        Entry? Child(Entry dir, string name)
        {
            if (dir.Size <= 0 || dir.Size > 4000000) return null;
            byte[] d = Sectors(dir.Lba, dir.Size);
            int i = 0;
            while (i + 33 < d.Length)
            {
                int len = d[i];
                if (len == 0) { i = (i / Sector + 1) * Sector; continue; }
                int n = d[i + 32];
                if (i + 33 + n > d.Length) break;
                string s = Encoding.ASCII.GetString(d, i + 33, n);
                int semi = s.IndexOf(';');
                if (semi >= 0) s = s.Substring(0, semi);
                if (string.Equals(s.TrimEnd('.'), name, StringComparison.OrdinalIgnoreCase))
                    return new Entry
                    {
                        Lba = BitConverter.ToUInt32(d, i + 2),
                        Size = BitConverter.ToInt32(d, i + 10),
                        Dir = (d[i + 25] & 2) != 0
                    };
                i += len;
            }
            return null;
        }

        byte[] ReadFile(string path, int max)
        {
            Entry? e = Find(path);
            if (e == null || e.Value.Dir || e.Value.Size <= 0 || e.Value.Size > max) return null;
            byte[] b = Sectors(e.Value.Lba, e.Value.Size);
            return b.Length == e.Value.Size ? b : null;
        }

        byte[] Sectors(long lba, int count)
        {
            if (stride == Sector && skip == 0) return Read(lba * Sector, count);
            byte[] r = new byte[count];
            int done = 0;
            while (done < count)
            {
                int n = Math.Min(Sector, count - done);
                byte[] s = Raw(lba * stride + skip, n);
                if (s.Length < n) { Array.Resize(ref r, done); return r; }
                Buffer.BlockCopy(s, 0, r, done, n);
                done += n;
                lba++;
            }
            return r;
        }

        // ---- Bytes ----

        byte[] Raw(long at, int count)
        {
            if (at < 0 || at >= file.Length) return new byte[0];
            file.Position = at;
            byte[] b = new byte[(int)Math.Min(count, file.Length - at)];
            int done = 0;
            while (done < b.Length)
            {
                int n = file.Read(b, done, b.Length - done);
                if (n <= 0) break;
                done += n;
            }
            return b;
        }

        byte[] Read(long at, int count)
        {
            if (index == null) return Raw(at, count);
            MemoryStream r = new MemoryStream();
            while (r.Length < count)
            {
                long block = at / blockSize;
                if (block >= index.Length - 1) break;
                byte[] b = Block((int)block);
                int from = (int)(at % blockSize);
                int n = Math.Min(count - (int)r.Length, b.Length - from);
                if (n <= 0) break;
                r.Write(b, from, n);
                at += n;
            }
            return r.ToArray();
        }

        void OpenCompressed(byte[] h)
        {
            long total = BitConverter.ToInt64(h, 8);
            int size = BitConverter.ToInt32(h, 16);
            if (size < 512 || size > 1048576 || total <= 0 || total / size > 8000000) return;
            int blocks = (int)((total + size - 1) / size);
            byte[] t = Raw(24, (blocks + 1) * 4);
            if (t.Length < (blocks + 1) * 4) return;
            blockSize = size;
            align = h[21];
            index = new uint[blocks + 1];
            Buffer.BlockCopy(t, 0, index, 0, t.Length);
        }

        byte[] Block(int n)
        {
            if (n == cachedBlock) return cached;
            bool plain = (index[n] & 0x80000000) != 0;
            long from = (long)(index[n] & 0x7FFFFFFF) << align;
            long to = (long)(index[n + 1] & 0x7FFFFFFF) << align;
            byte[] src = Raw(from, plain ? blockSize : (int)Math.Max(0, Math.Min(to - from, blockSize * 2)));
            if (!plain)
            {
                byte[] o = new byte[blockSize];
                int done = 0;
                using (DeflateStream z = new DeflateStream(new MemoryStream(src), CompressionMode.Decompress))
                {
                    int k;
                    while (done < o.Length && (k = z.Read(o, done, o.Length - done)) > 0) done += k;
                }
                Array.Resize(ref o, done);
                src = o;
            }
            cachedBlock = n;
            cached = src;
            return src;
        }
    }

    /// <summary>PARAM.SFO: the small key/value table Sony puts beside each game.</summary>
    public static class Sfo
    {
        public static Dictionary<string, string> Parse(byte[] b)
        {
            Dictionary<string, string> r = new Dictionary<string, string>();
            if (b.Length < 20 || b[1] != 'P' || b[2] != 'S' || b[3] != 'F') return r;
            int keys = BitConverter.ToInt32(b, 8), data = BitConverter.ToInt32(b, 12), count = BitConverter.ToInt32(b, 16);
            for (int i = 0; i < count && 36 + i * 16 <= b.Length; i++)
            {
                int e = 20 + i * 16;
                int k = keys + BitConverter.ToUInt16(b, e);
                int type = BitConverter.ToUInt16(b, e + 2);
                int len = BitConverter.ToInt32(b, e + 4);
                int at = data + BitConverter.ToInt32(b, e + 12);
                if (type == 0x0404 || k < 0 || k >= b.Length || len <= 0 || at < 0 || at + len > b.Length) continue;
                int end = Array.IndexOf(b, (byte)0, k);
                if (end < 0) continue;
                string value = Encoding.UTF8.GetString(b, at, len).TrimEnd('\0');
                r[Encoding.ASCII.GetString(b, k, end - k)] = Regex.Replace(value, @"\s+", " ").Trim();
            }
            return r;
        }
    }
}
