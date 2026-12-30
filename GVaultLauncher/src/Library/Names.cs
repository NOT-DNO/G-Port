using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace GVault
{
    /// <summary>A game as a database knows it.</summary>
    public class KnownGame
    {
        public string Name, Platform, Year, StoreId, DbId;
        /// <summary>Small pictures of the cover, the best first.</summary>
        public List<string> Thumbs = new List<string>();
    }

    /// <summary>
    /// The real name of a game. A file may be called "TOTK [0100F2C0115B6000]", and nothing can be found for "TOTK". In order: the id
    /// in the file's name, the exact name in the databases, what a short name stands for, and a name that is nearly the same.
    /// Files from Steam and other stores, and files named as the collections name them, are right already and are not asked about.
    /// </summary>
    public static class NameFinder
    {
        const int Current = 1;
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> gates = new System.Collections.Concurrent.ConcurrentDictionary<string, object>();

        /// <summary>The name says already all there is to know, or cannot be known better.</summary>
        static bool Settled(Game g)
        {
            if (g.IsApp || g.TitleEdited || g.Matched || g.NameVersion >= Current || g.SteamId != null) return true;
            if (g.Source != Scanner.Emulated && g.Source != Scanner.Manual) return true;
            return g.Id.StartsWith("ps3_") || (g.Launch == "rom" && Regex.IsMatch(System.IO.Path.GetFileName(g.Target ?? ""), @"\((USA|Europe|Japan|World|Asia|Australia|Germany|France|Spain|Italy|Korea|UK)\b"));
        }

        /// <summary>Gives the game its real name before anything is looked for. The pictures and the music may both ask: the second waits for the first.</summary>
        public static void Ensure(Game g, bool online)
        {
            if (!online || Settled(g)) return;
            lock (gates.GetOrAdd(g.Id, k => new object()))
            {
                if (Settled(g)) return;
                bool sure = true;
                string was = g.Title, name = null;
                try { name = Find(was, g.Serial, g.Platform, ref sure); }
                catch (Exception e) { sure = false; Log.Error("The name of " + was, e); }
                if (g.Matched || g.TitleEdited) return; // the user was faster
                if (name != null && name != was)
                {
                    g.FileTitle = was;
                    g.RealName = name;
                    g.Title = name;
                    if (Titles.Key(name) != Titles.Key(was)) Forget(g);
                    Log.Write("The name of " + was + ": " + name);
                }
                if (name != null || sure) g.NameVersion = Current;
            }
        }

        /// <summary>What was found for another name is not this game's. What the user chose stays.</summary>
        public static void Forget(Game g)
        {
            g.StoreId = g.DbId = null;
            g.Cover = g.Hero = g.Logo = null;
            g.WideSeen = g.Description = g.Developer = null;
            g.ArtVersion = 0;
            g.ArtLook = 0;
            if (g.MusicPicked) return;
            g.Music = g.MusicName = null;
            g.MusicVersion = g.MusicHalf = 0;
            g.MusicLook = 0;
        }

        /// <summary>Null if nobody knows it. sure is false if somebody could not be asked.</summary>
        public static string Find(string title, string serial, string platform, ref bool sure)
        {
            bool all = true;
            Func<Func<string>, string> ask = f => { try { return f(); } catch (Exception e) { all = false; Log.Error("Asking for the name of " + title, e); return null; } };
            string plain = Plain(title), key = Same(plain), found = null;
            if (serial != null && Regex.IsMatch(serial, "^01[0-9A-F]{14}$")) found = ask(() => Switch(serial));
            if (found == null && key.Length >= 2)
            {
                List<KnownGame> near = new List<KnownGame>();
                Func<List<KnownGame>, string> same = l => { near.AddRange(l); KnownGame x = l.FirstOrDefault(k => Same(k.Name) == key); return x == null ? null : x.Name; };
                found = ask(() => same(GamesDb.Steam(plain))) ?? ask(() => same(GamesDb.Search(plain))) ?? ask(() => Meaning(plain));
                if (found == null)
                {
                    KnownGame best = near.OrderByDescending(k => Alike(key, Same(k.Name))).FirstOrDefault(k => Alike(key, Same(k.Name)) >= 0.86 && Numbers(k.Name) == Numbers(plain));
                    if (best != null) found = best.Name;
                }
            }
            sure = all;
            return found == null ? null : Tidy(found);
        }

        static string Tidy(string name) { return Regex.Replace(Regex.Replace(name, @"[\u2122\u00ae\u00a9]", ""), @"\s+", " ").Trim(); }

        /// <summary>Without what a file name has besides the name, and with spaces: "GodOfWar2.v1.0.2-NTSC" becomes "God Of War 2".</summary>
        public static string Plain(string title)
        {
            string t = Regex.Replace(title, @"\([^)]*\)|\[[^\]]*\]", " ");
            t = Regex.Replace(t, @"\bv\d+([. ]\d+)*\b|\b\d+(\.\d+){2,}\b", " ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"[._]+", " ");
            if (t.Any(char.IsLower)) t = Regex.Replace(t, @"(?<=\w)-[A-Z]{4,}\s*$", " "); // a mark in capitals at the end of a file name; Spider-Man stays
            t = Regex.Replace(t, @"(?<![A-Za-z])(multi\d+|nsp|nsz|xci|iso|pkg|ntsc|pal|usa|eur|jpn|win64|win32|x64|x86|portable)(?![A-Za-z])", " ", RegexOptions.IgnoreCase);
            t = t.Trim(new[] { (char)32, (char)45, (char)43 });
            if (!t.Contains(" ")) t = Regex.Replace(t, @"(?<=[a-z])(?=[A-Z0-9])", " ");
            t = Regex.Replace(t, @"\s+", " ").Trim(' ', '-', ':', '+');
            return t.Length == 0 ? title : t;
        }

        /// <summary>1 for the same, 0 for nothing in common.</summary>
        public static double Alike(string a, string b)
        {
            if (a.Length == 0 || b.Length == 0) return 0;
            int[] row = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++)
            {
                int corner = row[0];
                row[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int up = row[j];
                    row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                    corner = up;
                }
            }
            return 1 - row[b.Length] / (double)Math.Max(a.Length, b.Length);
        }

        static readonly string[] Roman = { "i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x", "xi", "xii", "xiii", "xiv", "xv", "xvi" };

        /// <summary>The key of a name, with "II" as "2".</summary>
        public static string Same(string name)
        {
            return Titles.Key(Regex.Replace(name.ToLowerInvariant(), @"(?<=\s)[ivx]+\b", m => { int r = Array.IndexOf(Roman, m.Value); return r >= 0 ? (r + 1).ToString() : m.Value; }));
        }

        /// <summary>The numbers in a name: part 2 is not part 3, however alike the names are.</summary>
        public static string Numbers(string name)
        {
            return string.Join(",", Regex.Matches(name.ToLowerInvariant(), @"\d+|\b[ivx]+\b").Cast<Match>().Select(m =>
            {
                int r = Array.IndexOf(Roman, m.Value);
                return r >= 0 ? (r + 1).ToString() : m.Value.TrimStart('0');
            }).ToArray());
        }

        /// <summary>What a Nintendo Switch id belongs to.</summary>
        static string Switch(string id)
        {
            try { return Json.Str(Net.Json("https://api.nlib.cc/nx/" + id), "name"); }
            catch (WebException e)
            {
                HttpWebResponse r = e.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
        }

        static readonly object wiki = new object();
        static DateTime next;

        /// <summary>Wikipedia, one question at a time and not too many: it refuses those who hurry.</summary>
        static object Wiki(string question)
        {
            lock (wiki)
            {
                TimeSpan wait = next - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) Thread.Sleep(wait);
                try { return Net.Json("https://en.wikipedia.org/w/api.php?action=query&format=json&" + question); }
                finally { next = DateTime.UtcNow.AddMilliseconds(1100); }
            }
        }

        static IEnumerable<object> Pages(object answer)
        {
            IDictionary<string, object> p = Json.Get(answer, "query", "pages") as IDictionary<string, object>;
            return p == null ? Enumerable.Empty<object>() : p.Values;
        }

        static bool IsGame(object page) { return Regex.IsMatch(Json.Str(page, "description") ?? "", @"\bvideo game", RegexOptions.IgnoreCase); }
        static string Bare(string title) { return Regex.Replace(title, @"\s*\([^)]*\)$", ""); }

        /// <summary>What a short name such as TOTK or GTA SA stands for: Wikipedia leads from it to the game's page.</summary>
        public static string Meaning(string name)
        {
            return MusicService.Once("meaning|" + name, () =>
            {
                IEnumerable<string> ways = new[] { name, name.ToUpperInvariant(), name + " (video game)" }.Distinct();
                object page = Pages(Wiki("redirects=1&prop=description&titles=" + Uri.EscapeDataString(string.Join("|", ways.ToArray())))).FirstOrDefault(IsGame);
                return page == null ? "" : Bare(Json.Str(page, "title"));
            }).NullIfEmpty();
        }

        /// <summary>The picture of the game's page there, which is nearly always the cover.</summary>
        public static string WikiCover(string title)
        {
            object r = Wiki("redirects=1&prop=description%7Cpageimages&piprop=original&pilicense=any&titles=" + Uri.EscapeDataString(title + "|" + title + " (video game)"));
            return Pages(r).Where(IsGame).Select(p => Json.Str(p, "original", "source")).FirstOrDefault(u => u != null);
        }

        static string NullIfEmpty(this string s) { return string.IsNullOrEmpty(s) ? null : s; }
    }

    /// <summary>Asks the databases which games there are by a name.</summary>
    public static class GamesDb
    {
        const string Pictures = "https://cdn.thegamesdb.net/images/";

        public static List<KnownGame> Search(string name)
        {
            string plain = Regex.Replace(name, @"[^\w' ]+", " ").Trim();
            return MusicService.Once("db|" + plain, () =>
            {
                List<KnownGame> r = new List<KnownGame>();
                string page = Net.Text("https://thegamesdb.net/search.php?name=" + Uri.EscapeDataString(plain));
                foreach (Match m in Regex.Matches(page, "game\\.php\\?id=(\\d+)\">(.*?)</a>", RegexOptions.Singleline))
                {
                    string card = m.Groups[2].Value;
                    string title = Regex.Match(card, "card-footer.*?<p>(.*?)</p>", RegexOptions.Singleline).Groups[1].Value.Trim();
                    if (title.Length == 0) continue;
                    KnownGame k = new KnownGame { DbId = m.Groups[1].Value, Name = WebUtility.HtmlDecode(title), Platform = WebUtility.HtmlDecode(Regex.Match(card, "text-muted\">(.*?)</p>", RegexOptions.Singleline).Groups[1].Value.Trim()), Year = Regex.Match(card, @"<p>\s*(\d{4})-\d\d-\d\d\s*</p>").Groups[1].Value };
                    Match thumb = Regex.Match(card, "src=\"(https://cdn\\.thegamesdb\\.net/[^\"]+boxart/front/[^\"]+)\"");
                    if (thumb.Success) k.Thumbs.Add(thumb.Groups[1].Value);
                    r.Add(k);
                }
                return r;
            });
        }

        public static List<KnownGame> Steam(string name)
        {
            string plain = Regex.Replace(name, @"[^\w' ]+", " ").Trim();
            return MusicService.Once("steam|" + plain, () =>
            {
                List<KnownGame> r = new List<KnownGame>();
                System.Collections.IList l = Json.Get(Net.Json("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(plain)), "items") as System.Collections.IList;
                if (l == null) return r;
                foreach (object i in l)
                {
                    string id = Json.Str(i, "id"), title = Json.Str(i, "name");
                    if (id == null || title == null) continue;
                    KnownGame k = new KnownGame { StoreId = id, Name = title, Platform = "PC" };
                    k.Thumbs.Add("https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + id + "/library_600x900.jpg");
                    if (Json.Str(i, "tiny_image") != null) k.Thumbs.Add(Json.Str(i, "tiny_image"));
                    r.Add(k);
                }
                return r;
            });
        }

        /// <summary>"Sony Playstation 2" is our "PlayStation 2".</summary>
        public static bool SamePlatform(string theirs, string ours)
        {
            if (string.IsNullOrEmpty(theirs) || string.IsNullOrEmpty(ours)) return false;
            return Titles.Key(theirs).EndsWith(Titles.Key(ours), StringComparison.Ordinal);
        }

        /// <summary>This game's entries, its own console first. If the user pointed at one, only that.</summary>
        public static List<KnownGame> Of(Game g)
        {
            if (g.DbId != null) return new List<KnownGame> { new KnownGame { DbId = g.DbId, Name = g.Title, Platform = g.Platform } };
            string key = Titles.Key(g.Title);
            return Search(g.Title).Where(k => Titles.Key(k.Name) == key).OrderByDescending(k => SamePlatform(k.Platform, g.Platform)).Take(5).ToList();
        }

        static string Page(string id) { return MusicService.Once("dbgame|" + id, () => Net.Text("https://thegamesdb.net/game.php?id=" + id)); }

        /// <summary>kind: fanart, screenshots? or boxart/front.</summary>
        public static List<string> PicturesOf(string id, string kind)
        {
            return Regex.Matches(Page(id), Regex.Escape(Pictures) + "original/" + kind + "/[\\w.-]+").Cast<Match>().Select(m => m.Value).Distinct().ToList();
        }

        /// <summary>For the user to choose from: what they typed may be a short name, or belong to several games and consoles.</summary>
        public static List<KnownGame> Choices(string text, string platform)
        {
            bool answered = false;
            Exception last = null;
            Func<Func<List<KnownGame>>, List<KnownGame>> ask = f =>
            {
                try { List<KnownGame> l = f(); answered = true; return l; }
                catch (Exception e) { last = e; Log.Error("Looking for " + text, e); return new List<KnownGame>(); }
            };
            string means = null;
            ask(() => { means = NameFinder.Meaning(text); return new List<KnownGame>(); });
            List<KnownGame> all = new List<KnownGame>();
            foreach (string t in new[] { means, text }.Where(x => x != null).GroupBy(x => Titles.Key(x)).Select(x => x.First()))
            {
                string name = t;
                all.AddRange(ask(() => Steam(name)));
                all.AddRange(ask(() => Search(name)));
            }
            if (!answered && last != null) throw last;
            string key = Titles.Key(means ?? text);
            string typed = Titles.Key(text);
            List<KnownGame> near = all.Where(k => NameFinder.Alike(key, Titles.Key(k.Name)) >= 0.4 || (means == null && typed.Length > 2 && Titles.Key(k.Name).Contains(typed))).ToList();
            if (near.Count > 0) all = near;
            return all.GroupBy(k => Titles.Key(k.Name) + "|" + Titles.Key(k.Platform)).Select(x => x.FirstOrDefault(k => k.Thumbs.Count > 0) ?? x.First())
                .Select((k, i) => new { k, score = NameFinder.Alike(key, Titles.Key(k.Name)) * 10 + (Titles.Key(k.Name) == key ? 6 : 0) + (SamePlatform(k.Platform, platform) ? 3 : 0) + (k.Thumbs.Count > 0 ? 1 : 0) - i * 0.01 })
                .OrderByDescending(x => x.score).Take(FixGame.Most).Select(x => x.k).ToList();
        }
    }
}
