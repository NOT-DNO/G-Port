using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace GVault
{
    /// <summary>
    /// Finds covers, backdrops and descriptions. Local sources come first (Steam's own cache, the
    /// images inside PS3/PSP discs, exe icons); public databases fill the gaps if online art is on.
    /// Only a game's title or serial is ever sent.
    /// Files named *_icon.png are small square pictures, which the UI centres instead of stretching.
    /// </summary>
    public partial class ArtService
    {
        const int Current = 4; // raising it looks everything up once more
        readonly LibraryStore store;
        const int Hands = 6;
        public readonly Pace Pace = new Pace(Hands);
        readonly LinkedList<Game> queue = new LinkedList<Game>(); // also the lock for the next one
        readonly HashSet<Game> going = new HashSet<Game>();
        public event Action<Game> Updated;
        public int Pending { get { lock (queue) return queue.Count + going.Count; } }
        /// <summary>Its pictures are still being looked for.</summary>
        public bool Looking(Game g) { lock (queue) return going.Contains(g) || queue.Contains(g); }

        public ArtService(LibraryStore s)
        {
            store = s;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 16;
            for (int i = 0; i < Hands; i++)
            {
                Thread t = new Thread(Work);
                t.IsBackground = true;
                t.Priority = ThreadPriority.BelowNormal;
                t.Start();
            }
        }

        public void QueueMissing()
        {
            // One made here is good for now; a real one is looked for again another day.
            long day = Clock.Now - 20 * 3600;
            lock (store.Gate)
                foreach (Game g in store.Games.Where(x => x.Installed && !x.Hidden && (x.ArtVersion < Current || x.CoverPath == null || x.HeroPath == null || (x.ArtLook < day && Missing(x)))).OrderByDescending(x => x.LastPlayed)) Queue(g);
        }

        /// <summary>It has no real cover, or no real wide picture.</summary>
        public static bool Missing(Game g)
        {
            if (g.Platform == "Emulator") return false;
            return Bare(g) || g.CoverPath == null || MadeCover(g.CoverPath);
        }

        public void Queue(Game g)
        {
            lock (queue)
            {
                if (queue.Count + going.Count == 0) Pace.Begin();
                if (!queue.Contains(g)) queue.AddLast(g);
                Monitor.PulseAll(queue);
            }
        }

        void Work()
        {
            while (true)
            {
                Game g;
                lock (queue)
                {
                    g = queue.FirstOrDefault(x => !going.Contains(x)); // one that is asked for again while it is looked for has to wait
                    if (g == null) { Monitor.Wait(queue); continue; }
                    queue.Remove(g);
                    going.Add(g);
                }
                string title = null;
                try { NameFinder.Ensure(g, store.Settings.OnlineArt); title = g.Title; Resolve(g); }
                catch (Exception e) { Log.Error("Art for " + g.Title, e); }
                lock (queue)
                {
                    going.Remove(g);
                    Pace.Done();
                    if (title != null && title != g.Title && g.Matched && !queue.Contains(g)) { g.Cover = g.Hero = g.Logo = null; g.ArtVersion = 0; queue.AddFirst(g); } // the user has said meanwhile what it is
                    Monitor.PulseAll(queue);
                }
                Action<Game> u = Updated;
                if (u != null) u(g);
                if (Pending == 0) store.SaveLibrary();
            }
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> tries = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();

        /// <summary>A website did not answer: once more soon, but not for ever.</summary>
        void Later(Game g)
        {
            if (tries.AddOrUpdate(g.Id, 1, (k, n) => n + 1) > 3) return;
            Timer t = null;
            t = new Timer(delegate { t.Dispose(); Queue(g); }, null, 40000, Timeout.Infinite);
        }

        static string FileFor(Game g, string part) { return Path.Combine(Paths.Art, Titles.Safe(g.Id) + part); }
        static bool Has(string p) { return !string.IsNullOrEmpty(p) && File.Exists(p); }
        static bool IsIcon(string p) { return p != null && p.EndsWith("_icon.png"); }

        void Resolve(Game g)
        {
            if (g.SteamId != null && g.StorePage == g.SteamId) FromSteamCache(g);
            if (g.Launch == "rom" && !Has(g.Hero)) FromDisc(g);

            bool finished = true;
            Action<Exception> stop = e => { finished = false; Log.Error("Online art for " + g.Title, e); };
            if (store.Settings.OnlineArt && g.Platform != "Emulator")
            {
                try { Online(g, stop); }
                catch (WebException e) { stop(e); }
            }
            if (!Has(g.Cover) && g.Launch == "exe") FromExe(g);
            Wide(g);
            if (!g.IsApp && g.Platform != "Emulator" && g.CoverPath == null)
                try { g.Cover = MakeCover(g); } catch (Exception e) { Log.Error("Making a cover for " + g.Title, e); }
            if (!store.Settings.OnlineArt) return;
            if (!finished) { Later(g); return; }
            g.ArtLook = Clock.Now;
            g.ArtVersion = Current;
        }

        // ---- Local ----

        static void FromSteamCache(Game g)
        {
            string steam = Scanner.SteamPath();
            if (steam == null) return;
            string dir = Path.Combine(steam, @"appcache\librarycache\" + g.SteamId);
            if (!Directory.Exists(dir)) return;
            string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
            Func<string[], string> find = names => names.Select(n => files.FirstOrDefault(f => Path.GetFileName(f) == n)).FirstOrDefault(f => f != null);
            g.Cover = find(new[] { "library_600x900_2x.jpg", "library_600x900.jpg", "library_capsule_2x.jpg", "library_capsule.jpg" }) ?? g.Cover;
            g.Hero = find(new[] { "library_hero_2x.jpg", "library_hero.jpg" }) ?? g.Hero;
            g.Logo = find(new[] { "logo.png" }) ?? g.Logo;
        }

        static void FromDisc(Game g)
        {
            if (g.Platform != "PlayStation 3" && g.Platform != "PSP") return;
            if (Path.GetExtension(g.Target).Equals(".BIN", StringComparison.OrdinalIgnoreCase)) return;
            DiscInfo d = DiscImage.Probe(g.Target, true);
            if (d == null) return;
            if (d.Background != null) { g.Hero = FileFor(g, "_disc.png"); File.WriteAllBytes(g.Hero, d.Background); }
            if (d.Icon != null && !Has(g.Cover)) { g.Cover = FileFor(g, "_icon.png"); File.WriteAllBytes(g.Cover, d.Icon); }
        }

        static void FromExe(Game g)
        {
            IntPtr[] icon = new IntPtr[1];
            uint[] id = new uint[1];
            if (PrivateExtractIcons(g.Target, 0, 256, 256, icon, id, 1, 0) == 0 || icon[0] == IntPtr.Zero) return;
            try
            {
                string f = FileFor(g, "_icon.png");
                using (System.Drawing.Icon i = System.Drawing.Icon.FromHandle(icon[0]))
                using (System.Drawing.Bitmap b = i.ToBitmap()) b.Save(f, ImageFormat.Png);
                g.Cover = f;
            }
            finally { DestroyIcon(icon[0]); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, uint[] ids, uint count, uint flags);
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        // ---- Online ----

        void Online(Game g, Action<Exception> stop)
        {
            string id = g.StorePage;
            // One website that does not answer must not keep the others from being asked.
            try
            {
                if (id == null && !g.IsApp) id = SteamMatch(g.Title);
                if (id != null) FromSteamStore(g, id);
            }
            catch (WebException e) { stop(e); }
            if (!Poor(g.Cover)) return;

            int silent = 0;
            foreach (string url in CoverUrls(g))
            {
                string f;
                try { f = Download(url, FileFor(g, "_cover")); }
                catch (WebException e)
                {
                    stop(e);
                    HttpWebResponse r = e.Response as HttpWebResponse;
                    if (r == null && ++silent == 2) break; // no answer at all, twice: the rest are at the same place
                    continue;
                }
                if (f == null) continue;
                g.Cover = f;
                return;
            }
            if (g.IsApp) return;
            string more = MoreCovers(g);
            if (more != null) g.Cover = more;
        }

        /// <summary>None, or only something to have until a real cover is found.</summary>
        static bool Poor(string cover) { return !Has(cover) || IsIcon(cover) || MadeCover(cover); }

        /// <summary>Accepts only a full title match, so an unknown game never gets another game's art.</summary>
        static string SteamMatch(string title)
        {
            string key = Titles.Key(title);
            if (key.Length < 3) return null;
            object r = Net.Json("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(title.Replace(":", "")));
            System.Collections.IList items = Json.Get(r, "items") as System.Collections.IList;
            if (items == null) return null;
            foreach (object i in items) if (Titles.Key(Json.Str(i, "name")) == key) return Json.Str(i, "id");
            return null;
        }

        static void FromSteamStore(Game g, string id)
        {
            string q = "{\"ids\":[{\"appid\":" + id + "}],\"context\":{\"language\":\"english\",\"country_code\":\"US\"}," +
                "\"data_request\":{\"include_assets\":true,\"include_basic_info\":true}}";
            object r = Net.Json("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(q));
            object item = Json.Get(r, "response", "store_items", "0");
            if (item == null) return;
            g.StoreId = id;
            if (Json.Str(item, "type") == "6" && !g.KindEdited) g.IsApp = true; // software
            g.Description = Json.Str(item, "basic_info", "short_description") ?? g.Description;
            g.Developer = Json.Str(item, "basic_info", "developers", "0", "name") ?? g.Developer;

            string format = Json.Str(item, "assets", "asset_url_format");
            if (format == null) return;
            // Steam itself often keeps only the half-size versions on the PC.
            if (Low(g.Cover, 500, 0)) g.Cover = Asset(g, item, format, "_cover2", "library_capsule_2x") ?? g.Cover;
            if (Low(g.Hero, 0, 900)) g.Hero = Asset(g, item, format, "_hero2", "library_hero_2x") ?? g.Hero;
            if (Poor(g.Cover)) g.Cover = Asset(g, item, format, "_cover", "library_capsule_2x", "library_capsule") ?? g.Cover;
            // A 1080p PS3 disc backdrop is better than none, but Steam's hero is wider and cleaner.
            if (Bare(g) || (g.Hero ?? "").EndsWith("_disc.png")) g.Hero = Asset(g, item, format, "_hero", "library_hero_2x", "library_hero") ?? g.Hero;
        }

        /// <summary>A picture that is there, but smaller than this.</summary>
        static bool Low(string file, int width, int height)
        {
            if (!Has(file) || IsIcon(file)) return false;
            try
            {
                using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (System.Drawing.Image i = System.Drawing.Image.FromStream(f, false, false)) return i.Width < width || i.Height < height;
            }
            catch (ArgumentException) { return true; } // not a picture at all
        }

        static string Asset(Game g, object item, string format, string part, params string[] names)
        {
            foreach (string n in names)
            {
                string file = Json.Str(item, "assets", n);
                if (file == null) continue;
                string f = Download("https://shared.fastly.steamstatic.com/store_item_assets/" + format.Replace("${FILENAME}", file), FileFor(g, part));
                if (f != null) return f;
            }
            return null;
        }

        static readonly Dictionary<string, string> BoxArt = new Dictionary<string, string>
        {
            { "PSP", "Sony_-_PlayStation_Portable" }, { "PlayStation", "Sony_-_PlayStation" }, { "PlayStation 2", "Sony_-_PlayStation_2" },
            { "NES", "Nintendo_-_Nintendo_Entertainment_System" }, { "Super Nintendo", "Nintendo_-_Super_Nintendo_Entertainment_System" },
            { "Nintendo 64", "Nintendo_-_Nintendo_64" }, { "GameCube", "Nintendo_-_GameCube" }, { "Wii", "Nintendo_-_Wii" },
            { "Nintendo DS", "Nintendo_-_Nintendo_DS" }, { "Nintendo 3DS", "Nintendo_-_Nintendo_3DS" }, { "Game Boy", "Nintendo_-_Game_Boy" },
            { "Game Boy Color", "Nintendo_-_Game_Boy_Color" }, { "Game Boy Advance", "Nintendo_-_Game_Boy_Advance" },
            { "Mega Drive", "Sega_-_Mega_Drive_-_Genesis" }, { "Master System", "Sega_-_Master_System_-_Mark_III" }, { "Game Gear", "Sega_-_Game_Gear" },
            { "Saturn", "Sega_-_Saturn" }, { "Dreamcast", "Sega_-_Dreamcast" }
        };

        static IEnumerable<string> CoverUrls(Game g)
        {
            string s = g.Serial;
            if (s != null && Regex.IsMatch(s, @"^[A-Za-z0-9-]+$"))
            {
                if (g.Platform == "PlayStation 2") yield return "https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/default/" + s + ".jpg";
                if (g.Platform == "PlayStation") yield return "https://raw.githubusercontent.com/xlenore/psx-covers/main/covers/default/" + s + ".jpg";
                if (g.Platform == "PlayStation 3")
                    foreach (string l in new[] { "EN", "US" })
                        foreach (string q in new[] { "coverHQ", "cover" })
                            yield return "https://art.gametdb.com/ps3/" + q + "/" + l + "/" + s.Replace("-", "") + ".jpg";
                if (g.Platform == "Wii" || g.Platform == "GameCube")
                    foreach (string l in new[] { "US", "EN" }) yield return "https://art.gametdb.com/wii/cover/" + l + "/" + s + ".png";
            }
            string repo;
            if (g.Launch != "rom" || !BoxArt.TryGetValue(g.Platform, out repo)) yield break;
            string name = Regex.Replace(Path.GetFileNameWithoutExtension(g.Target), "[&*/:`<>?\\\\|\"]", "_");
            string bare = Regex.Replace(name, @"\s*[\(\[].*$", "");
            List<string> names = new List<string> { name, bare + " (USA)", bare + " (Europe)", bare + " (USA, Europe)", bare + " (World)", bare };
            if (g.RealName != null)
            {
                // As the collections write it: "Legend of Zelda, The - Ocarina of Time (USA)"
                string own = Regex.Replace(Regex.Replace(g.RealName, @"\s*:\s*", " - "), @"^(The|A|An) (.+?)(?= - |$)", "$2, $1");
                own = Regex.Replace(own, "[&*/:`<>?\\\\|\"]", "_");
                names.AddRange(new[] { own + " (USA)", own + " (Europe)", own + " (USA, Europe)", own + " (World)", own });
            }
            // Games on several discs are kept there by disc.
            if (g.Platform == "PlayStation") names.AddRange(names.Where(n => n.EndsWith(" (USA)") || n.EndsWith(" (Europe)")).Select(n => n + " (Disc 1)").ToList());
            foreach (string n in names.Distinct())
                yield return "https://raw.githubusercontent.com/libretro-thumbnails/" + repo + "/master/Named_Boxarts/" + Uri.EscapeDataString(n + ".png");
        }

        /// <summary>Returns the saved file, or null when the server has no such picture.</summary>
        static string Download(string url, string fileBase)
        {
            byte[] b;
            try { b = Net.Bytes(url); }
            catch (WebException e)
            {
                HttpWebResponse r = e.Response as HttpWebResponse;
                if (r != null && (r.StatusCode == HttpStatusCode.NotFound || r.StatusCode == HttpStatusCode.Forbidden)) return null;
                throw;
            }
            string ext = b.Length < 1000 ? null : b[0] == 0xFF && b[1] == 0xD8 ? ".jpg" : b[0] == 0x89 && b[1] == 0x50 ? ".png" : null;
            if (ext == null) return null;
            File.WriteAllBytes(fileBase + ext, b);
            return fileBase + ext;
        }
    }
}
