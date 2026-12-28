using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace GVault
{
    /// <summary>Reads a song, of any kind Windows knows, as 44.1 kHz stereo. Used by one thread at a time, never by the window's.</summary>
    sealed class SongFile : IDisposable
    {
        public const int Rate = 44100;
        const int Stream = unchecked((int)0xFFFFFFFD);

        IMFSourceReader reader;
        int rate, channels;
        double carry; // where the next sample lies between two of another rate
        byte[] raw = new byte[0];
        static bool started;
        static readonly object starting = new object();

        /// <param name="memory">The song itself, when it is in no file.</param>
        public SongFile(string path, byte[] memory = null)
        {
            lock (starting) if (!started) { Marshal.ThrowExceptionForHR(MFStartup(0x20070, 0)); started = true; }
            if (memory == null) Marshal.ThrowExceptionForHR(MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader));
            else
            {
                IntPtr s = SHCreateMemStream(memory, memory.Length), b = IntPtr.Zero;
                if (s == IntPtr.Zero) throw new OutOfMemoryException();
                try
                {
                    Marshal.ThrowExceptionForHR(MFCreateMFByteStreamOnStream(s, out b));
                    Marshal.ThrowExceptionForHR(MFCreateSourceReaderFromByteStream(b, IntPtr.Zero, out reader));
                }
                finally { if (b != IntPtr.Zero) Marshal.Release(b); Marshal.Release(s); }
            }
            try
            {
                reader.SetStreamSelection(unchecked((int)0xFFFFFFFE), false);
                reader.SetStreamSelection(Stream, true);
                if (!Ask(true) && !Ask(false)) throw new IOException("No way to read " + path);
                Learn();
            }
            catch { Dispose(); throw; }
        }

        bool Ask(bool all)
        {
            IMFMediaType t;
            Marshal.ThrowExceptionForHR(MFCreateMediaType(out t));
            try
            {
                Put(t, "48eba18e-f8c9-4687-bf11-0a74c9f96a8f", new Guid("73647561-0000-0010-8000-00aa00389b71"));
                Put(t, "f7e34c9a-42e8-4714-b74b-cb29d72c35e5", new Guid("00000001-0000-0010-8000-00aa00389b71"));
                Put(t, "f2deb57f-40fa-4764-aa33-ed4f2d1ff669", 16);
                if (all)
                {
                    Put(t, "37e48bf5-645e-4c5b-89de-ada9e29b696a", 2);
                    Put(t, "5faeeae7-0290-4c31-9e8a-c534f68d9dba", Rate);
                    Put(t, "322de230-9eeb-43bd-ab7a-ff412251541d", 4);
                    Put(t, "1aab75c8-cfef-451c-ab95-ac034b8e1731", Rate * 4);
                }
                return reader.SetCurrentMediaType(Stream, IntPtr.Zero, t) >= 0;
            }
            finally { Marshal.ReleaseComObject(t); }
        }

        static void Put(IMFMediaType t, string key, int v) { Guid k = new Guid(key); t.SetUINT32(ref k, v); }
        static void Put(IMFMediaType t, string key, Guid v) { Guid k = new Guid(key); t.SetGUID(ref k, ref v); }

        void Learn()
        {
            IMFMediaType t;
            Marshal.ThrowExceptionForHR(reader.GetCurrentMediaType(Stream, out t));
            Guid r = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), c = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
            t.GetUINT32(ref r, out rate);
            t.GetUINT32(ref c, out channels);
            Marshal.ReleaseComObject(t);
            if (rate < 1000 || channels < 1) throw new IOException("Not a sound");
        }

        /// <summary>Goes near to this place. The time of the next piece says where it really is.</summary>
        public void Seek(double seconds)
        {
            PropVariant v = new PropVariant { Type = 20, Value = (long)(seconds * 1e7) };
            Guid none = Guid.Empty;
            reader.SetCurrentPosition(ref none, ref v); // if it cannot, the sound before it is read and let go
        }

        /// <summary>The next piece, or null at the end.</summary>
        public short[] Read(out double at)
        {
            at = 0;
            while (true)
            {
                int stream, flags;
                long time;
                IMFSample s;
                Marshal.ThrowExceptionForHR(reader.ReadSample(Stream, 0, out stream, out flags, out time, out s));
                if ((flags & 0x20) != 0) Learn();
                if (s != null)
                {
                    int size;
                    try
                    {
                        IMFMediaBuffer b;
                        Marshal.ThrowExceptionForHR(s.ConvertToContiguousBuffer(out b));
                        try
                        {
                            IntPtr p;
                            int max;
                            Marshal.ThrowExceptionForHR(b.Lock(out p, out max, out size));
                            if (raw.Length < size) raw = new byte[size];
                            Marshal.Copy(p, raw, 0, size);
                            b.Unlock();
                        }
                        finally { Marshal.ReleaseComObject(b); }
                    }
                    finally { Marshal.ReleaseComObject(s); }
                    at = time / 1e7;
                    short[] o = Convert(size);
                    if (o.Length > 0) return o;
                }
                if ((flags & 3) != 0) return null; // the end, or an error
            }
        }

        short[] Convert(int size)
        {
            int frame = channels * 2, n = size / frame, right = channels > 1 ? 1 : 0;
            if (rate == Rate && channels == 2) { short[] same = new short[n * 2]; Buffer.BlockCopy(raw, 0, same, 0, n * 4); return same; }
            double step = rate / (double)Rate;
            List<short> o = new List<short>((int)(n / step) * 2 + 4);
            double p = carry;
            for (; p < n - 1; p += step)
            {
                int i = (int)p;
                double f = p - i;
                for (int c = 0; c < 2; c++)
                {
                    int a = (i * channels + c * right) * 2, b = a + frame;
                    o.Add((short)(BitConverter.ToInt16(raw, a) * (1 - f) + BitConverter.ToInt16(raw, b) * f));
                }
            }
            carry = Math.Max(0, p - n);
            return o.ToArray();
        }

        public void Dispose() { if (reader != null) Marshal.ReleaseComObject(reader); reader = null; }

        // ---- Windows ----

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropVariant { [FieldOffset(0)] public short Type; [FieldOffset(8)] public long Value; }

        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFMediaType t);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr attributes, out IMFSourceReader r);

        [DllImport("mfreadwrite.dll")] static extern int MFCreateSourceReaderFromByteStream(IntPtr stream, IntPtr attributes, out IMFSourceReader r);
        [DllImport("mfplat.dll")] static extern int MFCreateMFByteStreamOnStream(IntPtr stream, out IntPtr bytes);
        [DllImport("shlwapi.dll")] static extern IntPtr SHCreateMemStream(byte[] from, int size);

        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSourceReader
        {
            [PreserveSig] int GetStreamSelection(int i, out bool on);
            [PreserveSig] int SetStreamSelection(int i, bool on);
            [PreserveSig] int GetNativeMediaType(int i, int n, out IMFMediaType t);
            [PreserveSig] int GetCurrentMediaType(int i, out IMFMediaType t);
            [PreserveSig] int SetCurrentMediaType(int i, IntPtr reserved, IMFMediaType t);
            [PreserveSig] int SetCurrentPosition(ref Guid format, ref PropVariant v);
            [PreserveSig] int ReadSample(int i, int control, out int stream, out int flags, out long time, out IMFSample s);
        }

        /// <summary>Only what is needed; the rest keeps its place in the table.</summary>
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaType
        {
            void A0(); void A1(); void A2(); void A3();
            [PreserveSig] int GetUINT32(ref Guid key, out int v);
            void A5(); void A6(); void A7(); void A8(); void A9(); void A10(); void A11(); void A12(); void A13(); void A14(); void A15(); void A16(); void A17();
            [PreserveSig] int SetUINT32(ref Guid key, int v);
            void A19(); void A20();
            [PreserveSig] int SetGUID(ref Guid key, ref Guid v);
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSample
        {
            void A0(); void A1(); void A2(); void A3(); void A4(); void A5(); void A6(); void A7(); void A8(); void A9();
            void A10(); void A11(); void A12(); void A13(); void A14(); void A15(); void A16(); void A17(); void A18(); void A19();
            void A20(); void A21(); void A22(); void A23(); void A24(); void A25(); void A26(); void A27(); void A28(); void A29();
            void S0(); void S1(); void S2(); void S3(); void S4(); void S5(); void S6(); void S7();
            [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer b);
        }

        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaBuffer
        {
            [PreserveSig] int Lock(out IntPtr p, out int max, out int size);
            [PreserveSig] int Unlock();
        }
    }

    /// <summary>
    /// A song that plays: a thread of its own reads it two seconds ahead, and the mixer takes it from there. It begins again
    /// at its end by itself, softly. Every change of volume and place is smoothed, so nothing it is told makes a snap.
    /// </summary>
    sealed class Song
    {
        const int Rate = SongFile.Rate, Room = Rate * 2;

        readonly object gate = new object();
        readonly short[] ring = new short[Room * 2];
        long wrote, read, began = -1;
        readonly Queue<long> ends = new Queue<long>();
        readonly Queue<KeyValuePair<long, double>> places = new Queue<KeyValuePair<long, double>>(); // from this sample on, the file is here
        KeyValuePair<long, double> place;
        readonly string path;
        readonly byte[] memory;
        double start;
        float now, level, edge, lastL, lastR;
        long jump;
        volatile bool closed, over;

        /// <summary>0 to 1, before the song's own loudness is evened out.</summary>
        public volatile float Volume;
        /// <summary>What makes this song as loud as the others.</summary>
        public volatile float Level;
        public volatile bool Paused, Failed;
        /// <summary>It came to its end and began again.</summary>
        public volatile int Turns;
        public Exception Why;

        /// <param name="known">What makes it as loud as the others, or 0: it is measured.</param>
        public Song(string path, double start, bool paused, float known = 0, byte[] memory = null)
        {
            this.path = path;
            this.memory = memory;
            this.start = Math.Max(0, start);
            Paused = paused;
            level = Level = known > 0 ? known : Loudness.Song(path, v => Level = v);
            new Thread(Work) { IsBackground = true, Name = "Song", Priority = ThreadPriority.AboveNormal }.Start();
        }

        /// <summary>Enough of it is there to begin.</summary>
        public bool Ready { get { lock (gate) return wrote - read > Rate / 4; } }
        /// <summary>Where it is in the file, in seconds.</summary>
        public double Position { get { lock (gate) return wrote == 0 ? start : place.Value + (read - place.Key) / (double)Rate; } }
        /// <summary>Jumps ahead by so many seconds, or waits when it is less than 0.</summary>
        public void Move(double seconds) { lock (gate) jump = (long)(seconds * Rate); }
        /// <summary>The mixer lets it fade within a moment, and then lets it go.</summary>
        public void Close() { closed = true; if (Paused || Failed) over = true; }
        public bool Over { get { return over; } }

        void Work()
        {
            SongFile f = null;
            try
            {
                double skipTo = start;
                int empty = 0, waits = 0;
                while (!over)
                {
                    if (f == null) { f = new SongFile(path, memory); if (skipTo > 0.05) f.Seek(skipTo); }
                    double at;
                    short[] d = f.Read(out at);
                    if (d == null)
                    {
                        if (skipTo > 0.05 && ++empty < 2) { skipTo = 0; f.Dispose(); f = null; continue; } // there is nothing that far
                        lock (gate) { if (wrote == 0 || (ends.Count > 0 && ends.Last() == wrote)) throw new IOException("Nothing to hear in it"); ends.Enqueue(wrote); }
                        skipTo = 0;
                        f.Dispose();
                        f = null;
                        continue;
                    }
                    int from = 0, n = d.Length / 2;
                    if (skipTo > 0.05)
                    {
                        from = (int)Math.Max(0, Math.Min(int.MaxValue / 2, (skipTo - at) * Rate));
                        if (from >= n) continue;
                    }
                    lock (gate) if (wrote == 0 || skipTo >= 0) { places.Enqueue(new KeyValuePair<long, double>(wrote, at + from / (double)Rate)); if (wrote == 0) place = places.Peek(); }
                    skipTo = -1;
                    while (from < n && !over)
                    {
                        lock (gate)
                        {
                            int some = (int)Math.Min(n - from, Room - (wrote - read)), to = (int)(wrote % Room);
                            some = Math.Min(some, Room - to);
                            if (some <= 0) { if (!Monitor.Wait(gate, 100) && closed && ++waits > 5) over = true; continue; } // no device takes it: over all the same
                            Array.Copy(d, from * 2, ring, to * 2, some * 2);
                            wrote += some;
                            from += some;
                        }
                    }
                }
            }
            catch (Exception e) { Why = e; Failed = true; }
            finally { if (f != null) f.Dispose(); }
        }

        /// <summary>Adds it to the mix. Only the thread of the sound calls this.</summary>
        public void Mix(float[] o, int frames)
        {
            lock (gate)
            {
                float volume = Volume, wantLevel = Level;
                if (now < 0.002f) level = wantLevel;
                for (int i = 0; i < frames; i++)
                {
                    if (jump != 0 || closed)
                    {
                        edge -= 1 / 400f;
                        if (edge <= 0)
                        {
                            edge = 0;
                            if (closed) { over = true; break; }
                            if (jump < 0) { jump++; Fall(o, i); continue; }
                            long far = Math.Min(jump, wrote - read);
                            read += far;
                            jump -= far;
                            if (jump > 0) { Fall(o, i); continue; }
                        }
                    }
                    else if (edge < 1) edge = Math.Min(1, edge + 1 / 400f);
                    if (read >= wrote) { edge = 0; Fall(o, i); continue; }
                    while (ends.Count > 0 && read >= ends.Peek()) { began = ends.Dequeue(); Turns++; }
                    now += (volume - now) * 0.0006f;
                    level += (wantLevel - level) * 0.00003f;
                    float g = now * level * edge;
                    if (ends.Count > 0) g *= Soft((ends.Peek() - read) / (1.5f * Rate));
                    if (began >= 0) { g *= Soft((read - began) / (0.7f * Rate)); if (read - began > Rate) began = -1; }
                    int p = (int)(read % Room) * 2;
                    o[i * 2] += lastL = ring[p] * g;
                    o[i * 2 + 1] += lastR = ring[p + 1] * g;
                    read++;
                }
                while (places.Count > 0 && places.Peek().Key <= read) place = places.Dequeue();
                Monitor.PulseAll(gate);
            }
        }

        /// <summary>Nothing there: the last bit of sound dies away instead of breaking off.</summary>
        void Fall(float[] o, int i) { o[i * 2] += lastL *= 0.99f; o[i * 2 + 1] += lastR *= 0.99f; }
        static float Soft(float x) { if (x >= 1) return 1; if (x <= 0) return 0; return x * x * (3 - 2 * x); }
    }

    /// <summary>
    /// Loudness as people hear it (ITU BS.1770, with its gates). Songs are mastered very differently; each is measured once, and
    /// played as loud as the others.
    /// </summary>
    public sealed class Loudness
    {
        /// <summary>How loud songs are at full volume, in LUFS. The menu music lies under them.</summary>
        public const double Songs = -22, Menu = -26;
        /// <summary>No song gets louder than half of itself: so none was quieter before, at any volume.</summary>
        const double Most = 0.5;

        readonly double[] f = { 1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585, -1.99004745483398, 0.99007225036621 }; // for 48 kHz: near enough at 44.1
        readonly double[] a1 = new double[2], a2 = new double[2], b1 = new double[2], b2 = new double[2];
        readonly List<double> tenths = new List<double>();
        double sum;
        int count;

        /// <summary>One moment of it, -1 to 1.</summary>
        public void Add(double left, double right)
        {
            for (int c = 0; c < 2; c++)
            {
                double v = c == 0 ? left : right, t = v - f[3] * a1[c] - f[4] * a2[c], y = f[0] * t + f[1] * a1[c] + f[2] * a2[c];
                a2[c] = a1[c]; a1[c] = t;
                double u = y - f[5] * b1[c] - f[6] * b2[c], z = u - 2 * b1[c] + b2[c];
                b2[c] = b1[c]; b1[c] = u;
                sum += z * z;
            }
            if (++count == 4410) { tenths.Add(sum / count); sum = 0; count = 0; }
        }

        static double Db(double p) { return -0.691 + 10 * Math.Log10(p + 1e-12); }

        public double Lufs
        {
            get
            {
                List<double> t = tenths.ToList();
                if (t.Count < 4) { double rest = (t.Sum() * 4410 + sum) / (t.Count * 4410 + count + 1); return Db(rest); }
                List<double> loud = Enumerable.Range(0, t.Count - 3).Select(i => (t[i] + t[i + 1] + t[i + 2] + t[i + 3]) / 4).Where(p => Db(p) > -70).ToList();
                if (loud.Count == 0) return -99;
                double gate = Db(loud.Average()) - 10;
                return Db(loud.Where(p => Db(p) > gate).DefaultIfEmpty(loud.Average()).Average());
            }
        }

        public static double Of(string file)
        {
            Loudness m = new Loudness();
            using (SongFile f = new SongFile(file))
            {
                double at;
                short[] d;
                while ((d = f.Read(out at)) != null && at < 300) for (int i = 0; i + 1 < d.Length; i += 2) m.Add(d[i] / 32768.0, d[i + 1] / 32768.0);
            }
            return m.Lufs;
        }

        static readonly object one = new object(), told = new object();
        static Dictionary<string, double> known;
        static string Kept { get { return Path.Combine(Paths.Cache, "loudness.json"); } }

        static float Gain(double lufs) { return (float)Math.Min(Most, Math.Pow(10, (Songs - lufs) / 20)); }

        /// <summary>The gain for a song. One that was never measured begins as if it were a loud one, and "later" tells the right one.</summary>
        internal static float Song(string path, Action<float> later)
        {
            FileInfo i = new FileInfo(path);
            string mark = i.Name.ToLowerInvariant() + "|" + (i.Exists ? i.Length : 0); // not its folder: what is loaded lies in another one at every start
            lock (told)
            {
                if (known == null) known = Json.LoadFile<Dictionary<string, double>>(Kept) ?? new Dictionary<string, double>();
                double l;
                if (known.TryGetValue(mark, out l)) return Gain(l);
            }
            new Thread(() =>
            {
                lock (one)
                    try
                    {
                        double l;
                        lock (told) if (known.TryGetValue(mark, out l)) { later(Gain(l)); return; }
                        l = Of(path);
                        lock (told)
                        {
                            if (known.Count > 500) known.Clear();
                            known[mark] = l;
                            Directory.CreateDirectory(Paths.Cache);
                            File.WriteAllText(Kept, Json.New().Serialize(known));
                        }
                        later(Gain(l));
                    }
                    catch (Exception e) { Log.Error("Measuring " + path, e); } // it stays as quiet as a loud song would be
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
            return Gain(-9);
        }
    }
}