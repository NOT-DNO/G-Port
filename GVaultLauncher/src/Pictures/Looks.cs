using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GVault
{
    /// <summary>Finds the part of a wide picture where most is going on.</summary>
    static class Looks
    {
        class Look { public double At = 0.5, Shape = 16 / 9.0; }
        static readonly Dictionary<string, Look> known = new Dictionary<string, Look>();

        static Look Of(string path)
        {
            lock (known)
            {
                Look l;
                if (known.TryGetValue(path, out l)) return l;
                l = new Look();
                try { Find(path, l); }
                catch (Exception e) { Log.Error("Looking at " + path, e); }
                return known[path] = l;
            }
        }

        /// <summary>How far across the whole picture, 0 to 1.</summary>
        public static double Liveliest(string path) { return Of(path).At; }

        /// <summary>How wide it is for its height.</summary>
        public static double Shape(string path) { return Of(path).Shape; }

        static void Find(string path, Look l)
        {
            BitmapImage i = new BitmapImage();
            using (MemoryStream m = new MemoryStream(File.ReadAllBytes(path)))
            {
                i.BeginInit();
                i.CacheOption = BitmapCacheOption.OnLoad;
                i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                i.DecodePixelHeight = 160;
                i.StreamSource = m;
                i.EndInit();
            }
            FormatConvertedBitmap f = new FormatConvertedBitmap(i, PixelFormats.Bgr32, null, 0);
            int w = f.PixelWidth, h = f.PixelHeight, span = Math.Min(w, h * 34 / 100);
            l.Shape = (double)w / h;
            byte[] a = new byte[w * h * 4];
            f.CopyPixels(a, w * 4, 0);
            double[] col = new double[w];
            for (int y = h / 10; y < h * 7 / 10; y++) // faces are rarely at the very bottom, and words are there
                for (int x = 1; x < w; x++)
                {
                    int p = (y * w + x) * 4, light = (a[p] + 2 * a[p + 1] + a[p + 2]) / 4, before = (a[p - 4] + 2 * a[p - 3] + a[p - 2]) / 4;
                    int most = Math.Max(a[p], Math.Max(a[p + 1], a[p + 2])), least = Math.Min(a[p], Math.Min(a[p + 1], a[p + 2]));
                    col[x] += Math.Min(60, Math.Abs(light - before)) + (most - least) * 0.12;
                }
            double sum = 0, top = -1;
            for (int x = 0; x < w; x++)
            {
                sum += col[x];
                if (x >= span) sum -= col[x - span];
                if (x < span - 1) continue;
                double c = (x - span / 2.0) / w, score = sum * (1 - Math.Abs(c - 0.5)); // with a liking for the middle
                if (score > top) { top = score; l.At = c; }
            }
        }
    }
}
