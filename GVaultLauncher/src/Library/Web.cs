using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Threading;
using System.Xml;

namespace GVault
{
    public static class Net
    {
        static Net() { ServicePointManager.DefaultConnectionLimit = 16; } // Windows allows 2 at a time by default

        /// <summary>Settings, System, Go online. Every request of G-Port goes through Client, so off means none at all.</summary>
        public static volatile bool Online = true;
        /// <summary>What a page says then.</summary>
        public const string Off = "Offline. See Settings, System.";
        public static string Why(string otherwise) { return Online ? otherwise : Off; }

        class Client : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                if (!Online) throw new WebException(Off);
                Interlocked.Increment(ref Asked);
                HttpWebRequest r = (HttpWebRequest)base.GetWebRequest(address);
                r.Timeout = 20000;
                r.ReadWriteTimeout = 20000;
                r.UserAgent = "GameLauncher/1.0";
                r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                return r;
            }
        }

        /// <summary>How many requests there were. For the tests.</summary>
        internal static int Asked;

        public static byte[] Bytes(string url) { using (Client c = new Client()) return c.DownloadData(url); }
        public static string Text(string url) { return Encoding.UTF8.GetString(Bytes(url)); }
        public static object Json(string url) { return GVault.Json.New().DeserializeObject(Text(url)); }

        public static string Hash(string s)
        {
            using (System.Security.Cryptography.MD5 m = System.Security.Cryptography.MD5.Create())
                return BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "");
        }

        /// <summary>Runs work in the background and hands the result (null on failure) back to the UI thread.</summary>
        public static void Later<T>(string what, Func<T> work, Action<T> done) where T : class
        {
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                T r = null;
                try { r = work(); }
                catch (Exception e) { Log.Error(what, e); }
                ui.BeginInvoke(new Action(() => done(r)));
            });
        }

        /// <summary>A web picture as a local file, kept for a week.</summary>
        public static string Picture(string url)
        {
            if (url[1] == ':') return url; // already on this PC
            string file = Path.Combine(Paths.Cache, Hash(url) + ".img");
            if (File.Exists(file)) return file;
            // Two pages may ask for the same picture at once, so only finished files get the real name.
            string tmp = file + "." + Guid.NewGuid().ToString("N");
            File.WriteAllBytes(tmp, Bytes(url));
            try { File.Move(tmp, file); } catch (IOException) { File.Delete(tmp); }
            return file;
        }

        /// <summary>The same, if it is there already; no waiting.</summary>
        public static string Kept(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            string file = url[1] == ':' ? url : Path.Combine(Paths.Cache, Hash(url) + ".img");
            return File.Exists(file) ? file : null;
        }

        public static void PruneCache()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { foreach (string f in Directory.GetFiles(Paths.Cache)) if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-7)) File.Delete(f); }
                catch (Exception e) { Log.Error("Cleaning picture cache", e); }
            });
        }
    }

    public class NewsItem
    {
        public string Title, From, Text, Image, Link;
        /// <summary>Other pictures of the story, perhaps larger than Image, and the large picture of its game.</summary>
        public List<string> More;
        public string Hero;
        public DateTime When;
        public string Age
        {
            get
            {
                TimeSpan t = DateTime.UtcNow - When;
                if (t.TotalHours < 1) return Lang.T("Just now");
                if (t.TotalHours < 24) return Lang.HoursAgo((int)t.TotalHours);
                return t.TotalDays < 2 ? Lang.T("Yesterday") : t.TotalDays < 31 ? Lang.DaysAgo((int)t.TotalDays) : Lang.Date(When.ToLocalTime());
            }
        }
    }

    /// <summary>The sharpest picture of a story. Feeds name small ones, 690 or 800 wide, which are a blur over half a page.</summary>
    public static class Sharp
    {
        static readonly Dictionary<string, string> found = new Dictionary<string, string>();
        static string Key(NewsItem n) { return n.Link + "|" + n.Image + "|" + n.Hero + "|" + (n.More == null ? 0 : n.More.Count); }

        /// <summary>If it was looked for already; no waiting.</summary>
        public static string Known(NewsItem n)
        {
            string f;
            lock (found) return found.TryGetValue(Key(n), out f) && File.Exists(f) ? f : null;
        }

        /// <summary>A file on this PC, or null. It may have to come from the web.</summary>
        public static string Find(NewsItem n)
        {
            string f = Known(n), best = null;
            if (f != null) return f;
            double most = 0;
            bool failed = false;
            List<string> ask = new List<string>();
            if (n.Image != null) ask.Add(Regex.Replace(n.Image, @"(gnwcdn\.com/.*[?&]width=)\d+", "${1}1920")); // this one makes any size
            if (n.More != null) ask.AddRange(n.More);
            ask.Add(n.Hero);
            foreach (string u in ask.Where(x => !string.IsNullOrEmpty(x)).Distinct())
            {
                try
                {
                    string p = Net.Picture(u);
                    System.Windows.Media.Imaging.BitmapFrame b;
                    using (FileStream m = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        b = System.Windows.Media.Imaging.BitmapDecoder.Create(m, System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
                        double w = b.PixelWidth, h = b.PixelHeight, good = w / h > 3.4 || w / h < 1.1 ? 0.01 : Math.Min(1, Math.Min(w / 1360, h / 760)); // strips and posters are for between the words
                        if (good > most * 1.15) { most = good; best = p; }
                    }
                }
                catch (Exception e) { failed = true; Log.Error("A picture of the news", e); }
                if (most >= 0.99) break;
            }
            if (best != null && (!failed || most > 0.75)) lock (found) found[Key(n)] = best;
            return best;
        }
    }

    public class StoreItem
    { public string Broad, Tall; // the wide picture of the shop, and the cover
        public string Id, Name, Price, OldPrice, Image, Hero, HeroSmall, About;
        public int Discount;
    }

    /// <summary>News and store pages, from public feeds that need no account. Results are reused for 30 minutes.</summary>
    public static class Feeds
    {
        static readonly Dictionary<string, KeyValuePair<DateTime, object>> Kept = new Dictionary<string, KeyValuePair<DateTime, object>>();

        static T Keep<T>(string key, Func<T> make) where T : class
        {
            lock (string.Intern("G-Port feed " + key)) return KeepAlone(key, make); // who asks while it is on its way waits for that one
        }

        static T KeepAlone<T>(string key, Func<T> make) where T : class
        {
            lock (Kept)
            {
                KeyValuePair<DateTime, object> k;
                if (Kept.TryGetValue(key, out k) && k.Key > DateTime.UtcNow) return (T)k.Value;
            }
            T v = make();
            System.Collections.ICollection list = v as System.Collections.ICollection;
            if (v == null || (list != null && list.Count == 0)) return v; // nothing came, perhaps for want of a connection: asked again next time
            lock (Kept) Kept[key] = new KeyValuePair<DateTime, object>(DateTime.UtcNow.AddMinutes(30), v);
            if (v is List<NewsItem>)
                try { GVault.Json.SaveFile(NewsFile(key), v); }
                catch (Exception e) { Log.Error("Keeping the news", e); }
            return v;
        }

        static string NewsFile(string key) { return Path.Combine(Paths.Cache, "news_" + key + ".json"); }

        /// <summary>The last news there were, however old, without waiting for the web. Null if there are none. key: library or latest.</summary>
        /// <summary>The offers of a section as they were last loaded, or null.</summary>
        public static List<StoreItem> Kept1(string section)
        {
            KeyValuePair<DateTime, object> k;
            lock (Kept) return Kept.TryGetValue("store " + section, out k) ? k.Value as List<StoreItem> : null;
        }

        public static List<NewsItem> Known(string key)
        {
            lock (Kept)
            {
                KeyValuePair<DateTime, object> k;
                if (Kept.TryGetValue(key, out k)) return (List<NewsItem>)k.Value;
            }
            try
            {
                string f = NewsFile(key);
                if (!File.Exists(f)) return null;
                List<NewsItem> l = GVault.Json.New().Deserialize<List<NewsItem>>(File.ReadAllText(f, Encoding.UTF8));
                return l == null || l.Count == 0 ? null : l;
            }
            catch (Exception e) { Log.Error("Reading the kept news", e); return null; }
        }

        /// <summary>Gets the news and their pictures before anyone asks, so that the hub opens with them.</summary>
        /// <param name="sharp">The largest pictures of the stories, for a page that shows them over half the screen.</param>
        public static void Ahead(List<Game> games, bool sharp)
        {
            if (!Net.Online) return;
            foreach (Func<List<NewsItem>> f in new Func<List<NewsItem>>[] { () => Library(games), Latest })
            {
                Func<List<NewsItem>> get = f;
                Net.Later("News ahead", () =>
                {
                    List<NewsItem> l = get();
                    foreach (NewsItem n in l)
                        if (n.Image != null)
                            try { if (sharp) Sharp.Find(n); else Net.Picture(n.Image); }
                            catch (Exception e) { Log.Error("Picture ahead", e); }
                    return l;
                }, r => { });
            }
        }

        public static List<NewsItem> Library(List<Game> games)
        {
            if (!Net.Online) return Known("library") ?? new List<NewsItem>(); // what is on this PC already
            return Keep("library", () =>
            {
                // All games at once: Steam takes up to half a second for each.
                List<NewsItem> all = new List<NewsItem>();
                List<Thread> asking = new List<Thread>();
                foreach (Game x in games.Where(x => x.SteamId != null).OrderByDescending(x => x.LastPlayed).Take(8).ToList())
                {
                    Game g = x;
                    Thread one = new Thread(() =>
                    {
                        try
                        {
                            List<NewsItem> l = Rss("https://store.steampowered.com/feeds/news/app/" + g.SteamId + "/?l=english", g.Title).Take(6).ToList();
                            foreach (NewsItem n in l) { n.Hero = g.HeroPath; if (n.Image == null) n.Image = g.HeroPath; }
                            lock (all) all.AddRange(l);
                        }
                        catch (Exception e) { Log.Error("News for " + g.Title, e); }
                    }) { IsBackground = true };
                    asking.Add(one);
                    one.Start();
                }
                foreach (Thread one in asking) one.Join();
                return all.OrderByDescending(n => n.When).Take(6).ToList();
            });
        }

        public static List<NewsItem> Latest()
        {
            if (!Net.Online) return Known("latest") ?? new List<NewsItem>();
            return Keep("latest", () => Rss("https://www.eurogamer.net/feed", "Eurogamer").Take(6).ToList());
        }

        static List<NewsItem> Rss(string url, string from)
        {
            XmlDocument x = new XmlDocument { XmlResolver = null };
            x.LoadXml(Net.Text(url).TrimStart('\uFEFF'));
            List<NewsItem> r = new List<NewsItem>();
            foreach (XmlNode i in x.SelectNodes("//item"))
            {
                string html = Inner(i, "description") + Inner(i, "content:encoded");
                NewsItem n = new NewsItem { Title = Clean(Inner(i, "title")), From = from, Link = Inner(i, "link").Trim(), Text = Clean(html) };
                DateTime when;
                if (DateTime.TryParse(Inner(i, "pubDate"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal, out when)) n.When = when;
                foreach (XmlNode c in i.SelectNodes(".//*[local-name()='content' or local-name()='thumbnail' or local-name()='enclosure']"))
                    if (n.Image == null && c.Attributes != null && c.Attributes["url"] != null) n.Image = c.Attributes["url"].Value;
                n.More = Regex.Matches(html, "<img[^>]+src=\"(https://[^\"]+\\.(?:jpg|jpeg|png)[^\"]*)\"", RegexOptions.IgnoreCase).Cast<Match>().Take(2).Select(p => WebUtility.HtmlDecode(p.Groups[1].Value)).ToList();
                if (n.Image == null)
                {
                    Match m = Regex.Match(html, "<img[^>]+src=\"(https://[^\"]+\\.(?:jpg|jpeg|png)[^\"]*)\"", RegexOptions.IgnoreCase);
                    if (m.Success) n.Image = WebUtility.HtmlDecode(m.Groups[1].Value);
                }
                if (n.Title.Length > 0) r.Add(n);
            }
            return r;
        }

        static string Inner(XmlNode i, string name)
        {
            foreach (XmlNode c in i.ChildNodes) if (c.Name == name) return c.InnerText;
            return "";
        }

        static string Clean(string html)
        {
            string t = WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " "));
            return Regex.Replace(t, @"\s+", " ").Trim();
        }

        /// <summary>section: specials, new_releases, top_sellers or coming_soon.</summary>
        public static List<StoreItem> Store(string section)
        {
            if (!Net.Online) return new List<StoreItem>(); // old prices would be wrong
            return Keep("store " + section, () =>
            {
                object all = Keep("store", () => Net.Json("https://store.steampowered.com/api/featuredcategories/?l=english"));
                List<StoreItem> r = new List<StoreItem>();
                System.Collections.IList items = Json.Get(all, section, "items") as System.Collections.IList;
                if (items == null) return r;
                foreach (object i in items)
                {
                    StoreItem s = new StoreItem { Id = Json.Str(i, "id"), Name = Json.Str(i, "name"), Image = Json.Str(i, "large_capsule_image") ?? Json.Str(i, "header_image"), Broad = Json.Str(i, "header_image") };
                    if (s.Id == null || s.Name == null || Json.Str(i, "type") != "0" || r.Any(x => x.Id == s.Id)) continue;
                    int.TryParse(Json.Str(i, "discount_percent"), out s.Discount);
                    string money = Json.Str(i, "currency");
                    s.Price = Money(Json.Str(i, "final_price"), money);
                    if (section == "coming_soon" && s.Price == "Free") s.Price = "Coming soon";
                    if (s.Discount > 0) s.OldPrice = Money(Json.Str(i, "original_price"), money);
                    r.Add(s);
                    if (r.Count == 14) break;
                }
                if (r.Count > 0) try { Details(r); } catch (WebException e) { Log.Error("Store details", e); }
                return r;
            });
        }

        static string Money(string cents, string currency)
        {
            decimal c;
            if (!decimal.TryParse(cents, out c)) return "";
            if (c == 0) return "Free";
            string n = (c / 100).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            switch (currency)
            {
                case "USD": return "$" + n;
                case "EUR": return n + " \u20AC";
                case "GBP": return "\u00A3" + n;
                default: return n + " " + currency;
            }
        }

        static void Details(List<StoreItem> items)
        {
            string q = "{\"ids\":[" + string.Join(",", items.Select(i => "{\"appid\":" + i.Id + "}")) + "],\"context\":{\"language\":\"english\",\"country_code\":\"US\"}," +
                "\"data_request\":{\"include_assets\":true,\"include_basic_info\":true}}";
            System.Collections.IList l = Json.Get(Net.Json("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(q)), "response", "store_items") as System.Collections.IList;
            if (l == null) return;
            foreach (object o in l)
            {
                StoreItem s = items.FirstOrDefault(i => i.Id == Json.Str(o, "appid"));
                if (s == null) continue;
                s.About = Json.Str(o, "basic_info", "short_description");
                string f = Json.Str(o, "assets", "asset_url_format"), hero = Json.Str(o, "assets", "library_hero_2x") ?? Json.Str(o, "assets", "library_hero");
                string tall = Json.Str(o, "assets", "library_capsule_2x") ?? Json.Str(o, "assets", "library_capsule"), small = Json.Str(o, "assets", "library_hero"), at = "https://shared.fastly.steamstatic.com/store_item_assets/";
                if (f != null && tall != null) s.Tall = at + f.Replace("${FILENAME}", tall);
                if (f != null && hero != null) s.Hero = at + f.Replace("${FILENAME}", hero);
                if (f != null && small != null) s.HeroSmall = at + f.Replace("${FILENAME}", small);
            }
        }
    }
}
