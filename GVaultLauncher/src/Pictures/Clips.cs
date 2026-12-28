using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GVault
{
    public class Clip
    {
        public string File;
        public double Seconds; // 0 when unknown: the player finds out
        public double Start = -1; // where in the trailer it begins, in seconds; -1 when unknown
        public bool Old;       // from before 3.9.21: played, and replaced for next time
    }

    /// <summary>
    /// Short silent videos to play behind a game: the user's own file, or a part from the middle of the
    /// game's Steam trailer. Trailer parts are kept in data\clips, the longest unused going first.
    /// </summary>
    public class ClipService
    {
        const double Length = 24;
        const long MaxBytes = 500L * 1024 * 1024;
        /// <summary>Where in the trailer each part starts. Beginnings and ends are mostly logos.</summary>
        static readonly double[] Starts = { 0.3, 0.5, 0.15, 0.65 };
        public const int Parts = 8; // the second four come from the game's second trailer, if there is one

        readonly HashSet<string> none = new HashSet<string>(); // no trailer; asked again next start
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        enum Result { Saved, NoTrailer, Dropped }

        readonly object asking = new object();
        Game wanted;
        volatile int request; // goes up whenever the user turns to something else, also away and back
        /// <summary>Lets the self-test slow a download down.</summary>
        public static Action<int> BeforePiece;
        public event Action<Game> Ready;

        public ClipService()
        {
            foreach (ThreadStart work in new ThreadStart[] { Work, WorkAhead })
            {
                Thread t = new Thread(work);
                t.IsBackground = true;
                t.Priority = ThreadPriority.BelowNormal;
                t.Start();
            }
        }

        // ---- Ahead ----

        readonly LinkedList<Game> soon = new LinkedList<Game>();
        volatile Game doing; // the one Work is fetching

        /// <summary>The games the user may look at next: their videos are fetched while nothing else is.</summary>
        public void Soon(IEnumerable<Game> games)
        {
            lock (soon)
            {
                soon.Clear();
                foreach (Game g in games) soon.AddLast(g);
                Monitor.PulseAll(soon);
            }
        }

        void WorkAhead()
        {
            while (true)
            {
                Game g;
                lock (soon)
                {
                    if (soon.Count == 0) { Monitor.Wait(soon); continue; }
                    g = soon.First.Value;
                    soon.RemoveFirst();
                }
                while (doing != null && doing != g) Thread.Sleep(200);
                try
                {
                    // Another game is being looked at now: that one first, and this one after it.
                    if (Fetch(g, g.ClipPart, () => doing != null && doing != g) == Result.Dropped) lock (soon) { if (!soon.Contains(g)) soon.AddFirst(g); }
                }
                catch (Exception e) { Log.Error("Video for " + g.Title, e); }
            }
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> gates = new System.Collections.Concurrent.ConcurrentDictionary<string, object>();

        /// <summary>One at a time for each game, so the one who comes second finds the finished video.</summary>
        Result Fetch(Game g, int part, Func<bool> dropped)
        {
            string key = g.Id + "|" + part;
            lock (gates.GetOrAdd(g.Id, k => new object()))
            {
                lock (none) if (none.Contains(key)) return Result.NoTrailer;
                Clip have = Local(g);
                if (have != null && !have.Old) return Result.Saved;
                Result got = Get(g, part, dropped);
                if (got == Result.NoTrailer)
                {
                    lock (none) none.Add(key);
                    Log.Write("Video for " + g.Title + ": no trailer");
                }
                return got;
            }
        }

        /// <summary>It has none, as far as is known.</summary>
        public bool Without(Game g) { lock (none) return none.Contains(g.Id + "|" + g.ClipPart); }

        static string Prefix(Game g) { return Titles.Safe(g.Id) + "."; }

        /// <summary>What can be played right now, or null.</summary>
        public static Clip Local(Game g)
        {
            if (!string.IsNullOrEmpty(g.CustomClip) && File.Exists(g.CustomClip)) return new Clip { File = g.CustomClip };
            if (!Directory.Exists(Paths.Clips)) return null;
            // Named game.part.milliseconds.lines.start.mp4, without the start until version 3.9.20 and without the lines until 2.6
            string f = Directory.GetFiles(Paths.Clips, Prefix(g) + g.ClipPart + ".*.mp4").OrderByDescending(x => Path.GetFileName(x).Split((char)46).Length).FirstOrDefault();
            int ms;
            if (f == null || !int.TryParse(Path.GetFileName(f).Split('.')[2], out ms)) return null;
            // Remembers it was used, but rarely: touching a file while it plays makes the player skip.
            try { if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-1)) File.SetLastWriteTimeUtc(f, DateTime.UtcNow); } catch (IOException) { }
            string[] named = Path.GetFileName(f).Split((char)46);
            int start;
            return new Clip { File = f, Seconds = ms / 1000.0, Old = named.Length < 6, Start = named.Length > 5 && int.TryParse(named[4], out start) ? start / 1000.0 : -1 };
        }

        /// <summary>Fetches the clip of the game being looked at. Asking for another game drops the last request.</summary>
        public void Want(Game g)
        {
            lock (asking)
            {
                if (g != wanted) { wanted = g; request++; }
            }
            if (g != null) wake.Set();
        }

        static volatile string playing;
        static bool Plays(string file) { return string.Equals(file, playing, StringComparison.OrdinalIgnoreCase); }

        /// <summary>This one is on the screen from now on. Its file stays as long: it is opened again for every round.</summary>
        public static void Shown(Game g, Clip c)
        {
            playing = c.File;
            if (c.Old || c.File == g.CustomClip) return;
            // What was still playing when the new one came, and other parts of the trailer.
            foreach (string f in Directory.GetFiles(Paths.Clips, Prefix(g) + "*.mp4"))
                if (!Plays(f)) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>Forgets a clip that would not play.</summary>
        public void Broken(Game g, string file)
        {
            // Only our own downloads: the user's file is never touched, and says nothing about the trailer.
            if (string.Equals(file, g.CustomClip, StringComparison.OrdinalIgnoreCase)) return;
            if (!Path.GetFullPath(file).StartsWith(Path.GetFullPath(Paths.Clips) + "\\", StringComparison.OrdinalIgnoreCase)) return;
            lock (none) none.Add(g.Id + "|" + g.ClipPart);
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>It is another game than was thought: its video is not this one's.</summary>
        public void Forget(Game g)
        {
            lock (none) none.RemoveWhere(k => k.StartsWith(g.Id + "|"));
            if (!Directory.Exists(Paths.Clips)) return;
            foreach (string f in Directory.GetFiles(Paths.Clips, Prefix(g) + "*.mp4"))
                try { File.Delete(f); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }

        void Work()
        {
            while (true)
            {
                wake.WaitOne();
                Game g;
                int mine;
                lock (asking) { g = wanted; mine = request; }
                if (g == null) continue;
                int part = g.ClipPart;
                try
                {
                    doing = g;
                    // Whatever was asked for since then has already set "wake", so it is next.
                    if (Fetch(g, part, () => mine != request) == Result.Dropped || mine != request) continue;
                    Action<Game> r = Ready;
                    if (r != null) r(g); // also when there is none, so the music does not wait for it
                }
                catch (Exception e) { Log.Error("Video for " + g.Title, e); } // offline: tried again on the next visit
                finally { doing = null; }
            }
        }

        // ---- Fetching ----

        /// <summary>Dropped means the user moved on, which says nothing about whether there is a trailer.</summary>
        Result Get(Game g, int part, Func<bool> dropped)
        {
            List<string> movies = new List<string>();
            foreach (string id in MusicService.StorePages(g))
            {
                movies = MusicService.Movies(id).Select(m => Json.Str(m, "hls_h264")).Where(m => m != null).ToList();
                if (movies.Count > 0) break;
            }
            if (movies.Count == 0) return Result.NoTrailer;

            Uri master = new Uri(movies[part / Starts.Length % movies.Count]);
            int lines;
            string best = PickSize(MusicService.Master(master.AbsoluteUri), Math.Min(Power.Light ? 720 : 1080, BigPicture.ScreenHeight), out lines);
            if (best == null) return Result.NoTrailer;
            Uri list = new Uri(master, best);
            string text = Net.Text(list.AbsoluteUri);
            Match init = Regex.Match(text, "#EXT-X-MAP:URI=\"([^\"]+)\"");
            List<KeyValuePair<string, double>> all = Pieces(text);
            if (!init.Success || all.Count == 0) return Result.NoTrailer;
            if (dropped()) return Result.Dropped;

            List<KeyValuePair<string, double>> use = Window(all, Starts[part % Starts.Length]);
            byte[][] got = new byte[use.Count][];
            byte[] head = Net.Bytes(new Uri(list, init.Groups[1].Value).AbsoluteUri);
            try
            {
                Parallel.For(0, use.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
                {
                    if (dropped()) return;
                    Action<int> hold = BeforePiece;
                    if (hold != null) hold(i);
                    got[i] = Net.Bytes(new Uri(list, use[i].Key).AbsoluteUri);
                });
            }
            catch (AggregateException e) { throw e.InnerException; }
            if (got.Contains(null)) return Result.Dropped;

            int from, count;
            Lively(got.Select((b, i) => b.Length / use[i].Value).ToList(), use.Select(p => p.Value).ToList(), out from, out count);
            int start = (int)((all.TakeWhile(p => p.Key != use[0].Key).Sum(p => p.Value) + use.Take(from).Sum(p => p.Value)) * 1000);
            int ms = (int)(use.Skip(from).Take(count).Sum(p => p.Value) * 1000);

            Directory.CreateDirectory(Paths.Clips);
            string tmp = Path.Combine(Paths.Clips, Guid.NewGuid().ToString("N") + ".tmp");
            using (FileStream f = File.Create(tmp)) Mp4.Join(new[] { head }.Concat(got.Skip(from).Take(count)), f);
            foreach (string old in Directory.GetFiles(Paths.Clips, Prefix(g) + "*.mp4"))
                if (!Plays(old)) try { File.Delete(old); } catch (IOException) { } // the one on the screen goes when another is shown
            string to = Path.Combine(Paths.Clips, Prefix(g) + part + "." + ms + "." + lines + "." + start + ".mp4");
            if (File.Exists(to)) File.Delete(tmp); else File.Move(tmp, to);
            Log.Write("Video for " + g.Title + ": " + ms / 1000 + " s, " + lines + "p, " + new FileInfo(to).Length / 1024 + " KB");
            Prune(to);
            return Result.Saved;
        }

        /// <summary>As sharp as the screen can show, and no more.</summary>
        public static string PickSize(string master, int limit, out int lines)
        {
            string best = null;
            int top = 0;
            foreach (Match m in Regex.Matches(master, @"#EXT-X-STREAM-INF:[^\r\n]*RESOLUTION=\d+x(\d+)[^\r\n]*\r?\n([^#\r\n]+)"))
            {
                int h = int.Parse(m.Groups[1].Value);
                bool better = best == null || (h <= limit ? h > top || top > limit : h < top);
                if (better) { top = h; best = m.Groups[2].Value.Trim(); }
            }
            lines = top;
            return best;
        }

        /// <summary>The playlist's files with how many seconds each lasts.</summary>
        public static List<KeyValuePair<string, double>> Pieces(string list)
        {
            List<KeyValuePair<string, double>> r = new List<KeyValuePair<string, double>>();
            foreach (Match m in Regex.Matches(list, @"#EXTINF:([\d.]+)[^\r\n]*\r?\n(?:#[^\r\n]*\r?\n)*([^#\r\n]+)"))
                r.Add(new KeyValuePair<string, double>(m.Groups[2].Value.Trim(), double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)));
            return r;
        }

        /// <summary>About 24 seconds from the given place, staying clear of the closing logos.</summary>
        public static List<KeyValuePair<string, double>> Window(List<KeyValuePair<string, double>> all, double start)
        {
            double total = all.Sum(p => p.Value);
            if (total <= Length + 6) return all;
            double from = Math.Min(total * start, total - Length - 5), at = 0;
            List<KeyValuePair<string, double>> r = new List<KeyValuePair<string, double>>();
            foreach (KeyValuePair<string, double> p in all)
            {
                if (at + 0.01 >= from && r.Sum(x => x.Value) < Length) r.Add(p);
                at += p.Value;
            }
            return r;
        }

        /// <summary>
        /// Black screens and plain title cards compress to almost nothing, so the longest run without
        /// such pieces is used. If that leaves under 8 seconds, everything is.
        /// </summary>
        public static void Lively(List<double> rates, List<double> seconds, out int from, out int count)
        {
            double limit = rates.OrderBy(x => x).ElementAt(rates.Count / 2) * 0.3, best = 0;
            from = 0;
            count = rates.Count;
            for (int i = 0; i < rates.Count; i++)
            {
                double sum = 0;
                int n = i;
                while (n < rates.Count && rates[n] >= limit) sum += seconds[n++];
                if (sum > best + 0.01 && sum >= 8) { best = sum; from = i; count = n - i; }
            }
        }

        static void Prune(string keep)
        {
            // Left by a download that was cut off.
            foreach (FileInfo f in new DirectoryInfo(Paths.Clips).GetFiles("*.tmp").Where(x => x.LastWriteTimeUtc < DateTime.UtcNow.AddHours(-1)))
                try { f.Delete(); } catch (IOException) { }
            long sum = 0;
            foreach (FileInfo f in new DirectoryInfo(Paths.Clips).GetFiles("*.mp4").OrderByDescending(x => x.LastWriteTimeUtc))
            {
                sum += f.Length;
                if (sum <= MaxBytes || f.FullName == keep || Plays(f.FullName)) continue;
                try { f.Delete(); } catch (IOException) { }
            }
        }
    }
}
