using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

namespace GVault
{
    /// <summary>One message of the bell.</summary>
    public class Notice
    {
        public string Title, From, Page; // Page: where it is to be seen, Hub or Store
        public long At; // seconds, as Clock.Now
        public bool New;
    }

    /// <summary>
    /// The bell in the top bar: what has come to the Hub (news of the player's Steam games, latest news) and to the Store
    /// (offers, new releases) since the player last looked. What was seen is kept in notices.json.
    /// </summary>
    public class Notices
    {
        public class Kept { public List<string> Seen = new List<string>(), Sources = new List<string>(); public List<Notice> All = new List<Notice>(); }

        const int Most = 20;
        readonly Shell S;
        readonly DispatcherTimer often = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) }; // the feeds themselves are asked every 30 at most
        Kept kept;
        bool asking;

        public Notices(Shell s) { S = s; often.Tick += delegate { Ask(); }; }

        /// <summary>These themes have the player's Steam status and the bell.</summary>
        public static bool In(string look) { return look == "Tiles" || look == "Still water"; }

        static string FileName { get { return Path.Combine(Paths.Data, "notices.json"); } }
        Kept K { get { return kept ?? (kept = Json.LoadFile<Kept>(FileName) ?? new Kept()); } }

        public bool Any { get { return K.All.Any(n => n.New); } }
        internal List<Notice> All { get { return K.All; } }

        public void Start() { often.Start(); Ui.After(9000, Ask); }

        /// <summary>Looks for something new, in the background. Not during a game, and not for a theme without the bell.</summary>
        public void Ask()
        {
            if (asking || S.Sessions.Current != null || S.Made != null || !In(Theme.LookOf(S.Settings.Theme))) return;
            asking = true;
            List<Game> games = S.VisibleGames().ToList();
            int left = 4;
            Action one = () => { if (--left == 0) asking = false; };
            Net.Later("Bell: library news", () => Feeds.Library(games), l => { News("library", l); one(); });
            Net.Later("Bell: latest news", () => Feeds.Latest(), l => { News("latest", l); one(); });
            Net.Later("Bell: offers", () => Feeds.Store("specials"), l => { Shop("specials", l); one(); });
            Net.Later("Bell: new releases", () => Feeds.Store("new_releases"), l => { Shop("new_releases", l); one(); });
        }

        /// <summary>The first time only what is from today counts as new, or everything there is would ring the bell.</summary>
        internal void News(string source, List<NewsItem> l)
        {
            if (l == null || l.Count == 0) return;
            bool first = !K.Sources.Contains(source);
            Take(source, l.Select(n => new KeyValuePair<string, Notice>(n.Link ?? n.Title,
                (DateTime.UtcNow - n.When).TotalDays > (first ? 1 : 3) ? null : new Notice { Title = n.Title, From = n.From, Page = "Hub", At = (long)(n.When - Clock.FromUnix(0)).TotalSeconds })));
        }

        internal void Shop(string source, List<StoreItem> l)
        {
            if (l == null || l.Count == 0) return;
            bool first = !K.Sources.Contains(source);
            Take(source, l.Select(i => new KeyValuePair<string, Notice>(source + " " + i.Id + (i.Discount > 0 ? " " + i.Discount : ""),
                first ? null : new Notice { Title = i.Name, From = (source == "specials" ? "-" + i.Discount + "%  \u00B7  " : "") + i.Price, Page = "Store", At = Clock.Now })));
        }

        /// <param name="l">Each with its key. No notice: it is only noted that it was there.</param>
        void Take(string source, IEnumerable<KeyValuePair<string, Notice>> l)
        {
            bool other = !K.Sources.Contains(source);
            if (other) K.Sources.Add(source);
            foreach (KeyValuePair<string, Notice> p in l.ToList())
            {
                if (K.Seen.Contains(p.Key)) continue;
                other = true;
                K.Seen.Add(p.Key);
                if (p.Value == null) continue;
                p.Value.New = true;
                K.All.Add(p.Value);
            }
            if (!other) return;
            if (K.Seen.Count > 900) K.Seen.RemoveRange(0, K.Seen.Count - 900);
            K.All = K.All.OrderByDescending(n => n.New).ThenByDescending(n => n.At).Take(Most).ToList();
            Save();
            S.TickFront();
        }

        void Save()
        {
            try { Json.SaveFile(FileName, K); }
            catch (Exception e) { Log.Error("Keeping the messages", e); }
        }

        /// <summary>The player has seen them. page: only the ones of this page, or null for all.</summary>
        public void Read(string page)
        {
            bool any = false;
            foreach (Notice n in K.All) if (n.New && (page == null || n.Page == page)) { n.New = false; any = true; }
            if (any) Save();
        }

        /// <summary>The list under the bell. Each message leads to its page.</summary>
        public void Open()
        {
            List<MenuItemDef> m = new List<MenuItemDef>();
            foreach (Notice x in K.All)
            {
                Notice n = x;
                m.Add(new MenuItemDef(n.Page == "Hub" ? Glyph.Home : "\uE719", n.Title, () => S.Go(n.Page))
                {
                    Under = Lang.T(n.Page) + "  \u00B7  " + Lang.Maybe(n.From) + (n.Page == "Hub" ? "  \u00B7  " + new NewsItem { When = Clock.FromUnix(n.At) }.Age : ""),
                    Value = n.New ? Lang.T("New") : null
                });
            }
            int fresh = K.All.Count(n => n.New);
            if (m.Count == 0) m.Add(new MenuItemDef(Glyph.Check, Lang.T("Nothing new yet"), null));
            S.ShowModal(new Sheet(S, Lang.T("Messages"), fresh == 0 ? Lang.T("From your hub and the store") : Lang.F("New: {0}", fresh), m));
            Read(null);
            S.TickFront();
        }
    }
}
