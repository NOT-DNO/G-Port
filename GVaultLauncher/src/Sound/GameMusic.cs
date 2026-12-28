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
    public class MusicTrack
    {
        public string Name, Album, Url;
    }

    /// <summary>
    /// Gives every game its own music without setup. In order: the main menu song in the game's own files,
    /// an official soundtrack preview (Apple Music and Deezer), one that others made of the game's theme, any
    /// other music in the game's files, the sound of its official Steam trailer. Only the address is remembered; the sound itself is buffered in a temp folder that is
    /// emptied on exit. A file or track picked by the user always wins.
    /// </summary>
    public class MusicService
    {
        const int Current = 2;
        /// <summary>About three minutes at most, so nearly every trailer is whole and can go with its picture. The self-test takes fewer.</summary>
        public static int TrailerPieces = 80;
        const int Hands = 9, Near = 14;
        /// <summary>How fast it goes, for the time that is left.</summary>
        public readonly Pace Pace = new Pace(Hands - 1);
        readonly LibraryStore store;
        readonly LinkedList<Game> queue = new LinkedList<Game>(); // also the lock for the four below
        readonly HashSet<Game> going = new HashSet<Game>();
        readonly Dictionary<Game, DateTime> failed = new Dictionary<Game, DateTime>();
        volatile Game now; // the user is looking at it
        volatile bool ready;
        readonly SemaphoreSlim disk = new SemaphoreSlim(2); // reading games' files at once
        readonly string buffer = Path.Combine(Path.GetTempPath(), "GVaultMusic" + System.Diagnostics.Process.GetCurrentProcess().Id);
        /// <summary>Everything is looked up and the home row is preloaded.</summary>
        public bool Ready { get { return ready && Pending == 0; } }
        public event Action<Game> Updated;
        public int Pending { get { lock (queue) return queue.Count + going.Count; } }
        /// <summary>Its music is still being looked for.</summary>
        public bool Looking(Game g) { lock (queue) return going.Contains(g) || queue.Contains(g); }

        public MusicService(LibraryStore s)
        {
            store = s;
            for (int i = 0; i < Hands; i++)
            {
                int me = i;
                Thread t = new Thread(() => Work(me));
                t.IsBackground = true;
                t.Priority = me == 0 ? ThreadPriority.Normal : ThreadPriority.BelowNormal;
                t.Start();
            }
            Thread p = new Thread(Improve);
            p.IsBackground = true;
            p.Priority = ThreadPriority.BelowNormal;
            p.Start();
        }

        static bool Wants(Game g) { return !g.IsApp && g.Installed && !g.MusicPicked && (g.MusicVersion < Current || (Missing(g) && g.MusicLook < Clock.Now - 20 * 3600)); }

        /// <summary>Nothing was found for it. It has the menu music until something is, which is tried again another day.</summary>
        public static bool Missing(Game g) { return !g.IsApp && !g.MusicPicked && string.IsNullOrEmpty(g.Music) && string.IsNullOrEmpty(g.CustomMusic); }

        /// <summary>Looked for anew at once: it is another game than was thought, or the user asked.</summary>
        public void Again(Game g, bool first)
        {
            g.MusicLook = 0;
            lock (queue) failed.Remove(g);
            Queue(g, first);
        }

        public void QueueMissing()
        {
            if (!store.Settings.GameMusic) return;
            lock (store.Gate)
                foreach (Game g in store.Games.Where(Wants).OrderByDescending(x => x.LastPlayed)) Queue(g, false);
        }

        /// <summary>The game the user is looking at goes first, and has a worker of its own.</summary>
        public void Queue(Game g, bool first)
        {
            if (first) now = g;
            if (!Wants(g) || (!store.Settings.OnlineMusic && inside.ContainsKey(g.Id))) return;
            lock (queue)
            {
                DateTime at;
                if (going.Contains(g) || (failed.TryGetValue(g, out at) && at > DateTime.UtcNow.AddSeconds(-60))) return;
                if (queue.Contains(g)) { if (!first) return; queue.Remove(g); }
                if (queue.Count + going.Count == 0) Pace.Begin();
                if (first) queue.AddFirst(g); else queue.AddLast(g);
                Monitor.PulseAll(queue);
            }
        }

        /// <summary>The first worker takes only the game being looked at. The others take what comes, and the second fills the temp folder when all is found.</summary>
        void Work(int me)
        {
            bool ahead = me == 1;
            while (true)
            {
                Game g = null;
                lock (queue)
                {
                    if (queue.Count > 0 && (me > 0 || queue.First.Value == now)) { g = queue.First.Value; queue.RemoveFirst(); going.Add(g); }
                    else if (!ahead || queue.Count + going.Count > 0) { Monitor.Wait(queue); continue; }
                }
                if (g == null) { Ahead(); ahead = false; ready = true; continue; }
                if (me == 1) ahead = true;
                ready = false;
                bool found = false, again = false;
                try
                {
                    NameFinder.Ensure(g, store.Settings.OnlineArt);
                    string title = g.Title;
                    int half;
                    MusicTrack t = Find(g, out half);
                    if (title != g.Title && g.Matched) again = true; // the user has said meanwhile what it is
                    else if (!g.MusicPicked && (t != null || store.Settings.OnlineMusic))
                    {
                        g.Music = t == null ? null : t.Url;
                        g.MusicName = t == null ? null : t.Name;
                        g.MusicVersion = Current;
                        g.MusicHalf = half;
                        g.MusicLook = Clock.Now;
                        found = t != null;
                        Log.Write("Music for " + g.Title + ": " + (t == null ? "none found" : t.Name + " <" + t.Url + ">"));
                    }
                }
                catch (Exception e) // offline: tried again later
                {
                    lock (queue) failed[g] = DateTime.UtcNow;
                    Log.Error("Finding music for " + g.Title, e);
                    if (tries.AddOrUpdate(g.Id, 1, (k, n) => n + 1) <= 3)
                    {
                        Timer t = null;
                        t = new Timer(delegate { t.Dispose(); Queue(g, false); }, null, 62000, Timeout.Infinite);
                    }
                }
                lock (queue) { going.Remove(g); Pace.Done(); Monitor.PulseAll(queue); }
                if (again) Again(g, false);
                if (Pending == 0) store.SaveLibrary();
                Action<Game> u = Updated;
                if (u != null) u(g);
                // On the home row it is loaded at once, not when all the others have been found.
                if (found && Closest().Contains(g)) Prepare(g);
            }
        }
        readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> tries = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();

        // ---- Finding ----

        class Own { public MusicTrack Track; public int Score; }
        /// <summary>What was in each game's files, so those are searched once and not again whenever the internet fails.</summary>
        readonly System.Collections.Concurrent.ConcurrentDictionary<string, Own> inside = new System.Collections.Concurrent.ConcurrentDictionary<string, Own>();

        /// <summary>half: 0 if everybody was asked, else what MusicHalf says.</summary>
        MusicTrack Find(Game g, out int half)
        {
            half = 0;
            int top = -1;
            bool all = true;
            // For the game on the screen everything is asked at once. The others go step by step, which is less work.
            bool haste = g == now;
            Task<MusicTrack> net = haste && store.Settings.OnlineMusic ? Task.Run(() => Online(g, out top, out all)) : null, film = haste && store.Settings.OnlineMusic ? Task.Run(() => Trailer(g)) : null;
            Own own;
            if (!inside.TryGetValue(g.Id, out own))
            {
                bool mine = false;
                while (g != now && !(mine = disk.Wait(100))) { }
                try { own = inside.GetOrAdd(g.Id, id => InGameFolder(g)); }
                finally { if (mine) disk.Release(); }
            }
            if (own.Score >= MenuSongs.Sure || !store.Settings.OnlineMusic) return own.Track;
            MusicTrack best = net == null ? Online(g, out top, out all) : net.GetAwaiter().GetResult();
            if (!all) half = 2 + top;
            return best ?? own.Track ?? (film == null ? Trailer(g) : film.GetAwaiter().GetResult()) ?? Listed(g) ?? Series(g);
        }
        static Own InGameFolder(Game g)
        {
            Own o = new Own();
            if (g.Platform != "PC" || string.IsNullOrEmpty(g.InstallDir) || !Directory.Exists(g.InstallDir) || Shared(g.InstallDir)) return o;
            try { o.Track = MenuSongs.Find(g.InstallDir, out o.Score); }
            catch (Exception e) { Log.Error("Looking for the menu song of " + g.Title, e); }
            return o;
        }

        /// <summary>A folder that holds more than this game: a drive, the desktop, Program Files. Music there is not the game's.</summary>
        static bool Shared(string folder)
        {
            string f = Path.GetFullPath(folder).TrimEnd('\\');
            if (Path.GetPathRoot(f).TrimEnd('\\') == f) return true;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (string s in new[] { home, Path.Combine(home, "Downloads") }.Concat(((Environment.SpecialFolder[])Enum.GetValues(typeof(Environment.SpecialFolder))).Select(Environment.GetFolderPath)))
                if (s.Length > 0 && (s.TrimEnd('\\') + "\\").StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        /// <summary>Games whose own soundtrack is the film's, so the film album is the right one.</summary>
        static readonly HashSet<string> UsesFilmMusic = new HashSet<string> { "warriors" };

        /// <summary>
        /// An album counts only if its name is the game's name plus words like "Original Game Soundtrack".
        /// That keeps out films, bands and sequels that share a name.
        /// </summary>
        public static bool IsSoundtrackOf(string album, string title)
        {
            string key = Titles.Key(title), a = Titles.Key(album);
            if (key.Length < 3 || !a.StartsWith(key)) return false;
            string rest = a.Substring(key.Length);
            if (UsesFilmMusic.Contains(key)) rest = rest.Replace("motionpicture", "");
            if (!Regex.IsMatch(rest, "soundtrack|ost|score|music|volume")) return false;
            return Regex.Replace(rest, "original|official|soundtrack|video|game|ost|score|music|from|the|deluxe|expanded|extended|complete|edition|volume|vol|alpha|playstation|selections|and|[0-9]", "").Length == 0;
        }

        static int Rank(string track, string title)
        {
            string t = track.ToLowerInvariant();
            int less = Regex.IsMatch(t, @"\b(remix|trap|techno|dubstep|phonk|slowed|sped up|nightcore|8.?bit)\b") ? 75 : 0; // the song as it is comes first
            return Plainly(t, track, title) - less;
        }

        static int Plainly(string t, string track, string title)
        {
            if (Regex.IsMatch(t, "main theme|main menu|main title|title theme|menu theme")) return 100;
            if (Regex.IsMatch(t, @"\b(theme|menu|title|overture)\b")) return 70;
            string k = Titles.Key(track);
            return k.Length > 3 && Titles.Key(title).Contains(k) ? 60 : 0;
        }

        /// <summary>
        /// Music that others made of a game's theme: its name is the game's, or the part after the colon, plus words like
        /// "main theme" and "piano cover". Anything else in the name may be another thing altogether.
        /// </summary>
        public static bool IsFanMusicOf(string track, string title)
        {
            string name = Titles.Key(track), key = Titles.Key(title);
            int colon = title.IndexOf(':');
            string first = colon > 0 ? title.Substring(0, colon) : "", second = colon > 0 ? Titles.Key(title.Substring(colon + 1)) : "";
            string found = key.Length >= 5 && name.Contains(key) ? key : second.Length >= 8 && name.Contains(second) ? second : null;
            if (found == null || !Regex.IsMatch(track, @"\b(theme|menu|title|soundtrack|ost)\b", RegexOptions.IgnoreCase)) return false;
            string rest = name.Remove(name.IndexOf(found), found.Length), letters = string.Concat(first.Split(' ').Where(w => w.Length > 0).Select(w => char.ToLowerInvariant(w[0])));
            if (Titles.Key(first).Length > 0) rest = rest.Replace(Titles.Key(first), "");
            if (letters.Length > 1 && rest.StartsWith(letters)) rest = rest.Substring(letters.Length);
            return Regex.Replace(rest, "soundtrack|original|official|orchestral|orchestra|acoustic|instrumental|version|theme|music|title|cover|piano|guitar|violin|metal|epic|main|menu|screen|video|game|song|from|the|for|ost|in", "").Length == 0;
        }

        /// <summary>From the game's own album if there is one, else what others made of its theme.</summary>
        /// <param name="top">How good it is: 300 the main theme of its own album, 200 and more another song of that, less for others' music, -1 for none.</param>
        /// <param name="all">False if Apple, which allows few questions, could not be asked now. Nobody waits for it: Improve asks later.</param>
        MusicTrack Online(Game g, out int top, out bool all)
        {
            MusicTrack best = null;
            all = true;
            top = -1;
            string[] ask = Questions(g.Title);
            Task<List<MusicTrack>> second = Task.Run(() => Asked(() => Deezer(ask[1], 50, g == now)));
            Better(g.Title, Asked(() => Deezer(ask[0], 50, g == now)), ref best, ref top);
            Better(g.Title, second.GetAwaiter().GetResult(), ref best, ref top);
            foreach (string a in ask)
            {
                if (top == 300) break;
                if (!MayAsk(g == now)) { all = false; break; }
                Better(g.Title, Asked(() => Apple(a, 50)), ref best, ref top);
                if (top >= 200) break;
            }
            return best;
        }

        static string[] Questions(string title) { return new[] { title + " soundtrack", title + " main theme" }; }

        static void Better(string title, List<MusicTrack> list, ref MusicTrack best, ref int top)
        {
            foreach (MusicTrack t in list)
            {
                int r = IsSoundtrackOf(t.Album, title) ? 200 + Rank(t.Name, title) : IsFanMusicOf(t.Name, title) ? Rank(t.Name, title) : -1;
                if (r > top) { top = r; best = t; }
            }
        }

        /// <summary>
        /// When all games have been looked up: Apple is asked about those it had no time for, one after another, first those without music.
        /// Nobody notices, and a song that is being heard is not changed. What is left goes on at the next start.
        /// </summary>
        void Improve()
        {
            while (true)
            {
                Game g = null;
                if (store.Settings.GameMusic && store.Settings.OnlineMusic && Pending == 0)
                    lock (store.Gate) g = store.Games.Where(x => x.MusicHalf > 0 && x.Installed && !x.IsApp && !x.MusicPicked && x.MusicVersion == Current && (x != now || Missing(x))).OrderByDescending(x => Missing(x)).ThenBy(x => x.MusicHalf).ThenByDescending(x => x.LastPlayed).FirstOrDefault();
                if (g == null) { Thread.Sleep(2000); continue; }
                try
                {
                    string title = g.Title;
                    int half = g.MusicHalf, top = half - 2;
                    MusicTrack best = null;
                    foreach (string a in Questions(title))
                    {
                        while (!MayAsk(false)) Thread.Sleep(500);
                        Better(title, Asked(() => Apple(a, 50)), ref best, ref top);
                        if (top >= 200) break;
                    }
                    if (g.Title != title || g.MusicHalf != half || g.MusicPicked) continue; // it is another game now
                    if (best != null)
                    {
                        if (g == now && !Missing(g)) continue; // the user looks at it: after that
                        g.Music = best.Url;
                        g.MusicName = best.Name;
                        Log.Write("Better music for " + title + ": " + best.Name + " <" + best.Url + ">");
                    }
                    g.MusicHalf = 0;
                    Action<Game> u = Updated;
                    if (best != null && u != null) u(g);
                    if (best != null && Closest().Contains(g)) Prepare(g);
                    lock (store.Gate) if (store.Games.All(x => x.MusicHalf == 0)) g = null;
                    if (g == null) store.SaveLibrary();
                }
                catch (Exception e) { Log.Error("Better music for " + g.Title, e); Thread.Sleep(60000); } // offline
            }
        }

        /// <summary>
        /// Many games play songs by known bands, and have no album of their own. Players keep those songs in lists named after the game.
        /// A song that is in several such lists is the game's; one list alone counts only if its name can mean nothing else.
        /// </summary>
        static MusicTrack Listed(Game g)
        {
            string key = Titles.Key(g.Title);
            if (key.Length < 5) return null;
            object found = AskDeezer("search/playlist?limit=40&q=" + Plain(g.Title));
            List<string> lists = new List<string>();
            foreach (object p in Items(Json.Get(found, "data")))
            {
                int n;
                if (!int.TryParse(Json.Str(p, "nb_tracks"), out n) || n < 5 || n > 130 || !IsListOf(Json.Str(p, "title"), g.Title)) continue;
                lists.Add(Json.Str(p, "id"));
                if (lists.Count == 6) break;
            }
            if (lists.Count == 0) return null;
            Dictionary<string, KeyValuePair<MusicTrack, HashSet<string>>> songs = new Dictionary<string, KeyValuePair<MusicTrack, HashSet<string>>>();
            HashSet<string> copies = new HashSet<string>(); // the same list, kept by another
            int own = 0;
            object[] answers = new object[lists.Count];
            try { Parallel.For(0, lists.Count, i => answers[i] = AskDeezer("playlist/" + lists[i] + "/tracks?limit=130")); }
            catch (AggregateException e) { throw e.InnerException; }
            for (int n = 0; n < lists.Count; n++)
            {
                string id = lists[n];
                List<object> tracks = Items(Json.Get(answers[n], "data")).Where(t => !string.IsNullOrEmpty(Json.Str(t, "preview"))).ToList();
                if (tracks.Count == 0 || !copies.Add(string.Join(",", tracks.Select(t => Json.Str(t, "id")).OrderBy(x => x).ToArray()))) continue;
                own++;
                foreach (object t in tracks)
                {
                    string name = Json.Str(t, "title") ?? "", one = Titles.Key(Regex.Replace(name, @"[(\[].*", "")) + "|" + Titles.Key(Json.Str(t, "artist", "name"));
                    if (!songs.ContainsKey(one)) songs[one] = new KeyValuePair<MusicTrack, HashSet<string>>(new MusicTrack { Name = name + "  \u00B7  " + Json.Str(t, "artist", "name"), Album = "", Url = "deezer:" + Json.Str(t, "id") }, new HashSet<string>());
                    songs[one].Value.Add(id);
                }
            }
            if (songs.Count == 0) return null;
            KeyValuePair<MusicTrack, HashSet<string>> best = songs.Values.OrderByDescending(s => s.Value.Count).First();
            bool plain = Regex.IsMatch(g.Title, @"\d") || g.Title.Trim().Split((char)32).Length > 2; // "Bully" may be the name of any list, "NBA 06" is not
            return best.Value.Count >= 2 || (own == 1 && plain) ? best.Key : null;
        }

        /// <summary>A list called after the game, and nothing else.</summary>
        public static bool IsListOf(string list, string title)
        {
            string l = Titles.Key(list), key = Titles.Key(title);
            return l.StartsWith(key) && Regex.Replace(l.Substring(key.Length), "original|official|soundtrack|video|game|ost|music|songs|full|complete|the", "").Length == 0;
        }

        /// <summary>The last try: music of the series the game belongs to, such as "Crash Bandicoot" for "Crash Bandicoot: The Wrath of Cortex".</summary>
        public static string SeriesOf(string title)
        {
            int colon = title.IndexOf((char)58);
            string s = colon > 0 ? title.Substring(0, colon) : title;
            s = Regex.Replace(s, @"\s+(\d+|[IVX]+)$", "").Trim();
            return Titles.Key(s).Length < 8 || Titles.Key(s) == Titles.Key(title) ? null : s; // a short one may be anything
        }

        static MusicTrack Series(Game g)
        {
            string s = SeriesOf(g.Title);
            if (s == null) return null;
            foreach (string ask in new[] { s + " soundtrack", s + " main theme" })
            {
                MusicTrack best = Asked(() => Deezer(ask, 50)).Where(t => IsSoundtrackOf(t.Album, s) || IsFanMusicOf(t.Name, s)).OrderByDescending(t => Rank(t.Name, s)).FirstOrDefault();
                if (best != null) return best;
            }
            return null;
        }

        /// <summary>An answer such as "too many questions" counts as nothing found, so the other places still help. No internet at all does not.</summary>
        static List<MusicTrack> Asked(Func<IEnumerable<MusicTrack>> search)
        {
            try { return search().ToList(); }
            catch (WebException e)
            {
                if (e.Response == null) throw;
                Log.Error("Searching for music", e);
                return new List<MusicTrack>();
            }
        }

        public static List<MusicTrack> Search(string text)
        {
            IEnumerable<MusicTrack> apple = MayAsk(true) ? Asked(() => Apple(text, 14)) : new List<MusicTrack>();
            return apple.Concat(Asked(() => Deezer(text, 10))).ToList();
        }

        static readonly Queue<DateTime> asked = new Queue<DateTime>();

        /// <summary>
        /// Apple allows about 20 searches a minute. They may come all at once, so the first games need not wait; four are
        /// kept for the game on the screen. False if none is left.
        /// </summary>
        static bool MayAsk(bool haste)
        {
            lock (asked)
            {
                while (asked.Count > 0 && asked.Peek() < DateTime.UtcNow.AddSeconds(-62)) asked.Dequeue();
                if (asked.Count >= (haste ? 19 : 15)) return false;
                asked.Enqueue(DateTime.UtcNow);
                return true;
            }
        }

        static readonly Queue<DateTime> deezer = new Queue<DateTime>();

        /// <summary>
        /// Deezer allows 50 questions in 5 seconds, and says so in an answer that looks like any other. Some are kept for the game on
        /// the screen, so its song never waits for the search behind it.
        /// </summary>
        static object AskDeezer(string what, bool haste = false)
        {
            for (int tries = 0; ; tries++)
            {
                while (true)
                {
                    lock (deezer)
                    {
                        while (deezer.Count > 0 && deezer.Peek() < DateTime.UtcNow.AddSeconds(-5.5)) deezer.Dequeue();
                        if (deezer.Count < (haste ? 46 : 34)) { deezer.Enqueue(DateTime.UtcNow); break; }
                    }
                    Thread.Sleep(haste ? 30 : 100);
                }
                object r = Net.Json("https://api.deezer.com/" + what);
                if (Json.Str(r, "error", "code") != "4") return r;
                if (tries == 8) throw new InvalidOperationException("Deezer is asked too much"); // tried again later
                Thread.Sleep(1500);
            }
        }
        static string Plain(string s) { return Uri.EscapeDataString(Regex.Replace(s, @"[^\w' ]+", " ").Trim()); }

        static IEnumerable<MusicTrack> Apple(string text, int limit)
        {
            object r = Net.Json("https://itunes.apple.com/search?media=music&entity=song&country=US&limit=" + limit + "&term=" + Plain(text));
            foreach (object i in Items(Json.Get(r, "results")))
                if (Json.Str(i, "previewUrl") != null)
                    yield return new MusicTrack { Name = Json.Str(i, "trackName") ?? "", Album = Json.Str(i, "collectionName") ?? "", Url = Json.Str(i, "previewUrl") };
        }

        static IEnumerable<MusicTrack> Deezer(string text, int limit, bool haste = false)
        {
            object r = AskDeezer("search?limit=" + limit + "&q=" + Plain(text), haste);
            foreach (object i in Items(Json.Get(r, "data")))
                if (!string.IsNullOrEmpty(Json.Str(i, "preview")))
                    yield return new MusicTrack { Name = Json.Str(i, "title") ?? "", Album = Json.Str(i, "album", "title") ?? "", Url = "deezer:" + Json.Str(i, "id") }; // their links expire
        }

        static IEnumerable<object> Items(object list)
        {
            System.Collections.IList l = list as System.Collections.IList;
            return l == null ? Enumerable.Empty<object>() : l.Cast<object>();
        }

        /// <summary>What Steam said, for as long as the launcher is open: the music and the video ask the same things. A failure is asked again.</summary>
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<object>> told = new System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<object>>();

        public static T Once<T>(string key, Func<T> ask) where T : class
        {
            Lazy<object> one = told.GetOrAdd(key, k => new Lazy<object>(ask));
            try { return (T)one.Value; }
            catch { Lazy<object> gone; told.TryRemove(key, out gone); throw; }
        }

        /// <summary>The game's Steam pages, including a remaster's when the original is not sold there.</summary>
        public static List<string> StorePages(Game g)
        {
            string known = g.StorePage, id = g.Matched ? known : g.SteamId, title = g.Title;
            return Once("pages|" + known + "|" + title, () =>
            {
                List<string> ids = new List<string>();
                if (known != null) ids.Add(known);
                if (id == null)
                {
                    string key = Titles.Key(title);
                    object r = Net.Json("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Plain(title));
                    foreach (object i in Items(Json.Get(r, "items")))
                    {
                        string k = Titles.Key(Json.Str(i, "name"));
                        if (k == key || k == key + "definitiveedition" || k == key + "remastered" || k == key + "hd") ids.Add(Json.Str(i, "id"));
                    }
                }
                return ids.Distinct().ToList();
            });
        }

        public static List<object> Movies(string id)
        {
            return Once("movies|" + id, () => Items(Json.Get(Net.Json("https://store.steampowered.com/api/appdetails?l=english&cc=US&appids=" + id), id, "data", "movies")).ToList());
        }

        /// <summary>The list of a trailer's sizes and its sound.</summary>
        public static string Master(string url) { return Once("master|" + url, () => Net.Text(url)); }
        static MusicTrack Trailer(Game g)
        {
            foreach (string id in StorePages(g))
            {
                foreach (object m in Movies(id))
                {
                    string master = Json.Str(m, "hls_h264");
                    if (master == null) continue;
                    Match a = Regex.Match(Master(master), "TYPE=AUDIO[^\\n]*URI=\"([^\"]+)\"");
                    if (a.Success) return new MusicTrack { Name = Json.Str(m, "name") ?? "Official trailer", Url = "hls:" + new Uri(new Uri(master), a.Groups[1].Value).AbsoluteUri };
                }
            }
            return null;
        }

        // ---- Playing ----

        /// <summary>Gets a playable file for the game's track. The callback may run on any thread, with null if there is none.</summary>
        public void Fetch(Game g, Action<string> done)
        {
            string own = MusicFinder.For(g);
            if (own != null) { done(own); return; }
            string url = g.Music;
            if (string.IsNullOrEmpty(url)) { done(null); return; }
            if (url.Length > 2 && url[1] == ':') { done(File.Exists(url) ? url : null); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                string file = null;
                try { file = Buffer(url, g.InstallDir); }
                catch (WebException e)
                {
                    Log.Error("Loading music for " + g.Title, e);
                    // The address no longer exists, so look for a new one.
                    HttpWebResponse r = e.Response as HttpWebResponse;
                    if (r != null && r.StatusCode == HttpStatusCode.NotFound && !g.MusicPicked) { g.MusicVersion = 0; Queue(g, false); }
                }
                catch (Exception e)
                {
                    Log.Error("Loading music for " + g.Title, e);
                    // The game was updated, so its song is somewhere else now.
                    if (Inside(url) && !g.MusicPicked) { Own o; inside.TryRemove(g.Id, out o); g.Music = null; g.MusicVersion = 0; Queue(g, false); }
                }
                done(file);
            });
        }

        static bool Inside(string url) { return url.StartsWith("inside:"); }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<string>> loading = new System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<string>>();

        /// <summary>The song as a file. Whoever asks for one that is on its way waits for that, so nothing is loaded twice.</summary>
        string Buffer(string url, string folder)
        {
            string file = Path.Combine(buffer, Net.Hash(url) + (Inside(url) ? ".wav" : url.StartsWith("deezer:") ? ".mp3" : ".m4a"));
            if (File.Exists(file)) return file;
            Lazy<string> one = loading.GetOrAdd(file, f => new Lazy<string>(() => Load(url, folder, f)));
            try { return one.Value; }
            finally { Lazy<string> gone; loading.TryRemove(file, out gone); }
        }

        string Load(string url, string folder, string file)
        {
            Directory.CreateDirectory(buffer);
            if (File.Exists(file)) return file;
            if (Inside(url))
            {
                string part = file + "." + Guid.NewGuid().ToString("N");
                try { MenuSongs.Save(url, folder, part); File.Move(part, file); }
                catch (IOException) { if (!File.Exists(file)) throw; }
                finally { File.Delete(part); }
                return file;
            }
            byte[] data;
            if (url.StartsWith("hls:")) data = Pieces(url.Substring(4));
            else
            {
                if (url.StartsWith("deezer:")) url = Json.Str(AskDeezer("track/" + url.Substring(7), true), "preview");
                if (string.IsNullOrEmpty(url)) return null;
                data = Net.Bytes(url);
            }
            if (data == null || data.Length < 5000) return null;
            string tmp = file + "." + Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tmp, data);
            try { File.Move(tmp, file); } catch (IOException) { File.Delete(tmp); } // another request got there first
            return file;
        }

        static byte[] Pieces(string list)
        {
            Uri at = new Uri(list);
            string text = Net.Text(list);
            List<string> parts = text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0 && x[0] != '#').Take(TrailerPieces).ToList();
            Match init = Regex.Match(text, "#EXT-X-MAP:URI=\"([^\"]+)\"");
            if (init.Success) parts.Insert(0, init.Groups[1].Value);
            byte[][] got = new byte[parts.Count][];
            try { Parallel.For(0, parts.Count, new ParallelOptions { MaxDegreeOfParallelism = 10 }, i => got[i] = Net.Bytes(new Uri(at, parts[i]).AbsoluteUri)); }
            catch (AggregateException e) { throw e.InnerException; }
            if (init.Success)
                try
                {
                    // Without this Windows plays the pieces once and cannot go back to the start.
                    using (MemoryStream m = new MemoryStream()) { Mp4.Join(got, m); return m.ToArray(); }
                }
                catch (InvalidDataException e) { Log.Error("Joining music", e); } // played as it is
            return got.SelectMany(b => b).ToArray();
        }

        /// <summary>Has the games on the home row ready in advance, so their music starts at once.</summary>
        void Ahead()
        {
            Parallel.ForEach(Closest(), new ParallelOptions { MaxDegreeOfParallelism = 3 }, g => { if (Pending == 0) Prepare(g); }); // this runs again when the queue is empty
        }

        /// <summary>The games on the home row.</summary>
        List<Game> Closest() { lock (store.Gate) return store.Games.Where(g => !g.IsApp && g.Installed && !g.Hidden).OrderByDescending(g => g.LastPlayed).Take(Near).ToList(); }

        void Prepare(Game g)
        {
            string url = g.Music;
            if (!store.Settings.GameMusic || string.IsNullOrEmpty(url) || url[1] == ':' || (!store.Settings.OnlineMusic && !Inside(url))) return;
            try { Buffer(url, g.InstallDir); }
            catch (Exception e) { Log.Error("Preparing music for " + g.Title, e); }
        }

        public void Clean()
        {
            // Our own folder, and any left by a copy that did not close normally.
            foreach (string d in Directory.GetDirectories(Path.GetTempPath(), "GVaultMusic*"))
            {
                if (d != buffer && Directory.GetLastWriteTimeUtc(d) > DateTime.UtcNow.AddDays(-1)) continue;
                try { Directory.Delete(d, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
