using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.AI.MachineLearning;

namespace GVault
{
    /// <summary>
    /// Which parts of a picture are near and which are far. Worked out once per picture and kept in data\depth.
    /// The work is done by a second, short-lived G-Port.exe, so the memory it needs is given back at once.
    /// </summary>
    public static class DepthMaps
    {
        public static string Model = Path.Combine(Paths.Root, "model", "depth.onnx");

        static readonly object one = new object();
        static readonly HashSet<string> failed = new HashSet<string>();

        public static string FileFor(string path)
        {
            string key = path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks;
            using (System.Security.Cryptography.MD5 m = System.Security.Cryptography.MD5.Create())
                return Path.Combine(Paths.Depth, BitConverter.ToString(m.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key))).Replace("-", "") + ".png");
        }

        /// <summary>Gives the map, or null when there can be none.</summary>
        public static void Load(string path, Func<bool> wanted, Action<BitmapSource> done)
        {
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource map = null;
                try
                {
                    string file = FileFor(path);
                    if (!File.Exists(file))
                        lock (one) if (wanted() && !File.Exists(file)) Make(path, file);
                    if (wanted() && File.Exists(file)) map = Read(file);
                }
                catch (Exception e) { Log.Error("Depth of " + path, e); }
                ui.BeginInvoke(new Action(() => done(map)));
            });
        }

        static BitmapSource Read(string file)
        {
            try
            {
                using (FileStream f = File.OpenRead(file))
                {
                    BitmapSource b = BitmapDecoder.Create(f, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
                    b = new CachedBitmap(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    b.Freeze();
                    return b;
                }
            }
            catch (Exception e)
            {
                Log.Error("Reading a depth map", e);
                File.Delete(file); // damaged: made again next time
                return null;
            }
        }

        static void Make(string path, string file)
        {
            if (failed.Contains(path)) return;
            if (!File.Exists(Model)) { failed.Add(path); Log.Write("No depth model at " + Model + "; the picture zooms instead"); return; }
            Directory.CreateDirectory(Paths.Depth);
            string tmp = file + ".tmp", said;
            ProcessStartInfo i = new ProcessStartInfo(typeof(DepthMaps).Assembly.Location, string.Format("--depth \"{0}\" \"{1}\" \"{2}\"", path, tmp, Paths.Data.TrimEnd('\\')))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
            };
            using (Process p = Process.Start(i))
            {
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } // already done
                using (new Timer(delegate { try { p.Kill(); } catch (Exception) { } }, null, 60000, Timeout.Infinite))
                {
                    said = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                }
                if (p.ExitCode == 0 && File.Exists(tmp)) { File.Move(tmp, file); return; }
            }
            failed.Add(path);
            if (File.Exists(tmp)) File.Delete(tmp);
            Log.Write("ERROR Depth of " + path + ": " + (said.Split('\n').FirstOrDefault(l => l.StartsWith("G-Port: ")) ?? "stopped").Trim());
        }
    }

    /// <summary>The second G-Port.exe: runs the depth model with the AI support built into Windows.</summary>
    static class DepthMaker
    {
        const int Unit = 14, Rows = 37; // the model looks at squares of 14 pixels

        public static int Run(string path, string to, string data)
        {
            try
            {
                Paths.Data = data;
                BitmapSource picture = BigPicture.Read(path, BigPicture.ScreenHeight);
                BitmapSource map;
                try { map = Map(picture, true); }
                catch (Exception) { map = Map(picture, false); } // the processor can do it too, more slowly
                PngBitmapEncoder e = new PngBitmapEncoder();
                e.Frames.Add(BitmapFrame.Create(map));
                using (FileStream f = File.Create(to)) e.Save(f);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("\nG-Port: " + e.GetType().Name + ": " + e.Message);
                return 1;
            }
        }

        static BitmapSource Map(BitmapSource picture, bool gpu)
        {
            int h = Rows * Unit, w = Math.Max(1, (int)Math.Round((double)h * picture.PixelWidth / picture.PixelHeight / Unit)) * Unit;
            TransformedBitmap small = new TransformedBitmap(picture, new ScaleTransform((double)w / picture.PixelWidth, (double)h / picture.PixelHeight));
            int sw = small.PixelWidth, sh = small.PixelHeight;
            byte[] p = new byte[sw * sh * 4];
            small.CopyPixels(p, sw * 4, 0);
            float[] x = new float[3 * w * h], mean = { 0.485f, 0.456f, 0.406f }, spread = { 0.229f, 0.224f, 0.225f };
            for (int c = 0; c < 3; c++)
                for (int y = 0; y < h; y++)
                    for (int i = 0; i < w; i++)
                        x[(c * h + y) * w + i] = (p[(Math.Min(sh - 1, y) * sw + Math.Min(sw - 1, i)) * 4 + 2 - c] / 255f - mean[c]) / spread[c];

            float[] d;
            LearningModel m = LearningModel.LoadFromFilePath(DepthMaps.Model);
            using (LearningModelSession s = new LearningModelSession(m, new LearningModelDevice(gpu ? LearningModelDeviceKind.DirectXHighPerformance : LearningModelDeviceKind.Cpu)))
            {
                LearningModelBinding b = new LearningModelBinding(s);
                b.Bind("pixel_values", TensorFloat.CreateFromArray(new long[] { 1, 3, h, w }, x));
                d = ((TensorFloat)s.Evaluate(b, "").Outputs["predicted_depth"]).GetAsVectorView().ToArray();
            }
            if (d.Length != w * h || d.Any(v => float.IsNaN(v) || float.IsInfinity(v))) throw new InvalidDataException("the depth model gave no usable answer");

            // Near things grow by two pixels, so their edges move with them and not with what is behind.
            d = Around(d, w, h, 2, true);
            d = Around(d, w, h, 1, false);
            float[] order = (float[])d.Clone();
            Array.Sort(order);
            float low = order[order.Length / 100], high = order[order.Length - 1 - order.Length / 100];
            byte[] o = d.Select(v => (byte)(255 * Math.Max(0, Math.Min(1, (v - low) / Math.Max(1e-6f, high - low))))).ToArray();
            return BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, o, w);
        }

        /// <summary>The largest value around each place, or the average.</summary>
        static float[] Around(float[] a, int w, int h, int reach, bool largest)
        {
            float[] o = new float[a.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float top = float.MinValue, sum = 0;
                    int n = 0;
                    for (int j = Math.Max(0, y - reach); j <= Math.Min(h - 1, y + reach); j++)
                        for (int i = Math.Max(0, x - reach); i <= Math.Min(w - 1, x + reach); i++) { float v = a[j * w + i]; top = Math.Max(top, v); sum += v; n++; }
                    o[y * w + x] = largest ? top : sum / n;
                }
            return o;
        }
    }
}
