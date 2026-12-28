using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using St = GStudio;

namespace GStudio
{
    /// <summary>The words of the theme engine come from the launcher's own table.</summary>
    static class L
    {
        public static string T(string s) { return GVault.Lang.T(s); }
        public static string F(string s, params object[] with) { return GVault.Lang.F(s, with); }
    }
}

namespace GVault
{
    /// <summary>
    /// The theme with pages made in the G-Port Studio. All of it is in a folder of its own beside the program: "theme.zip" has the pages, then there are
    /// its pictures, and its effects in "sounds". Its song is with the other songs. Without the folder the theme is not in the list.
    /// </summary>
    static class StudioThemes
    {
        internal const string Night = "Shizuka Night";
        internal static readonly string Folder = Path.Combine(Paths.Root, "themes", Night);
        static St.Theme made;

        public static bool Is(string look) { return look == Night; }
        public static bool There { get { return System.IO.File.Exists(Path.Combine(Folder, "theme.zip")); } }

        /// <summary>The theme, or null: another one is on.</summary>
        public static St.Theme Get(Settings o)
        {
            if (Theme.LookOf(o.Theme) != Night) return null;
            if (made == null) using (Stream s = File("theme.zip")) made = St.Theme.Load(s);
            return made;
        }

        /// <summary>One of its files, to be read.</summary>
        public static Stream File(string name) { return System.IO.File.OpenRead(Path.Combine(Folder, name)); }

        /// <summary>Its effects by their names in Sfx, and some for moments that are silent otherwise.</summary>
        public static Dictionary<string, byte[]> Sounds()
        {
            string f = Path.Combine(Folder, "sounds");
            return !Directory.Exists(f) ? new Dictionary<string, byte[]>() : Directory.GetFiles(f, "*.wav").ToDictionary(x => Path.GetFileNameWithoutExtension(x), x => System.IO.File.ReadAllBytes(x));
        }
    }
    /// <summary>What a Studio theme shows here: the real games, news, offers, apps and settings, and what happens when something is pressed.</summary>
    class LiveWorld : St.World
    {
        readonly Shell S;
        readonly List<St.Game> news = new List<St.Game>(), offers = new List<St.Game>();
        List<St.Game> apps = new List<St.Game>(), played = new List<St.Game>(), sections = new List<St.Game>();
        List<List<St.Row>> rows = new List<List<St.Row>>();
        string games = "", made = "";
        DateTime asked = DateTime.MinValue;
        /// <summary>null: still on the way. false: it could not be loaded.</summary>
        public bool? NewsCame, OffersCame;
        /// <summary>Something came from the web.</summary>
        public Action Came;
        /// <summary>Words of the ready-made themes without Arabic. For the self-test.</summary>
        public static readonly HashSet<string> Missing = new HashSet<string>();

        public LiveWorld(Shell s) { S = s; Reload(); }

        // ------------------------------------------------------------ games and apps

        /// <summary>Reads the library again. True if anything a page shows of it is different.</summary>
        public bool Reload()
        {
            List<Game> all = S.VisibleGames().ToList();
            List<St.Game> now = S.WholeRow().Select(Of).ToList();
            List<St.Game> tools = all.Where(g => g.IsApp).OrderByDescending(g => g.LastPlayed).ThenBy(g => g.Title).Select(Of).ToList();
            string sign = string.Join("\n", now.Concat(tools).Select(g => g.Title + "|" + g.HeroFile + "|" + g.CoverFile + "|" + g.LogoFile + "|" + g.Icon + "|" + g.Hours + "|" + g.Last + "|" + g.About.Length + "|" + g.Maker)) + Lang.Rtl;
            Settle();
            if (sign == games) return false;
            games = sign;
            St.Game.All = now;
            apps = tools;
            played = now.Where(g => ((Game)g.Tag).TotalSeconds > 0).OrderByDescending(g => ((Game)g.Tag).TotalSeconds).ToList();
            return true;
        }

        static string Icon(string cover) { return cover != null && cover.EndsWith("_icon.png") ? cover : null; }

        static St.Game Of(Game g)
        {
            string source = Lang.Maybe(g.Source ?? "");
            return new St.Game
            {
                Tag = g, Title = g.Title, About = g.Description ?? "", Kind = source, Maker = string.IsNullOrEmpty(g.Developer) ? source : g.Developer, Platform = Lang.Maybe(g.Platform ?? ""),
                Hours = Lang.ShortTime(g.TotalSeconds), Last = g.LastPlayedText, HeroFile = Shell.PictureOf(g), CoverFile = Icon(g.CoverPath) == null ? g.CoverPath : null,
                Icon = g.IsApp ? Icon(g.CoverPath) : null, Glyph = g.IsApp && Icon(g.CoverPath) == null ? "E71D" : null, LogoFile = g.Logo != null && File.Exists(g.Logo) ? g.Logo : null, FocusY = 40
            };
        }

        public static Game GameOf(St.Game g) { return g == null ? null : g.Tag as Game; }

        // ------------------------------------------------------------ news and offers

        static string Short(string s) { return s == null ? "" : s.Length <= 260 ? s : s.Substring(0, 260).TrimEnd() + "\u2026"; }

        /// <summary>From the web, or from half an hour ago. The page is not kept waiting: what was there last time is shown first.</summary>
        public void Fetch()
        {
            if ((DateTime.UtcNow - asked).TotalMinutes < 30 && NewsCame != false && OffersCame != false) return;
            if ((DateTime.UtcNow - asked).TotalSeconds < 20) return;
            asked = DateTime.UtcNow;
            NewsCame = OffersCame = null;
            if (news.Count == 0) News((Feeds.Known("library") ?? new List<NewsItem>()).Concat(Feeds.Known("latest") ?? new List<NewsItem>()));
            List<Game> all = S.VisibleGames().ToList();
            Net.Later("News for a Studio theme", () =>
            {
                List<NewsItem> l = new List<NewsItem>();
                try { l.AddRange(Feeds.Library(all)); } catch (Exception e) { Log.Error("Library news", e); }
                try { l.AddRange(Feeds.Latest()); } catch (Exception e) { Log.Error("Latest news", e); }
                return l;
            }, l =>
            {
                NewsCame = l != null && l.Count > 0;
                if (NewsCame == true) News(l);
                Tell();
            });
            Net.Later("Offers for a Studio theme", () => Feeds.Store("specials"), l =>
            {
                OffersCame = l != null && l.Count > 0;
                if (OffersCame == true)
                {
                    offers.Clear();
                    foreach (StoreItem i in l)
                    {
                        St.Game g = new St.Game { Tag = i, Title = i.Name, About = i.About ?? "", Kind = "Steam", Maker = "Steam", Platform = "PC", Hours = "", Last = "", Costs = Lang.Number(i.Price == "Free" ? Lang.T("Free") : i.Price), Was = i.OldPrice == null ? "" : Lang.Number(i.OldPrice), Sale = i.Discount, FocusY = 40 };
                        offers.Add(g);
                        Picture(i.Hero ?? i.Image, f => g.HeroFile = f);
                        Picture(i.Tall, f => g.CoverFile = f);
                    }
                }
                Tell();
            });
        }

        void Tell() { if (Came != null) Came(); }

        void Picture(string url, Action<string> put)
        {
            if (string.IsNullOrEmpty(url)) return;
            string have = Net.Kept(url);
            if (have != null) { put(have); return; }
            Net.Later("Picture of an offer", () => Net.Picture(url), f => { if (f == null) return; put(f); Tell(); });
        }

        void News(IEnumerable<NewsItem> from)
        {
            news.Clear();
            foreach (NewsItem x in from.ToList())
            {
                NewsItem n = x;
                St.Game g = new St.Game { Tag = n, Title = n.From ?? "", Head = n.Title, About = Short(n.Text), Kind = n.From ?? "", Maker = n.From ?? "", Platform = "", Hours = "", Last = n.Age, HeroFile = Sharp.Known(n) ?? Net.Kept(n.Hero) ?? Net.Kept(n.Image), FocusY = 40 };
                news.Add(g);
                if (Sharp.Known(n) == null) Net.Later("Picture of the news", () => Sharp.Find(n), f => { if (f == null || f == g.HeroFile) return; g.HeroFile = f; Tell(); });
            }
        }

        // ------------------------------------------------------------ settings

        /// <summary>The lines are the launcher's own settings. Made anew when the language or the emulators are others.</summary>
        void Settle()
        {
            string sign = S.Settings.Theme + Lang.Rtl + "|" + string.Join(",", Emulators.Found.Select(e => e.Exe));
            if (sign == made) return;
            made = sign;
            sections = new List<St.Game>();
            rows = new List<List<St.Row>>();
            foreach (KeyValuePair<string, List<Setting>> p in new SettingsScreen(S).Every)
            {
                bool behind = p.Key == "Background"; // the videos and pictures behind the games belong to the other themes
                sections.Add(new St.Game { Tag = p.Key, Title = Lang.T(p.Key), About = "", Kind = "", Platform = "", Hours = "", Last = "" });
                List<St.Row> l = new List<St.Row>();
                foreach (Setting s in p.Value) if (s.Dots != null) continue; /* her colours are her own */ else if (behind ? s.Looks || s.Is != null : s.Name != Lang.T("Game tiles") && s.Name != Lang.T("Limit the Games page")) l.Add(Line(s));
                if (p.Key == "Controls") l.Add(new St.Row { Name = Lang.T("Keys and buttons"), About = Lang.T("What every key, mouse button and controller button does."), Value = () => Lang.T("Open"), Change = d => { if (d == 0) S.ShowModal(new KeysCard(S)); } });
                rows.Add(l);
            }
        }

        St.Row Line(Setting s)
        {
            St.Row r = new St.Row { Name = s.Name, About = s.Looks ? Lang.T("How the pages look, and the menu music.") : s.Name == Lang.T("Moving background") ? Lang.T("The lantern, the scarf and the snow.") : s.About ?? "", Value = () => s.Value() ?? "", Is = s.Is, Turns = s.Set != null };
            if (s.Now != null) r.Level = s.Now;
            r.Change = d => { if (d == 0 && s.Turns) { SettingsScreen.Choose(S, s, () => { S.Store.SaveSettings(); Tell(); }); return; } s.Change(d); S.Store.SaveSettings(); };
            return r;
        }

        /// <summary>Which part of the settings has this name, in English.</summary>
        public int SectionOf(string key) { return Math.Max(0, sections.FindIndex(s => (string)s.Tag == key)); }
        public int RowOf(int section, string name) { return Math.Max(0, rows[section].FindIndex(r => r.Name == Lang.T(name))); }

        // ------------------------------------------------------------ what the engine asks for

        public override List<St.Game> List(string name)
        {
            switch (name)
            {
                case "Games": return St.Game.All;
                case "News": return news;
                case "Offers": return offers;
                case "Apps": return apps;
                case "Played": return played;
                case "Sections": return sections;
                default: return base.List(name);
            }
        }
        public override List<St.Row> Rows(int section) { return section >= 0 && section < rows.Count ? rows[section] : base.Rows(section); }

        public override string Word(string name)
        {
            long week = GVault.Clock.Now - 7 * 86400;
            if (name == "Play") { Game g = S.Focused; return g != null && S.IsRunning(g) ? Lang.T("Resume") : null; }
            if (name == "Player") return Lang.Name(S.PlayerName);
            if (name == "Hello") return S.Greeting;
            if (name == "Total") return Lang.LongTime(St.Game.All.Sum(x => ((Game)x.Tag).TotalSeconds));
            if (name == "Visited") return St.Game.All.Count(g => ((Game)g.Tag).LastPlayed >= week).ToString();
            List<Play> h;
            lock (S.Store.Gate) h = S.Store.History.ToList();
            if (name == "Week") return Lang.LongTime(h.Where(p => p.At >= week).Sum(p => p.Seconds));
            if (name != "Streak") return null;
            HashSet<DateTime> days = new HashSet<DateTime>(h.Select(p => GVault.Clock.FromUnix(p.At).ToLocalTime().Date));
            DateTime day = DateTime.Today;
            if (!days.Contains(day)) day = day.AddDays(-1); // today is not over yet
            int n = 0;
            while (days.Contains(day)) { n++; day = day.AddDays(-1); }
            return n == 0 ? Lang.T("A good day to play") : n == 1 ? Lang.T("Played one day") : Lang.F(n < 11 ? "{0} days in a row" : "{0} days in a row!", n);
        }

        public override string Clock { get { return S.ClockText; } }
        public override string Day { get { return Lang.LongDate(DateTime.Now); } }
        public override string T(string s)
        {
            if (!Lang.Rtl || string.IsNullOrEmpty(s) || !Regex.Replace(s, @"\{\w+\}", "").Any(char.IsLetter)) return s;
            string a;
            if (Lang.Arabic.TryGetValue(s, out a) || St.ThemeWords.Arabic.TryGetValue(s, out a)) return a;
            if (s.Length > 1 && s != AppInfo.Name && s.Any(x => x < 0x3000 && char.IsLetter(x))) Missing.Add(s); // whoever made the theme wrote it in the language they like
            return s;
        }
        public override string Name(string s) { return Lang.Name(s); }
        public override bool Rtl { get { return Lang.Rtl; } }
        public override bool Foreign(string s) { return Lang.Foreign(s); }
        public override double Scale { get { return S.Zoom; } }

        static Nav NavOf(string key) { return key == "Enter" ? Nav.Accept : key == "Space" ? Nav.Play : key == "F2" ? Nav.Options : key == "Esc" ? Nav.Back : key == "Tab" ? Nav.NextTab : key == "Filter" ? Nav.Filter : Nav.None; }
        public override FrameworkElement Key(string name, double size) { Nav n = NavOf(name); return n == Nav.None ? null : Readable(S.KeyCap(n, size), size); }

        /// <summary>The name on a key takes the colors of the theme: the launcher's own ink follows its accent, and can be as pale as the key.</summary>
        FrameworkElement Readable(FrameworkElement e, double size)
        {
            St.Theme t = S.Made; Border key = e as Border, top = key == null ? null : key.Child as Border;
            TextBlock name = top == null ? key == null ? null : key.Child as TextBlock : top.Child as TextBlock;
            if (t == null || name == null || S.UsingPad) return e;
            Color back = t.Ink("Back"), text = t.Ink("Text");
            if (back.R + back.G + back.B < text.R + text.G + text.B) { name.Foreground = Ui.Solid(255, 16, 19, 27); return e; }
            name.Foreground = t.Paint("Panel"); key.Background = t.Paint("Text"); if (top != null) top.Background = Brushes.Transparent;
            return e;
        }
        public override int Keys { get { return (int)S.LastInput * 10 + (S.Settings.PadIcons ?? "").Length; } }
        public override void Pressed(St.Player p, string key) { Nav n = NavOf(key); if (n != Nav.None) S.Send(n); }

        public override void Sound(string what)
        {
            if (what == "Letter") { S.Audio.Also("Letter"); return; }
            if ((what == "Section" || what == "Part") && S.Audio.Also("Section") || what == "Switch off" && S.Audio.Own(Sfx.Off)) return;
            if (what == "Part" || what == "Switch off") what = "Select";
            S.Audio.Play(what == "Open" ? Sfx.Open : what == "Back" ? Sfx.Back : what == "Tab" ? Sfx.Tab : what == "Select" ? Sfx.Select : Sfx.Move);
        }

        public override bool Likes(St.Player p, St.Game g) { Game x = GameOf(g); return x != null && x.Favorite; }

        public override void Do(St.Player p, string what, St.Game g)
        {
            Game x = GameOf(g);
            NewsItem n = g == null ? null : g.Tag as NewsItem;
            StoreItem o = g == null ? null : g.Tag as StoreItem;
            if (n != null) { S.Audio.Play(Sfx.Open); S.OpenWeb(n.Link); }
            else if (o != null) { S.Audio.Play(Sfx.Open); S.OpenStorePage(o.Id); }
            else if (x == null) return;
            else if (what == "Like") S.ToggleFavorite(x);
            else if (what == "Options") S.GameMenu(x);
            else if (what == "Play" || x.IsApp) S.Launch(x);
            else { p.Pick(St.Game.All.FindIndex(y => y.Tag == x)); p.Open("Game page"); }
        }
    }
}
