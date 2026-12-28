using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GVault
{
    /// <summary>
    /// Finds a game's main menu song in the game's own files: loose music, and what Unreal, Unity, FMOD and Enfusion pack away.
    /// The game's files are only read. What is kept is where the song is; it is unpacked to a temp file when it is played.
    /// </summary>
    public static class MenuSongs
    {
        /// <summary>This or more is a menu song by its name. Less is just some music of the game.</summary>
        public const int Sure = 60;
        const double Longest = 130;

        /// <summary>One sound in one file. A song may have several that play together.</summary>
        class Part
        {
            public string Kind, File, Extra = "";
            public long Total, At, Size;
            public override string ToString() { return string.Join("\t", Kind, File, Total, At, Size, Extra); }
            public static Part From(string s)
            {
                string[] p = s.Split('\t');
                return new Part { Kind = p[0], File = p[1], Total = long.Parse(p[2]), At = long.Parse(p[3]), Size = long.Parse(p[4]), Extra = p[5] };
            }
        }

        class Song { public string Name, Path; public int Score; public long Size; public List<Part> Parts = new List<Part>(); }

        // ---- By its name ----

        static string Words(string s)
        {
            s = Regex.Replace(s ?? "", "([a-z0-9])([A-Z])", "$1 $2");
            return Regex.Replace(s, "[^A-Za-z0-9]+", " ").Trim().ToLowerInvariant();
        }

        /// <summary>How likely this is the main menu's song, 0 to 105.</summary>
        public static int Score(string path)
        {
            string[] p = path.Replace('\\', '/').Split('/');
            string name = Words(Path.GetFileNameWithoutExtension(p[p.Length - 1])), place = Words(string.Join(" ", p.Take(p.Length - 1).Skip(Math.Max(0, p.Length - 5)))), all = place + " " + name;
            if (Regex.IsMatch(name, @"\b(click|select|hover|button|confirm|cancel|back|stinger|sting|sfx|voice|vo|whoosh|open|close|ui|focus testing|test|pause|credits?|combat|battle|boss|death|victory|game over|transition)\b")) return 0;
            int main = Regex.IsMatch(all, @"\bmain ?menu\b") ? 5 : 0;
            if (Regex.IsMatch(name, @"\bmain ?(menu|theme|title)\b|\btitle ?(screen|theme|music|loop|song|bgm)\b|\bmenu ?(music|theme|bgm|song|loop|ost|mus)\b|\b(theme|music|bgm|song|mus|mx|ost) ?(main ?)?(menu|title)\b|^(theme|title)$")) return 100 + main;
            bool music = Regex.IsMatch(all, @"\b(music|mus|mx|bgm|songs?|theme|ost|soundtrack|loop|tracks?|score)\b");
            if (music && Regex.IsMatch(name, @"\b(menu|title|frontend|front end)\b")) return 90 + main;
            if (music && Regex.IsMatch(place, @"\b(main ?menu|title ?screen|frontend)\b")) return 75;
            if (music && Regex.IsMatch(name, @"\btheme\b")) return 65;
            return Regex.IsMatch(place, @"\b(music|bgm|soundtrack|ost)\b|audio background$") || Regex.IsMatch(name, @"\b(music|bgm)\b") ? 30 : 0;
        }

        // ---- Looking ----

        /// <summary>The best song that really plays, or null. The score tells how sure it is.</summary>
        public static MusicTrack Find(string folder, out int score)
        {
            score = 0;
            List<Song> songs = new List<Song>();
            List<string> files = Files(folder);
            bool unity = files.Any(x => x.EndsWith("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase));
            long left = 4L << 30; // enough for nearly every game, without reading a disk for minutes
            foreach (string f in files.OrderByDescending(x => Regex.IsMatch(Path.GetFileName(x), "music|audio|sound|menu|bgm|theme|^resources|^data.unity3d|^sharedassets0", RegexOptions.IgnoreCase)))
            {
                try
                {
                    switch (Path.GetExtension(f).ToLowerInvariant())
                    {
                        case ".mp3": case ".m4a": case ".wav": case ".wma": case ".flac": case ".ogg": Loose(f, folder, songs); break;
                        case ".pak": if (!Unreal(f, songs)) Enfusion(f, songs); break;
                        case ".assets": case "": case ".unity3d": case ".bundle": case ".assetbundle": case ".ab": if (unity && (left -= new FileInfo(f).Length) > 0) Unity(f, songs); break;
                        case ".bank": case ".fsb": Fmod(f, songs); break;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (NotSupportedException) { } // packed in a way we cannot read
                catch (Exception e) { Log.Error("Looking for music in " + Path.GetFileName(f), e); } // a kind we do not know
            }
            foreach (Song s in Together(songs).OrderByDescending(x => x.Score).ThenByDescending(x => x.Size).Take(8))
                try
                {
                    int channels, rate;
                    if (s.Parts[0].Kind != "file")
                    {
                        float[] heard = Unpack(s.Parts, 24, files, out channels, out rate);
                        if (heard.Length < 20.0 * rate * channels || heard.Max(v => Math.Abs(v)) < 0.02) continue; // a short sound, or silence
                    }
                    score = s.Score;
                    return new MusicTrack { Name = s.Name, Url = s.Parts[0].Kind == "file" ? s.Parts[0].File : "inside:" + string.Join("\n", s.Parts) };
                }
                catch (Exception e) { Log.Write("Music in " + s.Path + " cannot be read: " + e.Message); }
            return null;
        }

        static List<string> Files(string folder)
        {
            List<string> all = new List<string>();
            Stack<string> dirs = new Stack<string>();
            dirs.Push(folder);
            while (dirs.Count > 0 && all.Count < 60000)
                try
                {
                    string d = dirs.Pop();
                    all.AddRange(Directory.EnumerateFiles(d));
                    foreach (string s in Directory.EnumerateDirectories(d)) dirs.Push(s);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            return all;
        }

        static void Add(List<Song> to, string path, Part p)
        {
            int score = Score(path);
            if (score == 0) return;
            string name = Regex.Replace(Path.GetFileNameWithoutExtension(path), "^(SW|S|A|SFX|MUS|MX|BGM)_", "");
            name = Regex.Replace(Regex.Replace(name, "([a-z])([A-Z])", "$1 $2"), "[_ ]+", " ").Trim();
            to.Add(new Song { Name = name, Path = path, Score = score, Size = p.Size, Parts = { p } });
        }

        /// <summary>Layers of one song, which the game plays at the same time, become one.</summary>
        static IEnumerable<Song> Together(List<Song> songs)
        {
            Regex layer = new Regex(@"[_ -]*(stem|layer).*$", RegexOptions.IgnoreCase);
            foreach (IGrouping<string, Song> g in songs.GroupBy(s => layer.Replace(s.Path, "\n") + s.Parts[0].Kind, StringComparer.OrdinalIgnoreCase))
            {
                Song first = g.First();
                if (!layer.IsMatch(first.Path)) { foreach (Song s in g) yield return s; continue; }
                yield return new Song { Name = layer.Replace(first.Name, ""), Path = first.Path, Score = g.Max(s => s.Score), Size = g.Sum(s => s.Size), Parts = g.SelectMany(s => s.Parts).Take(8).ToList() };
            }
        }

        static FileStream Open(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16); }

        static byte[] Bytes(Stream s, long at, long size)
        {
            if (at < 0 || size < 0 || size > 400 << 20 || at + size > s.Length) throw new InvalidDataException("Outside the file");
            byte[] b = new byte[size];
            s.Position = at;
            for (int got = 0; got < b.Length; ) { int n = s.Read(b, got, b.Length - got); if (n <= 0) throw new EndOfStreamException(); got += n; }
            return b;
        }

        static void Loose(string f, string folder, List<Song> to)
        {
            long size = new FileInfo(f).Length;
            if (size < 300000) return;
            Add(to, f.Substring(folder.Length), new Part { Kind = f.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? "ogg" : "file", File = f, Total = size, Size = size });
        }

        // ---- Unreal: .pak ----

        class Reader
        {
            public byte[] B;
            public int At;
            public int Int() { At += 4; return BitConverter.ToInt32(B, At - 4); }
            public long Long() { At += 8; return BitConverter.ToInt64(B, At - 8); }
            public string Text()
            {
                int n = Int();
                if (n == 0) return "";
                if (Math.Abs((long)n) > 4000) throw new InvalidDataException("A name is too long");
                string s = n > 0 ? Encoding.UTF8.GetString(B, At, n - 1) : Encoding.Unicode.GetString(B, At, -n * 2 - 2);
                At += n > 0 ? n : -n * 2;
                return s;
            }
        }

        static bool Unreal(string f, List<Song> to)
        {
            using (FileStream s = Open(f))
            {
                if (s.Length < 300) return false;
                byte[] end = Bytes(s, s.Length - 300, 300);
                int m = 256;
                while (m >= 0 && BitConverter.ToUInt32(end, m) != 0x5A6F12E1) m--;
                if (m < 0) return false;
                int version = BitConverter.ToInt32(end, m + 4);
                if (version >= 4 && m > 0 && end[m - 1] == 1) return true; // locked
                List<string> packing = new List<string> { "" };
                if (version >= 8) for (int i = m + 44; i + 32 <= end.Length; i += 32) packing.Add(Encoding.ASCII.GetString(end, i, 32).TrimEnd('\0'));
                Reader r = new Reader { B = Bytes(s, BitConverter.ToInt64(end, m + 8), BitConverter.ToInt64(end, m + 16)) };
                r.Text(); // where it is mounted
                int count = r.Int();
                Action<string, long, long, string> found = (name, at, size, extra) =>
                {
                    if (size < 60000 || extra == null || !Regex.IsMatch(name, @"\.(uasset|uexp|ubulk|ogg|wem)$", RegexOptions.IgnoreCase)) return;
                    if (Score(name) > 0) Add(to, name, new Part { Kind = "ogg", File = f, Total = s.Length, At = at, Size = size, Extra = extra });
                };
                if (version >= 10) { Newer(s, r, packing, found); return true; }
                for (int i = 0; i < count; i++)
                {
                    string name = r.Text();
                    long at = r.Long(), size = r.Long(), full = r.Long();
                    int how = version == 8 && packing.Count == 5 ? r.B[r.At++] : r.Int();
                    if (version <= 1) r.Long();
                    r.At += 20;
                    string extra = "";
                    int blocks = 0, from = r.At;
                    if (version >= 3)
                    {
                        if (how != 0) { blocks = r.Int(); from = r.At; r.At += blocks * 16; }
                        bool locked = (r.B[r.At++] & 1) != 0;
                        int block = r.Int();
                        if (locked) extra = null;
                        else if (how != 0)
                        {
                            bool zlib = version < 8 ? how == 1 : how < packing.Count && packing[how] == "Zlib";
                            extra = !zlib ? null : string.Join(",", Enumerable.Range(0, blocks).Select(k => (BitConverter.ToInt64(r.B, from + k * 16) + (version >= 5 ? at : 0)) + "-" + (BitConverter.ToInt64(r.B, from + k * 16 + 8) + (version >= 5 ? at : 0))));
                        }
                    }
                    found(name, at, extra == "" ? size + 53 : full, extra);
                }
                return true;
            }
        }

        /// <summary>Version 10 and later: folders and names in one list, places packed into bits in another.</summary>
        static void Newer(FileStream s, Reader r, List<string> packing, Action<string, long, long, string> found)
        {
            r.Long();
            if (r.Int() != 0) r.At += 36;
            if (r.Int() == 0) return; // no names kept
            long at = r.Long(), size = r.Long();
            r.At += 20;
            int places = r.Int(), start = r.At;
            Reader d = new Reader { B = Bytes(s, at, size) };
            for (int dirs = d.Int(); dirs > 0; dirs--)
            {
                string dir = d.Text();
                for (int n = d.Int(); n > 0; n--)
                {
                    string name = dir + d.Text();
                    int where = d.Int();
                    if (where < 0 || where + 4 > places) continue;
                    Reader e = new Reader { B = r.B, At = start + where };
                    uint bits = (uint)e.Int();
                    int block = (int)(bits & 0x3F), how = (int)(bits >> 23 & 0x3F), blocks = (int)(bits >> 6 & 0xFFFF);
                    block = block == 0x3F ? e.Int() : block << 11;
                    long pos = (bits & 0x80000000) != 0 ? (uint)e.Int() : e.Long(), full = (bits & 0x40000000) != 0 ? (uint)e.Int() : e.Long(), packed = full;
                    if (how != 0) packed = (bits & 0x20000000) != 0 ? (uint)e.Int() : e.Long();
                    string extra = "";
                    if ((bits & 0x400000) != 0) extra = null;
                    else if (how != 0)
                    {
                        if (how >= packing.Count || packing[how] != "Zlib") extra = null;
                        else
                        {
                            long p = pos + 53 + 4 + 16 * blocks;
                            List<string> l = new List<string>();
                            for (int i = 0; i < blocks; i++) { long len = blocks == 1 ? packed : (uint)e.Int(); l.Add(p + "-" + (p + len)); p += len; }
                            extra = string.Join(",", l);
                        }
                    }
                    found(name, pos, extra == "" ? full + 53 : full, extra);
                }
            }
        }

        // ---- Enfusion (Arma Reforger, DayZ): also .pak ----

        static uint Big(byte[] b, int at) { return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]); }

        static void Enfusion(string f, List<Song> to)
        {
            using (FileStream s = Open(f))
            {
                byte[] h = Bytes(s, 0, 12);
                if (Encoding.ASCII.GetString(h, 0, 4) != "FORM" || Encoding.ASCII.GetString(h, 8, 4) != "PAC1") return;
                for (long at = 12; at + 8 < s.Length; )
                {
                    h = Bytes(s, at, 8);
                    uint size = Big(h, 4);
                    at += 8;
                    if (Encoding.ASCII.GetString(h, 0, 4) == "FILE") { Tree(new Reader { B = Bytes(s, at, size) }, "", f, s.Length, to); return; }
                    at += size;
                }
            }
        }

        static void Tree(Reader r, string path, string f, long total, List<Song> to)
        {
            bool folder = r.B[r.At++] == 0;
            int n = r.B[r.At++];
            path += "/" + Encoding.UTF8.GetString(r.B, r.At, n);
            r.At += n;
            if (folder) { for (int c = r.Int(); c > 0; c--) Tree(r, path, f, total, to); return; }
            long at = (uint)r.Int(), packed = (uint)r.Int(), full = (uint)r.Int();
            r.Int();
            int how = r.Int();
            r.Int();
            string kind = path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? "wav" : path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? "ogg" : null;
            if (kind != null && full > 100000) Add(to, path, new Part { Kind = kind, File = f, Total = total, At = at, Size = packed == full ? full : packed, Extra = packed == full ? "" : at + "-" + (at + packed) });
        }

        // ---- Unity ----

        /// <summary>
        /// A sound in Unity's files is its name, 32 bytes of facts, and the name of the ".resource" file with place and size in it.
        /// So those names lead to all sounds, whatever the version.
        /// </summary>
        static void Unity(string f, List<Song> to)
        {
            using (FileStream s = Open(f))
            {
                if (s.Length < 200) return;
                Func<string, Part> beside = name =>
                {
                    FileInfo i = new FileInfo(Path.Combine(Path.GetDirectoryName(f), name));
                    return i.Exists ? new Part { Kind = "fsb", File = i.FullName, Total = i.Length } : null;
                };
                if (!UnityBundle.Is(s))
                {
                    Scan(s, 0, s.Length, to, beside);
                    return;
                }
                UnityBundle all = new UnityBundle(s);
                foreach (UnityBundle.Node n in all.Nodes)
                    if (!Regex.IsMatch(n.Name, @"\.res(S|ource)$", RegexOptions.IgnoreCase))
                        Scan(all, n.At, n.Size, to, name =>
                        {
                            UnityBundle.Node r = all.Nodes.FirstOrDefault(x => x.Name == name);
                            return r == null ? beside(name) : new Part { Kind = "ufs", File = f, Total = s.Length, At = r.At };
                        });
            }
        }

        static void Scan(Stream s, long begin, long length, List<Song> to, Func<string, Part> place)
        {
            {
                const int step = 4 << 20, over = 4096;
                byte[] mark = Encoding.ASCII.GetBytes(".resource"), b = new byte[Math.Min(step, length) + over];
                for (long from = begin; from < begin + length; from += step)
                {
                    s.Position = from;
                    int n = 0, got;
                    while (n < b.Length && (got = s.Read(b, n, b.Length - n)) > 0) n += got;
                    for (int i = 0; i < n - 40; i++)
                    {
                        i = Array.IndexOf(b, (byte)'.', i, n - 40 - i);
                        if (i < 0) break;
                        int k = 1;
                        while (k < mark.Length && b[i + k] == mark[k]) k++;
                        if (k == mark.Length && i < step + 512) Clip(b, i + k, to, place);
                    }
                }
            }
        }

        static void Clip(byte[] b, int end, List<Song> to, Func<string, Part> place)
        {
            int start = end;
            while (start > 4 && b[start - 1] >= 32 && b[start - 1] < 127 && end - start < 200) start--;
            // The first letter may be preceded by a length that looks like a letter too.
            for (int p = start; p < end - 9; p++)
            {
                if (p < 4 || BitConverter.ToInt32(b, p - 4) != end - p) continue;
                int facts = p - 4 - 32, after = end + (4 - (end - p) % 4) % 4;
                if (facts < 8) return;
                for (int len = 1; len < 200 && facts - (len + 3) / 4 * 4 - 4 >= 0; len++)
                {
                    int at = facts - (len + 3) / 4 * 4;
                    if (BitConverter.ToInt32(b, at - 4) != len) continue;
                    string name = Encoding.UTF8.GetString(b, at, len);
                    if (name.Any(char.IsControl)) continue;
                    float seconds = BitConverter.ToSingle(b, facts + 16);
                    if (!(seconds > 20 && seconds < 3600) || Score(name) == 0) return;
                    Part found = place(Encoding.ASCII.GetString(b, p, end - p).Split((char)47).Last());
                    if (found == null) return;
                    found.At += BitConverter.ToInt64(b, after);
                    found.Size = BitConverter.ToInt64(b, after + 8);
                    found.Extra = "0";
                    Add(to, name, found);
                    return;
                }
                return;
            }
        }

        // ---- FMOD ----

        static void Fmod(string f, List<Song> to)
        {
            using (FileStream s = Open(f))
            {
                byte[] head = Bytes(s, 0, Math.Min(s.Length, 4 << 20));
                int at = 0;
                while (at + 60 < head.Length && !(head[at] == 'F' && head[at + 1] == 'S' && head[at + 2] == 'B' && head[at + 3] == '5')) at++;
                if (at + 60 >= head.Length) return;
                int count = BitConverter.ToInt32(head, at + 8), facts = BitConverter.ToInt32(head, at + 12), names = BitConverter.ToInt32(head, at + 16), first = at + (BitConverter.ToInt32(head, at + 4) == 0 ? 64 : 60) + facts;
                long size = (long)first - at + names + BitConverter.ToUInt32(head, at + 20);
                if (names == 0 || first + names > head.Length) return;
                for (int i = 0; i < count; i++)
                {
                    int p = first + BitConverter.ToInt32(head, first + i * 4), e = p;
                    while (e < first + names && head[e] != 0) e++;
                    Add(to, Path.GetFileNameWithoutExtension(f) + "/" + Encoding.UTF8.GetString(head, p, e - p), new Part { Kind = "fsb", File = f, Total = s.Length, At = at, Size = size, Extra = i.ToString() });
                }
            }
        }

        static readonly int[] Rates = { 4000, 8000, 11000, 11025, 16000, 22050, 24000, 32000, 44100, 48000, 96000 };

        static float[] Bank(Stream s, Part p, double seconds, List<string> files, out int channels, out int rate)
        {
            byte[] h = Bytes(s, p.At, 60);
            if (Encoding.ASCII.GetString(h, 0, 4) != "FSB5") throw new InvalidDataException("No FSB5");
            int count = BitConverter.ToInt32(h, 8), facts = BitConverter.ToInt32(h, 12), names = BitConverter.ToInt32(h, 16), mode = BitConverter.ToInt32(h, 24), wanted = int.Parse(p.Extra);
            long data = p.At + (BitConverter.ToInt32(h, 4) == 0 ? 64 : 60);
            byte[] b = Bytes(s, data, facts);
            data += facts + names;
            long from = 0, to = BitConverter.ToUInt32(h, 20);
            uint setup = 0;
            channels = rate = 0;
            for (int i = 0, at = 0; i < count && i <= wanted + 1; i++)
            {
                ulong v = BitConverter.ToUInt64(b, at);
                at += 8;
                long place = (long)(v >> 7 & 0x7FFFFFF) << 5;
                if (i == wanted + 1) { to = place; break; }
                from = place;
                channels = new[] { 1, 2, 6, 8 }[(int)(v >> 5 & 3)];
                rate = Rates[Math.Min(Rates.Length - 1, (int)(v >> 1 & 15))];
                for (bool more = (v & 1) != 0; more; )
                {
                    uint c = BitConverter.ToUInt32(b, at);
                    int size = (int)(c >> 1 & 0xFFFFFF), kind = (int)(c >> 25);
                    at += 4;
                    more = (c & 1) != 0;
                    if (kind == 1) channels = b[at];
                    if (kind == 2) rate = BitConverter.ToInt32(b, at);
                    if (kind == 11) setup = BitConverter.ToUInt32(b, at);
                    at += size;
                }
            }
            byte[] sound = Bytes(s, data + from, Math.Min(to - from, s.Length - data - from));
            if (mode == 2) return Numbers(sound, 0, sound.Length, seconds, channels, rate, 16);
            if (mode != 15) throw new InvalidDataException("Sound of kind " + mode);
            return Tables(files, setup, channels, rate).Decode(Sized(sound), seconds);
        }

        static IEnumerable<byte[]> Sized(byte[] b)
        {
            for (int p = 0; p + 2 <= b.Length; )
            {
                int n = BitConverter.ToUInt16(b, p);
                p += 2;
                if (n == 0 || n == 0xFFFF || p + n > b.Length) yield break;
                byte[] one = new byte[n];
                Array.Copy(b, p, one, 0, n);
                yield return one;
                p += n;
            }
        }

        /// <summary>FMOD leaves the decoder's tables out of the sound and keeps them in its own program file, which comes with the game.</summary>
        static Vorbis Tables(List<string> files, uint wanted, int channels, int rate)
        {
            foreach (string f in files.Where(x => Regex.IsMatch(Path.GetFileName(x), @"^(UnityPlayer|fmod.*)\.dll$", RegexOptions.IgnoreCase)))
            {
                byte[] b = File.ReadAllBytes(f), mark = Encoding.ASCII.GetBytes("vorbis");
                for (int i = Array.IndexOf(b, (byte)5); i >= 0 && i + 20 < b.Length; i = Array.IndexOf(b, (byte)5, i + 1))
                {
                    int k = 0;
                    while (k < 6 && b[i + 1 + k] == mark[k]) k++;
                    if (k < 6 || b[i + 8] != 'B' || b[i + 9] != 'C' || b[i + 10] != 'V') continue;
                    try
                    {
                        Vorbis v = new Vorbis(channels, rate, 256, 2048, b, i);
                        if (Crc(b, i, v.SetupLength) == wanted) return v;
                    }
                    catch (InvalidDataException) { } // for another number of channels
                }
            }
            throw new InvalidDataException("No tables " + wanted.ToString("x"));
        }

        static uint Crc(byte[] b, int at, int n)
        {
            uint r = 0xFFFFFFFF;
            for (int i = 0; i < n; i++) { r ^= b[at + i]; for (int k = 0; k < 8; k++) r = (r & 1) != 0 ? r >> 1 ^ 0xEDB88320 : r >> 1; }
            return ~r;
        }

        // ---- Unpacking ----

        static float[] Numbers(byte[] b, int at, int size, double seconds, int channels, int rate, int bits)
        {
            int wide = bits / 8, n = (int)Math.Min(Math.Min(size, b.Length - at) / wide, (long)(seconds * rate) * channels);
            float[] o = new float[n];
            for (int i = 0; i < n; i++, at += wide) o[i] = wide == 2 ? BitConverter.ToInt16(b, at) / 32768f : (b[at] << 8 | b[at + 1] << 16 | b[at + 2] << 24) / 2147483648f;
            return o;
        }

        static float[] Wave(byte[] b, double seconds, out int channels, out int rate)
        {
            if (b.Length < 12 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF") throw new InvalidDataException("No RIFF");
            channels = rate = 0;
            int bits = 0, kind = 0;
            for (int at = 12; at + 8 <= b.Length; )
            {
                string id = Encoding.ASCII.GetString(b, at, 4);
                long size = BitConverter.ToUInt32(b, at + 4);
                at += 8;
                if (id == "fmt ")
                {
                    kind = BitConverter.ToUInt16(b, at);
                    channels = BitConverter.ToUInt16(b, at + 2);
                    rate = BitConverter.ToInt32(b, at + 4);
                    bits = BitConverter.ToUInt16(b, at + 14);
                    if (kind == 0xFFFE && size >= 26) kind = BitConverter.ToUInt16(b, at + 24);
                }
                if (id == "data")
                {
                    if (kind != 1 || (bits != 16 && bits != 24)) throw new InvalidDataException("Wave of kind " + kind + ", " + bits + " bits");
                    return Numbers(b, at, (int)Math.Min(size, int.MaxValue), seconds, channels, rate, bits);
                }
                at = (int)Math.Min(int.MaxValue - 16, at + size + (size & 1));
            }
            throw new InvalidDataException("No sound in it");
        }

        static byte[] Whole(Stream s, Part p)
        {
            if (p.Extra == "") return Bytes(s, p.At, Math.Min(p.Size, s.Length - p.At));
            MemoryStream all = new MemoryStream();
            foreach (string block in p.Extra.Split(','))
            {
                string[] e = block.Split('-');
                long from = long.Parse(e[0]), to = long.Parse(e[1]);
                using (DeflateStream d = new DeflateStream(new MemoryStream(Bytes(s, from + 2, to - from - 2)), CompressionMode.Decompress)) d.CopyTo(all);
            }
            return all.ToArray();
        }

        static float[] Unpack(List<Part> parts, double seconds, List<string> files, out int channels, out int rate)
        {
            float[] mix = null;
            channels = rate = 0;
            foreach (Part p in parts)
                using (FileStream f = Open(p.File))
                {
                    if (f.Length != p.Total) throw new FileNotFoundException("The game was updated");
                    Stream s = p.Kind == "ufs" ? (Stream)new UnityBundle(f) : f;
                    int c, r;
                    float[] one;
                    if (p.Kind == "fsb" || p.Kind == "ufs") one = Bank(s, p, seconds, files, out c, out r);
                    else
                    {
                        byte[] b = Whole(s, p);
                        if (p.Kind == "wav") one = Wave(b, seconds, out c, out r);
                        else
                        {
                            int at = 0;
                            while (at + 40 < b.Length && !(b[at] == 'O' && b[at + 1] == 'g' && b[at + 2] == 'g' && b[at + 3] == 'S')) at++;
                            one = Vorbis.Ogg(b, at, seconds, out c, out r);
                        }
                    }
                    if (mix == null) { mix = one; channels = c; rate = r; continue; }
                    if (c != channels || r != rate) continue;
                    if (one.Length > mix.Length) { float[] t = mix; mix = one; one = t; }
                    for (int i = 0; i < one.Length; i++) mix[i] += one[i];
                }
            return mix;
        }

        /// <summary>Writes the song as a file Windows can play. Two channels at most, with a soft end where it is cut.</summary>
        public static void Save(string url, string folder, string to)
        {
            int channels, rate;
            float[] x = Unpack(url.Substring(7).Split('\n').Select(Part.From).ToList(), Longest, Directory.Exists(folder) ? Files(folder) : new List<string>(), out channels, out rate);
            int wide = Math.Min(2, channels), n = x.Length / channels, soft = Math.Min(n, rate * 3);
            float top = 0.001f;
            foreach (float v in x) top = Math.Max(top, Math.Abs(v));
            float gain = Math.Min(4, 0.89f / top); // songs differ much in loudness, and layers together may be too loud
            bool cut = n >= (long)(Longest * rate) - 1;
            using (BinaryWriter w = new BinaryWriter(File.Create(to)))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * wide * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
                w.Write((short)1); w.Write((short)wide); w.Write(rate); w.Write(rate * wide * 2); w.Write((short)(wide * 2)); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * wide * 2);
                for (int i = 0; i < n; i++)
                {
                    float g = gain * (cut && i > n - soft ? (n - i) / (float)soft : 1);
                    for (int c = 0; c < wide; c++) w.Write((short)(Math.Max(-1, Math.Min(1, x[i * channels + c] * g)) * 32767));
                }
            }
        }
    }
}
