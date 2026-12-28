using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>
    /// Pictures live outside the memory .NET counts, so it is slow to notice that old ones can go. This
    /// tells it: after enough have been let go, and when things have settled. It works beside the
    /// window, which keeps moving.
    /// </summary>
    public static class Tidy
    {
        const long Enough = 40L * 1024 * 1024;
        static long gone;
        static DispatcherTimer rest, still;
        static long holes = Many; // let go since the last packing; at the start there is the making of the music

        const long Many = 60L * 1024 * 1024;
        /// <summary>For tests: how long the last packing held everything up, and how many there were.</summary>
        internal static double PackedMs;
        internal static int Packed;

        /// <summary>
        /// Large blocks leave holes behind that Windows still counts as used, up to 90 MB. Moving the rest together closes them, but
        /// everything waits meanwhile: so only when nobody has touched anything for a while, or the window is away.
        /// </summary>
        public static void Pack()
        {
            if (still != null) still.Stop();
            holes = 0;
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            PackedMs = w.Elapsed.TotalMilliseconds;
            Packed++;
        }

        /// <summary>Someone pressed or moved something.</summary>
        public static void Touched()
        {
            if (holes < Many) return;
            if (still == null)
            {
                still = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(6) };
                still.Tick += delegate { Pack(); };
            }
            still.Stop();
            still.Start();
        }

        static void Now()
        {
            gone = 0;
            rest.Stop();
            GC.Collect(2, GCCollectionMode.Forced, false);
        }

        public static void Gone(BitmapSource b)
        {
            if (b != null) { long size = (long)b.PixelWidth * b.PixelHeight * 4; gone += size; holes += size; }
            Soon();
            Touched();
            if (gone > Enough) Now();
        }

        public static void Soon()
        {
            if (rest == null)
            {
                rest = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                rest.Tick += delegate { Now(); };
            }
            rest.Stop();
            rest.Start();
        }
    }

    /// <summary>
    /// Pictures for the whole screen. Steam's are wide and low, so they are read at full height and only the
    /// middle that can be seen is kept. Small ones, such as a PSP disc's, are enlarged once with a careful
    /// filter, which looks better than letting the screen stretch them and costs nothing while they show.
    /// </summary>
    public static class BigPicture
    {
        internal const double Shape = 1.85; // a little wider than the screen, for the slow sideways drift

        /// <summary>Lines on the screen, within reason.</summary>
        public static int ScreenHeight { get { return Math.Max(720, Math.Min(Power.Light ? 1440 : 2160, System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height)); } }

        static readonly object one = new object(); // one at a time, so fast scrolling cannot pile them up

        /// <summary>Not kept in the picture cache: one is as large as thirty covers.</summary>
        public static void Load(string path, Func<bool> wanted, Action<BitmapSource> done)
        {
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource b = null;
                lock (one)
                {
                    if (!wanted()) return; // scrolled past before its turn came
                    try { b = Read(path, Upscaler.LinesOf(path)); }
                    catch (Exception e) { Log.Error("Decoding " + path, e); }
                }
                ui.BeginInvoke(new Action(() => done(b)));
            });
        }

        static string Saved(string path, int lines)
        {
            string key = path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks + "|" + lines;
            using (System.Security.Cryptography.MD5 m = System.Security.Cryptography.MD5.Create())
                return Path.Combine(Paths.Cache, "big_" + BitConverter.ToString(m.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key))).Replace("-", "") + ".jpg");
        }

        /// <summary>Enlarging is done once per picture; after that the result is read like any other.</summary>
        static void Save(BitmapSource b, string to)
        {
            try
            {
                Directory.CreateDirectory(Paths.Cache);
                string tmp = to + ".tmp";
                JpegBitmapEncoder j = new JpegBitmapEncoder { QualityLevel = 95 };
                j.Frames.Add(BitmapFrame.Create(b));
                using (FileStream f = File.Create(tmp)) j.Save(f);
                if (File.Exists(to)) File.Delete(tmp); else File.Move(tmp, to);
            }
            catch (IOException e) { Log.Error("Saving an enlarged picture", e); }
            catch (UnauthorizedAccessException e) { Log.Error("Saving an enlarged picture", e); }
        }

        /// <summary>Copies the pixels out, so nothing holds on to the full-size original.</summary>
        static BitmapSource Own(BitmapSource f)
        {
            int w = f.PixelWidth, h = f.PixelHeight, size = w * h * 4;
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                f.CopyPixels(new Int32Rect(0, 0, w, h), p, size, w * 4);
                BitmapSource s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, size, w * 4);
                s.Freeze();
                return s;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        public static BitmapSource Read(string path, int lines)
        {
            string from = Upscaler.Better(path), saved = Saved(from, lines);
            if (File.Exists(saved))
                try { return Decode(saved, saved, lines, null); }
                catch (Exception e) { Log.Error("Reading an enlarged picture", e); } // damaged: made again, not saved
            return Decode(path, from, lines, saved);
        }

        /// <summary>The same part of the picture at once, without the careful enlarging unless that was done before.</summary>
        public static BitmapSource Quick(string path, int lines, out bool final)
        {
            string from = Upscaler.Better(path), saved = Saved(from, lines);
            final = true;
            if (File.Exists(saved))
                try { return Decode(saved, saved, lines, null); }
                catch (Exception e) { Log.Error("Reading an enlarged picture", e); }
            BitmapSource b = Decode(path, from, lines, "");
            final = Math.Max(lines * 16 / 9.0 / b.PixelWidth, (double)lines / b.PixelHeight) <= 1.25;
            return b;
        }

        /// <param name="from">The file to read: the picture itself, or its large copy.</param>
        /// <param name="save">Where to keep an enlarged one; "" for no enlarging; null when this is such a kept one, cut already.</param>
        static BitmapSource Decode(string path, string from, int lines, string save)
        {
            using (FileStream m = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                BitmapSource f = BitmapDecoder.Create(m, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                int w = f.PixelWidth, h = f.PixelHeight;
                double k = Math.Max(lines * 16 / 9.0 / w, (double)lines / h) * 1.16; // 1.16 is the closest the drift zooms in
                if (k < 0.8)
                {
                    // Far larger than needed, like a 4K screenshot.
                    m.Position = 0;
                    BitmapImage i = new BitmapImage();
                    i.BeginInit();
                    i.CacheOption = BitmapCacheOption.OnLoad;
                    i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    i.DecodePixelWidth = (int)(w * k);
                    i.StreamSource = m;
                    i.EndInit();
                    f = i;
                    w = f.PixelWidth;
                    h = f.PixelHeight;
                }
                int part = Math.Min(w, (int)(h * Shape));
                if (part < w)
                {
                    int left = (w - part) / 2;
                    f = new CroppedBitmap(f, new Int32Rect(Math.Max(0, Math.Min(w - part, left)), 0, part, h));
                }
                f = new FormatConvertedBitmap(f, PixelFormats.Bgr32, null, 0);
                double grow = Math.Max(lines * 16 / 9.0 / part, (double)lines / h);
                if (string.IsNullOrEmpty(save) || grow <= 1.25) return Own(f);
                BitmapSource big = Enlarge(f, (int)(part * grow), (int)(h * grow));
                Save(big, save);
                return big;
            }
        }

        // ---- Enlarging ----

        static double Sinc(double x) { return Math.Abs(x) < 1e-9 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x); }

        /// <summary>For each new place: the first old one it draws on, and how much of six of them.</summary>
        static void Weights(int from, int to, out int[] first, out float[] share)
        {
            first = new int[to];
            share = new float[to * 6];
            for (int i = 0; i < to; i++)
            {
                double at = (i + 0.5) * from / to - 0.5, sum = 0;
                first[i] = (int)Math.Floor(at) - 2;
                for (int n = 0; n < 6; n++)
                {
                    double d = at - (first[i] + n), v = Math.Abs(d) >= 3 ? 0 : Sinc(d) * Sinc(d / 3);
                    share[i * 6 + n] = (float)v;
                    sum += v;
                }
                for (int n = 0; n < 6; n++) share[i * 6 + n] /= (float)sum;
            }
        }

        static byte Clip(float v) { return v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5f); }

        /// <summary>Lanczos enlargement, then a light sharpening that leaves flat areas and their noise alone.</summary>
        public static BitmapSource Enlarge(BitmapSource f, int tw, int th)
        {
            int w = f.PixelWidth, h = f.PixelHeight;
            byte[] a = new byte[w * h * 4], b = new byte[tw * h * 4], c = new byte[tw * th * 4], o = new byte[tw * th * 4];
            f.CopyPixels(a, w * 4, 0);
            int[] fx, fy;
            float[] sx, sy;
            Weights(w, tw, out fx, out sx);
            Weights(h, th, out fy, out sy);
            ParallelOptions two = new ParallelOptions { MaxDegreeOfParallelism = 2 }; // leaves the rest of the processor alone
            Parallel.For(0, h, two, y =>
            {
                for (int x = 0; x < tw; x++)
                    for (int p = 0; p < 3; p++)
                    {
                        float v = 0;
                        for (int n = 0; n < 6; n++) v += sx[x * 6 + n] * a[(y * w + Math.Max(0, Math.Min(w - 1, fx[x] + n))) * 4 + p];
                        b[(y * tw + x) * 4 + p] = Clip(v);
                    }
            });
            Parallel.For(0, th, two, y =>
            {
                for (int x = 0; x < tw * 4; x++)
                {
                    if ((x & 3) == 3) continue;
                    float v = 0;
                    for (int n = 0; n < 6; n++) v += sy[y * 6 + n] * b[Math.Max(0, Math.Min(h - 1, fy[y] + n)) * tw * 4 + x];
                    c[y * tw * 4 + x] = Clip(v);
                }
            });
            int row = tw * 4, reach = Math.Max(1, (int)Math.Round((double)tw / w / 2));
            Parallel.For(0, th, two, y =>
            {
                int up = Math.Max(0, y - reach) * row, down = Math.Min(th - 1, y + reach) * row, here = y * row;
                for (int x = 0; x < tw; x++)
                    for (int p = 0; p < 3; p++)
                    {
                        int l = Math.Max(0, x - reach) * 4 + p, r = Math.Min(tw - 1, x + reach) * 4 + p, m = x * 4 + p;
                        float v = c[here + m], edge = v - (c[here + l] + c[here + r] + c[up + m] + c[down + m]) / 4f;
                        o[here + m] = Clip(Math.Abs(edge) < 2 ? v : v + Math.Max(-22, Math.Min(22, edge * 0.7f)));
                    }
            });
            BitmapSource s = BitmapSource.Create(tw, th, 96, 96, PixelFormats.Bgr32, null, o, row);
            s.Freeze();
            return s;
        }
    }
}