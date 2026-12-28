using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.AI.MachineLearning;

namespace GVault
{
    /// <summary>
    /// Makes small background pictures large and sharp: 1080, 1440 or 2160 lines. Each is done once and kept in data\upscaled, the
    /// game's own file stays as it is. The work is done by a second G-Port.exe that goes away when there is nothing left to do.
    /// </summary>
    public static class Upscaler
    {
        public static readonly string[] Choices = { "Off", "1080p", "2K", "4K" };
        static readonly int[] Heights = { 0, 1080, 1440, 2160 };
        public static int HeightOf(string choice) { return Heights[Math.Max(0, Array.IndexOf(Choices, choice))]; }
        /// <summary>The end of the name of what our own model made. Up to 3.9.31 another one did this work: its copies are made again.</summary>
        const string Mine = ".g1.jpg";

        /// <summary>The copies another model made are of no use any more.</summary>
        public static void Tidy()
        {
            try { if (Directory.Exists(Paths.Upscaled)) foreach (string f in Directory.GetFiles(Paths.Upscaled, "*.jpg")) if (!f.EndsWith(Mine, StringComparison.OrdinalIgnoreCase)) File.Delete(f); }
            catch (Exception e) { Log.Error("Old upscaled copies", e); }
        }
        public static string Model = Path.Combine(Paths.Root, "model", "upscale.onnx");
        const long MaxBytes = 1024L * 1024 * 1024;
        const int Slow = 2500; // a PC that takes longer only does the picture on the screen, and not all the others

        /// <summary>What is chosen. Until the user chooses, what the screen can show.</summary>
        public static string Chosen(Settings o)
        {
            if (Array.IndexOf(Choices, o.Upscaler) >= 0) return o.Upscaler;
            if (Power.Light) return "1080p"; // four times less work, also on a 4K screen
            int h = BigPicture.ScreenHeight;
            return h > 1500 ? "4K" : h > 1150 ? "2K" : "1080p";
        }

        public static string NameOf(string choice) { return choice == "Off" ? Lang.T("Off") : Lang.Number(choice); }

        /// <summary>Makes one small picture large right now, to show what it does. Null if it can't.</summary>
        public static void Show(BitmapSource picture, int high, Action<BitmapSource> done)
        {
            System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            if (!picture.IsFrozen) picture = BitmapFrame.Create(picture).GetAsFrozen() as BitmapSource; // it is saved on another thread
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource b = null;
                Process p = null;
                string from = Path.Combine(Paths.Cache, "sample.png"), to = Path.Combine(Paths.Cache, "sample.jpg");
                try
                {
                    if (Works)
                    {
                        Directory.CreateDirectory(Paths.Cache);
                        PngBitmapEncoder e = new PngBitmapEncoder();
                        e.Frames.Add(BitmapFrame.Create(picture));
                        using (FileStream f = File.Create(from)) e.Save(f);
                        bool stopped;
                        string said = Ask(ref p, from, high, to, out stopped);
                        if (said != null && said.StartsWith("ok"))
                        {
                            BitmapImage i = new BitmapImage();
                            using (MemoryStream m = new MemoryStream(File.ReadAllBytes(to))) { i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = m; i.EndInit(); }
                            i.Freeze();
                            b = i;
                        }
                        else Log.Write("ERROR Upscaling the sample: " + (said ?? "stopped"));
                    }
                }
                catch (Exception e) { Log.Error("Upscaling the sample", e); }
                finally
                {
                    End(p);
                    try { File.Delete(from); File.Delete(to); } catch (Exception) { }
                }
                ui.BeginInvoke(new Action(() => done(b)));
            });
        }

        static volatile int lines;
        /// <summary>How many lines a picture gets, or 0 for off.</summary>
        public static int Lines { get { return lines; } }
        public static bool Works { get { return File.Exists(Model); } }

        public static void Use(Settings o)
        {
            int to = Works ? Heights[Array.IndexOf(Choices, Chosen(o))] : 0;
            if (to == lines) return;
            lines = to;
            lock (gate) { first.Clear(); rest.Clear(); failed.Clear(); Interrupt(); }
        }

        // ---- Which picture to read ----

        static readonly Dictionary<string, KeyValuePair<long, bool>> small = new Dictionary<string, KeyValuePair<long, bool>>();

        static string FileFor(string path, int to)
        {
            string key = path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks;
            using (System.Security.Cryptography.MD5 m = System.Security.Cryptography.MD5.Create())
                return Path.Combine(Paths.Upscaled, BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "") + "_" + to + Mine);
        }

        /// <summary>The large copy of this picture if there is one, or else the picture itself.</summary>
        public static string Better(string path)
        {
            int to = lines;
            if (to == 0 || path == null) return path;
            try
            {
                string f = FileFor(path, to);
                return File.Exists(f) ? f : path;
            }
            catch (Exception) { return path; }
        }

        /// <summary>Lines to read a picture with: what the screen can show, or more if it was made larger than that.</summary>
        public static int LinesOf(string path) { return Better(path) == path ? BigPicture.ScreenHeight : Math.Max(BigPicture.ScreenHeight, lines); }

        /// <summary>It has clearly fewer lines than wanted.</summary>
        static bool Small(string path, int to)
        {
            long at = File.GetLastWriteTimeUtc(path).Ticks + to;
            KeyValuePair<long, bool> known;
            lock (small) if (small.TryGetValue(path, out known) && known.Key == at) return known.Value;
            bool yes;
            using (FileStream m = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                BitmapFrame f = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                yes = UpscaleMaker.Growth(f.PixelWidth, f.PixelHeight, to) > (Power.Light ? 1.35 : 1.12); // a weak PC does not work for seconds on what nobody can see
            }
            lock (small) small[path] = new KeyValuePair<long, bool>(at, yes);
            return yes;
        }

        // ---- The work ----

        static readonly object gate = new object();
        static readonly LinkedList<string> first = new LinkedList<string>(), rest = new LinkedList<string>();
        static readonly HashSet<string> failed = new HashSet<string>();
        static Thread worker;
        static volatile bool resting;
        const int Warm = 45000; // so long the second program stays when there is nothing to do: starting it and reading the model takes longer than half a picture
        static readonly object pipe = new object();
        static Process helper;     // the second program, for the messages in between
        static string running;     // what it works on
        static int job, asked;
        static double took;
        /// <summary>This picture has a large copy now. Raised on another thread.</summary>
        public static event Action<string> Ready;
        /// <summary>For tests.</summary>
        internal static int Made;
        internal static double Took { get { return took; } }
        /// <summary>It is making a picture now.</summary>
        public static bool Busy { get { lock (gate) return running != null; } }
        /// <summary>This PC is too slow for the size nobody has chosen. Raised on another thread.</summary>
        public static event Action TooMuch;
        public static int Waiting { get { lock (gate) return first.Count + rest.Count; } }

        /// <summary>The picture on the screen: before all others.</summary>
        public static void Want(string path)
        {
            if (lines == 0 || path == null) return;
            int mine = Interlocked.Increment(ref asked);
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool needs;
                try { needs = Needs(path, lines); } catch (Exception) { needs = false; }
                lock (gate)
                {
                    if (mine != asked || !needs) return; // the user is somewhere else already, or it is large enough
                    first.Remove(path);
                    rest.Remove(path);
                    if (running == path) return;
                    first.AddFirst(path);
                    while (first.Count > 4) first.RemoveLast();
                    Interrupt();
                    Go();
                }
            });
        }

        static bool Needs(string path, int to) { return to > 0 && File.Exists(path) && !File.Exists(FileFor(path, to)) && Small(path, to); }

        /// <summary>These may be on the screen next: before the others, after the one that is there.</summary>
        public static void Soon(IEnumerable<string> paths)
        {
            if (lines == 0) return;
            List<string> l = paths.Where(p => p != null).Distinct().ToList();
            lock (gate)
            {
                for (int i = l.Count - 1; i >= 0; i--) { rest.Remove(l[i]); if (l[i] != running) rest.AddFirst(l[i]); }
                Go();
            }
        }

        /// <summary>What it works on has to wait for something more urgent. Inside "gate".</summary>
        static void Interrupt()
        {
            if (running == null || helper == null) return;
            Process p = helper;
            int n = job;
            ThreadPool.QueueUserWorkItem(delegate { lock (pipe) try { p.StandardInput.WriteLine("stop|" + n); p.StandardInput.Flush(); } catch (Exception) { } }); // gone already
        }

        /// <summary>All the others, in this order, while there is nothing better to do.</summary>
        public static void Fill(IEnumerable<string> paths)
        {
            if (lines == 0) return;
            List<string> l = Power.Light ? new List<string>() : paths.Where(p => p != null).Distinct().ToList(); // a weak PC makes only what the user looks at, and what is beside it
            lock (gate)
            {
                rest.Clear();
                foreach (string p in l) rest.AddLast(p);
                Go();
            }
        }

        /// <summary>A game is running: it gets the graphics card for itself.</summary>
        public static void Rest(bool on)
        {
            if (on == resting) return;
            resting = on;
            if (!on) lock (gate) Monitor.PulseAll(gate);
        }

        static void Go() // inside "gate"
        {
            if (worker == null) (worker = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Upscaler" }).Start();
            Monitor.PulseAll(gate);
        }

        static void Work()
        {
            Process p = null;
            while (true)
            {
                string path;
                int to;
                bool hurry;
                lock (gate)
                {
                    while (resting || (first.Count == 0 && (rest.Count == 0 || took > Slow)))
                    {
                        // Nothing to do: the second program goes, and with it all its memory.
                        if (!Monitor.Wait(gate, resting ? 200 : Warm) || resting) { helper = null; End(p); p = null; }
                    }
                    bool urgent = first.Count > 0;
                    LinkedList<string> l = urgent ? first : rest;
                    path = l.First.Value;
                    l.RemoveFirst();
                    to = lines;
                    if (failed.Contains(path)) continue;
                    hurry = urgent;
                }
                try
                {
                    if (to == 0 || !File.Exists(path)) continue;
                    string file = FileFor(path, to);
                    if (File.Exists(file)) { if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-1)) File.SetLastWriteTimeUtc(file, DateTime.UtcNow); continue; }
                    if (!Small(path, to)) continue;
                    Directory.CreateDirectory(Paths.Upscaled);
                    Stopwatch w = Stopwatch.StartNew();
                    bool stopped, starts = p == null || p.HasExited;
                    string said = Ask(ref p, path, to, file + ".tmp", out stopped, hurry, path);
                    if (said == "later")
                    {
                        lock (gate) if (to == lines && !rest.Contains(path) && !first.Contains(path)) rest.AddFirst(path);
                        continue;
                    }
                    if (stopped)
                    {
                        // A game has started in the middle of it: this one is the first when the game is over.
                        lock (gate) if (!first.Contains(path)) first.AddFirst(path);
                        continue;
                    }
                    if (said == null || !said.StartsWith("ok"))
                    {
                        lock (gate) failed.Add(path);
                        Log.Write("ERROR Upscaling " + path + ": " + (said ?? "stopped"));
                        if (File.Exists(file + ".tmp")) File.Delete(file + ".tmp");
                        continue;
                    }
                    if (File.Exists(file)) File.Delete(file);
                    File.Move(file + ".tmp", file);
                    // The first one starts the second program and reads the model as well: that says nothing about the others.
                    if (!starts) { took = w.Elapsed.TotalMilliseconds; if (to > 1080 && Power.Took(took)) { Action much = TooMuch; if (much != null) much(); } }
                    Made++;
                    Log.Write("Upscaled " + Path.GetFileName(path) + ": " + said.Substring(2).Trim());
                    Prune();
                    Action<string> r = Ready;
                    if (r != null && to == lines) r(path);
                }
                catch (Exception e) { lock (gate) failed.Add(path); Log.Error("Upscaling " + path, e); }
            }
        }

        static string Ask(ref Process p, string path, int to, string file, out bool stopped, bool hurry = true, string name = null)
        {
            if (p == null || p.HasExited)
            {
                End(p);
                ProcessStartInfo i = new ProcessStartInfo(typeof(Upscaler).Assembly.Location, "--upscale \"" + Model + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
                p = Process.Start(i);
                p.StandardInput.AutoFlush = false;
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { } // gone already
            }
            Process mine = p;
            bool forGame = false;
            stopped = false;
            // Too slow, or a game has started: it is ended in the middle of its work.
            Stopwatch w = Stopwatch.StartNew();
            using (new Timer(delegate { if (resting) forGame = true; else if (w.Elapsed.TotalSeconds < 90) return; try { mine.Kill(); } catch (Exception) { } }, null, 250, 250))
            {
                try
                {
                    int n;
                    lock (gate) { n = ++job; if (name != null) { helper = p; running = name; } }
                    lock (pipe) { p.StandardInput.WriteLine(Pack(path) + "|" + to + "|" + Pack(file) + "|" + n + "|" + (hurry ? 1 : 0)); p.StandardInput.Flush(); }
                    string said = p.StandardOutput.ReadLine(); // null: it was ended
                    stopped = said == null && forGame;
                    return said;
                }
                catch (IOException e) { stopped = forGame; return "no: " + e.Message; }
                finally { if (name != null) lock (gate) running = null; }
            }
        }

        static string Pack(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }

        static void End(Process p)
        {
            if (p == null) return;
            try { p.StandardInput.Close(); } catch (Exception) { } // it ends by itself
            p.Dispose();
        }

        /// <summary>The ones not used for the longest time go when there are too many.</summary>
        static void Prune()
        {
            long sum = 0;
            foreach (FileInfo f in new DirectoryInfo(Paths.Upscaled).GetFiles("*.tmp").Where(x => x.LastWriteTimeUtc < DateTime.UtcNow.AddHours(-1))) // the launcher was closed in the middle of it
                try { f.Delete(); } catch (IOException) { }
            foreach (FileInfo f in new DirectoryInfo(Paths.Upscaled).GetFiles("*.jpg").OrderByDescending(x => x.LastWriteTimeUtc))
            {
                sum += f.Length;
                if (sum <= MaxBytes) continue;
                try { f.Delete(); } catch (IOException) { }
            }
        }
    }

    /// <summary>The second G-Port.exe: runs the picture model with the AI support built into Windows, for one picture after the other.</summary>
    static class UpscaleMaker
    {
        const int Tile = 256, Rim = 16, Whole = Tile + 2 * Rim, Times = 4;
        const long Largest = 5200000; // pixels, of a picture that is made larger

        /// <summary>How much larger a picture must be to fill so many lines of a wide screen.</summary>
        public static double Growth(int w, int h, int lines) { return Math.Max(lines * 16 / 9.0 / w, (double)lines / h); }

        public static int Run(string model)
        {
            LearningModelSession s = null;
            bool gpu = true;
            System.Collections.Concurrent.BlockingCollection<string> todo = new System.Collections.Concurrent.BlockingCollection<string>();
            // It listens while it works, so it can be told that something else is more urgent.
            new Thread(delegate()
            {
                string said;
                while ((said = Console.In.ReadLine()) != null)
                    if (said.StartsWith("stop|")) halt = int.Parse(said.Substring(5)); else todo.Add(said);
                todo.CompleteAdding();
                halt = int.MaxValue;
            }) { IsBackground = true }.Start();
            foreach (string line in todo.GetConsumingEnumerable())
            {
                try
                {
                    string[] a = line.Split('|');
                    mine = a.Length > 3 ? int.Parse(a[3]) : 0;
                    calm = a.Length > 4 && a[4] == "0";
                    if (mine > 0 && halt >= mine) throw new OperationCanceledException();
                    string from = Encoding.UTF8.GetString(Convert.FromBase64String(a[0])), to = Encoding.UTF8.GetString(Convert.FromBase64String(a[2]));
                    Stopwatch w = Stopwatch.StartNew();
                    BitmapSource b = Read(from), big;
                    seen = Seen(from, b, int.Parse(a[1]));
                    if (s == null) s = Open(model, gpu);
                    try { big = Make(s, b, int.Parse(a[1]), gpu); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception)
                    {
                        if (!gpu) throw;
                        gpu = false; // the processor can do it too, more slowly
                        s.Dispose();
                        s = Open(model, false);
                        big = Make(s, b, int.Parse(a[1]), false);
                    }
                    JpegBitmapEncoder j = new JpegBitmapEncoder { QualityLevel = 93 };
                    j.Frames.Add(BitmapFrame.Create(big));
                    using (FileStream f = File.Create(to)) j.Save(f);
                    Console.Out.WriteLine("ok " + b.PixelWidth + "x" + b.PixelHeight + " to " + big.PixelWidth + "x" + big.PixelHeight + ", " + w.ElapsedMilliseconds + " ms" + (gpu ? "" : ", without the graphics card"));
                }
                catch (OperationCanceledException) { Console.Out.WriteLine("later"); }
                catch (Exception e) { Console.Out.WriteLine("no: " + (e.GetType().Name + ": " + e.Message).Replace('\r', ' ').Replace('\n', ' ')); }
                Console.Out.Flush();
                GC.Collect();
            }
            return 0;
        }

        static volatile int halt;
        static int mine;
        static bool calm; // for later: the launcher gets the graphics card in between
        static double[] seen; // from where to where, of the width, the pages ever show closely

        /// <summary>
        /// Pictures from Steam are much wider than a screen. The pages show the middle or the liveliest part; what lies further out is only seen
        /// on low, wide strips, smaller than it is. So the model works where it is seen, and the rest is enlarged the plain way.
        /// </summary>
        static double[] Seen(string path, BitmapSource b, int lines)
        {
            double part = 2.2 * b.PixelHeight / b.PixelWidth, at = 0.5;
            if (part > 0.85 || Growth(b.PixelWidth, b.PixelHeight, lines) > 2) return new[] { 0.0, 1 };
            try { at = Looks.Liveliest(path); } catch (Exception) { return new[] { 0.0, 1 }; }
            double lively = Math.Max(0, Math.Min(1 - part, at - part / 2)), middle = 0.5 - part * 0.44;
            return new[] { Math.Min(lively, middle), Math.Max(lively + part, 1 - middle) };
        }

        static double Bend(double a, double b, double c, double d, double t) { return b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a))); }

        /// <summary>A tile enlarged the plain way.</summary>
        static void Plain(byte[] from, int w, int h, int tx, int ty, int k, byte[] o, int tw)
        {
            int mw = Math.Min(Tile, w - tx) * k, mh = Math.Min(Tile, h - ty) * k;
            Parallel.For(0, mh, y =>
            {
                double sy = ty + (y + 0.5) / k - 0.5;
                int y0 = (int)Math.Floor(sy), to = ((ty * k + y) * tw + tx * k) * 4;
                int[] rows = new int[4];
                for (int n = 0; n < 4; n++) rows[n] = Math.Max(0, Math.Min(h - 1, y0 - 1 + n)) * w;
                double fy = sy - y0;
                for (int i = 0; i < mw; i++, to += 4)
                {
                    double sx = tx + (i + 0.5) / k - 0.5;
                    int x0 = (int)Math.Floor(sx), xa = Math.Max(0, x0 - 1), xb = Math.Max(0, x0), xc = Math.Min(w - 1, x0 + 1), xd = Math.Min(w - 1, x0 + 2);
                    double fx = sx - x0;
                    for (int c = 0; c < 3; c++)
                    {
                        double r0 = Bend(from[(rows[0] + xa) * 4 + c], from[(rows[0] + xb) * 4 + c], from[(rows[0] + xc) * 4 + c], from[(rows[0] + xd) * 4 + c], fx);
                        double r1 = Bend(from[(rows[1] + xa) * 4 + c], from[(rows[1] + xb) * 4 + c], from[(rows[1] + xc) * 4 + c], from[(rows[1] + xd) * 4 + c], fx);
                        double r2 = Bend(from[(rows[2] + xa) * 4 + c], from[(rows[2] + xb) * 4 + c], from[(rows[2] + xc) * 4 + c], from[(rows[2] + xd) * 4 + c], fx);
                        double r3 = Bend(from[(rows[3] + xa) * 4 + c], from[(rows[3] + xb) * 4 + c], from[(rows[3] + xc) * 4 + c], from[(rows[3] + xd) * 4 + c], fx);
                        o[to + c] = Whole8((float)Bend(r0, r1, r2, r3, fy));
                    }
                }
            });
        }

        const float Noise = 1.5f / 255, Back = 0.8f;

        /// <summary>
        /// The model draws clean edges, but leaves and moss come out like paint. So its answer is made small again and held against the picture:
        /// what it left out goes back in. The very small differences are the blocks and the grain of the JPEG; those stay out.
        /// </summary>
        static void Return(float[] x, float[] d)
        {
            int big = Whole * Times;
            float[][] share = new float[Times][]; // of the four pixels around, for each place between two
            for (int i = 0; i < Times; i++)
            {
                double f = (i + 0.5) / Times - 0.5;
                share[i] = new float[4];
                if (f < 0) f += 1;
                for (int n = 0; n < 4; n++) share[i][n] = (float)Cubic(n - 1 - f);
            }
            Parallel.For(0, 3, c =>
            {
                int from = c * Whole * Whole, at = c * big * big;
                float[] left = new float[Whole * Whole];
                for (int y = 0; y < Whole; y++)
                    for (int i = 0; i < Whole; i++)
                    {
                        float sum = 0;
                        for (int n = 0; n < Times; n++) { int q = at + (y * Times + n) * big + i * Times; sum += d[q] + d[q + 1] + d[q + 2] + d[q + 3]; }
                        float v = x[from + y * Whole + i] - sum / (Times * Times);
                        left[y * Whole + i] = v > Noise ? (v - Noise) * Back : v < -Noise ? (v + Noise) * Back : 0;
                    }
                float[] line = new float[Whole];
                for (int y = Rim * Times; y < (Rim + Tile) * Times; y++)
                {
                    int part = y % Times, row = y / Times - (part < Times / 2 ? 1 : 0);
                    float[] s = share[part];
                    for (int i = 0; i < Whole; i++) line[i] = s[0] * left[(row - 1) * Whole + i] + s[1] * left[row * Whole + i] + s[2] * left[(row + 1) * Whole + i] + s[3] * left[(row + 2) * Whole + i];
                    for (int i = Rim * Times; i < (Rim + Tile) * Times; i++)
                    {
                        int rest = i % Times, col = i / Times - (rest < Times / 2 ? 1 : 0);
                        float[] a = share[rest];
                        d[at + y * big + i] += a[0] * line[col - 1] + a[1] * line[col] + a[2] * line[col + 1] + a[3] * line[col + 2];
                    }
                }
            });
        }

        static LearningModelSession Open(string model, bool gpu)
        {
            return new LearningModelSession(LearningModel.LoadFromFilePath(model), new LearningModelDevice(gpu ? LearningModelDeviceKind.DirectXHighPerformance : LearningModelDeviceKind.Cpu));
        }

        static BitmapSource Read(string path)
        {
            using (FileStream m = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                BitmapSource f = BitmapDecoder.Create(m, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
                return new FormatConvertedBitmap(f, PixelFormats.Bgr32, null, 0);
            }
        }

        static BitmapSource Make(LearningModelSession s, BitmapSource b, int lines, bool gpu)
        {
            int w = b.PixelWidth, h = b.PixelHeight;
            double grow = Growth(w, h, lines);
            if ((long)w * h > (gpu ? Largest : Largest / 5)) return Fit(b, (int)Math.Round(w * grow), (int)Math.Round(h * grow));
            byte[] from = new byte[w * h * 4];
            b.CopyPixels(from, w * 4, 0);
            // Four times as large is more than is needed for most: then only half of it is kept, two by two.
            int half = grow <= 2 ? 2 : 1, k = Times / half, tw = w * k, th = h * k;
            byte[] o = new byte[(long)tw * th * 4];
            float[] x = new float[3 * Whole * Whole], d = new float[3 * Whole * Whole * Times * Times];
            for (int ty = 0; ty < h; ty += Tile)
                for (int tx = 0; tx < w; tx += Tile)
                {
                    if (mine > 0 && halt >= mine) throw new OperationCanceledException();
                    if (tx + Tile <= seen[0] * w || tx >= seen[1] * w) { Plain(from, w, h, tx, ty, k, o, tw); continue; }
                    for (int y = 0; y < Whole; y++)
                    {
                        int sy = Mirror(ty + y - Rim, h);
                        for (int i = 0; i < Whole; i++)
                        {
                            int p = (sy * w + Mirror(tx + i - Rim, w)) * 4, at = y * Whole + i;
                            x[at] = from[p + 2] / 255f;
                            x[at + Whole * Whole] = from[p + 1] / 255f;
                            x[at + 2 * Whole * Whole] = from[p] / 255f;
                        }
                    }
                    LearningModelBinding bind = new LearningModelBinding(s);
                    using (TensorFloat t = TensorFloat.CreateFromArray(new long[] { 1, 3, Whole, Whole }, x)) { bind.Bind("input", t); Take((TensorFloat)s.Evaluate(bind, "").Outputs["output"], d); }
                    int big = Whole * Times, one = big * big, mw = Math.Min(Tile, w - tx) * k, mh = Math.Min(Tile, h - ty) * k, skip = Rim * Times;
                    if (float.IsNaN(d[one / 2])) throw new InvalidDataException("the picture model gave no usable answer");
                    Return(x, d);
                    Parallel.For(0, mh, y =>
                    {
                        int to = ((ty * k + y) * tw + tx * k) * 4;
                        for (int i = 0; i < mw; i++, to += 4)
                            for (int c = 0; c < 3; c++)
                            {
                                int at = (2 - c) * one + (skip + y * half) * big + skip + i * half;
                                float v = half == 1 ? d[at] : (d[at] + d[at + 1] + d[at + big] + d[at + big + 1]) / 4;
                                o[to + c] = v <= 0 ? (byte)0 : v >= 1 ? (byte)255 : (byte)(v * 255 + 0.5f);
                            }
                    });
                    if (gpu && calm) Thread.Sleep(3); // nobody waits for it: the launcher draws with the same graphics card
                }
            BitmapSource r = BitmapSource.Create(tw, th, 96, 96, PixelFormats.Bgr32, null, o, tw * 4);
            return Fit(r, (int)Math.Round(w * grow), (int)Math.Round(h * grow));
        }

        [ComImport, Guid("5b0d3235-4dba-4d44-865e-8f1d0e4fd04d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Bytes { void GetBuffer(out IntPtr at, out uint size); }

        /// <summary>Copies the answer out in one go. Asked for number by number it takes longer than the model itself.</summary>
        static void Take(TensorFloat t, float[] to)
        {
            using (t)
            using (global::Windows.Foundation.IMemoryBufferReference r = t.CreateReference())
            {
                IntPtr at;
                uint size;
                ((Bytes)r).GetBuffer(out at, out size);
                if (size != to.Length * 4L) throw new InvalidDataException("the picture model gave no usable answer");
                Marshal.Copy(at, to, 0, to.Length);
            }
        }

        static int Mirror(int i, int n)
        {
            if (n == 1) return 0;
            while (i < 0 || i >= n) i = i < 0 ? -i : 2 * n - 2 - i;
            return i;
        }

        static double Cubic(double x)
        {
            x = Math.Abs(x);
            return x < 1 ? 1.5 * x * x * x - 2.5 * x * x + 1 : x < 2 ? -0.5 * x * x * x + 2.5 * x * x - 4 * x + 2 : 0;
        }

        /// <summary>To exactly this size, larger or smaller.</summary>
        static BitmapSource Fit(BitmapSource f, int tw, int th)
        {
            int w = f.PixelWidth, h = f.PixelHeight;
            byte[] a = new byte[w * h * 4];
            f.CopyPixels(a, w * 4, 0);
            byte[] across = new byte[(long)tw * h * 4], o = new byte[(long)tw * th * 4];
            int[] fx, fy;
            float[][] sx, sy;
            Shares(w, tw, out fx, out sx);
            Shares(h, th, out fy, out sy);
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < tw; x++)
                {
                    float[] s = sx[x];
                    float b0 = 0, b1 = 0, b2 = 0;
                    for (int n = 0; n < s.Length; n++) { int p = (y * w + Math.Max(0, Math.Min(w - 1, fx[x] + n))) * 4; b0 += s[n] * a[p]; b1 += s[n] * a[p + 1]; b2 += s[n] * a[p + 2]; }
                    int to = (y * tw + x) * 4;
                    across[to] = Whole8(b0);
                    across[to + 1] = Whole8(b1);
                    across[to + 2] = Whole8(b2);
                }
            });
            Parallel.For(0, th, y =>
            {
                float[] s = sy[y], sum = new float[tw * 4];
                for (int n = 0; n < s.Length; n++)
                {
                    int row = Math.Max(0, Math.Min(h - 1, fy[y] + n)) * tw * 4;
                    float v = s[n];
                    for (int x = 0; x < sum.Length; x++) sum[x] += v * across[row + x];
                }
                for (int x = 0; x < sum.Length; x++) o[y * tw * 4 + x] = Whole8(sum[x]);
            });
            BitmapSource r = BitmapSource.Create(tw, th, 96, 96, PixelFormats.Bgr32, null, o, tw * 4);
            r.Freeze();
            return r;
        }

        static byte Whole8(float v) { return v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)(v + 0.5f); }

        static void Shares(int from, int to, out int[] start, out float[][] share)
        {
            double k = Math.Max(1, (double)from / to);
            start = new int[to];
            share = new float[to][];
            int n = (int)Math.Ceiling(4 * k) + 1;
            for (int i = 0; i < to; i++)
            {
                double at = (i + 0.5) * from / to - 0.5, sum = 0;
                start[i] = (int)Math.Ceiling(at - 2 * k);
                share[i] = new float[n];
                for (int j = 0; j < n; j++) { double v = Cubic((start[i] + j - at) / k); share[i][j] = (float)v; sum += v; }
                for (int j = 0; j < n; j++) share[i][j] /= (float)sum;
            }
        }
    }
}
